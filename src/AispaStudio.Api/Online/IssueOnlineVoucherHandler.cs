using AispaStudio.Api.Data;
using AispaStudio.Api.Documents;
using AispaStudio.Api.Mail;
using AispaStudio.Api.MailIntake;
using AispaStudio.Api.Pos;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Online;

/// <summary>Nachricht in der Queue: diese bezahlte Bestellung an der Kasse ausstellen und den Gutschein verschicken.</summary>
public sealed record IssueOnlineVoucher(Guid OrderId);

/// <summary>
/// Stellt einen online bezahlten Gutschein an der Kasse des Standorts aus: offene Rechnung mit der Gutscheinposition, bezahlt mit
/// „Karte“ und der Referenz des Zahlungsanbieters. So entstehen Beleg, Signatur, Erlöskonto und Gutscheincode genau wie beim Verkauf
/// am Empfang, und der Umsatz steht im Tagesabschluss. Die Rechnung wird zuerst gemerkt: läuft die Nachricht ein zweites Mal,
/// wird dieselbe Rechnung fertig bezahlt statt ein zweiter Gutschein verkauft.
/// </summary>
public static partial class IssueOnlineVoucherHandler
{
    public const string OnlineUser = "online-shop";

    public static async Task Handle(IssueOnlineVoucher message, IServiceScopeFactory scopes, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var online = services.GetRequiredService<OnlineDbContext>();
        var db = services.GetRequiredService<AispaDbContext>();
        var pos = services.GetRequiredService<PosService>();
        var logger = services.GetRequiredService<ILogger<VoucherOrder>>();
        await using var held = await services.GetRequiredService<IOrderLock>().AcquireAsync(message.OrderId, ct);

        var order = await online.VoucherOrders.AsNoTracking().FirstOrDefaultAsync(o => o.Id == message.OrderId, ct);
        if (order is null || order.Status != VoucherOrderStatus.Paid)
        {
            return;
        }

        // Im Hintergrund gibt es keinen angemeldeten Mandanten: die Kasse schreibt im Spa des Standorts.
        if (await TenantModel.TenantOfAsync(db.Locations.Where(l => l.Id == order.LocationId), ct) is not { } tenantId)
        {
            await FailAsync(online, order, "Standort nicht gefunden.", logger, ct);
            return;
        }

        services.GetRequiredService<TenantContext>().Use(tenantId);

        // Eine an der Kassa gelöschte offene Rechnung wird neu angelegt.
        if (order.BillId is { } gone && await pos.IsBillDiscardedAsync(gone, ct))
        {
            await online.VoucherOrders.Where(o => o.Id == order.Id && o.BillId == gone)
                .ExecuteUpdateAsync(u => u.SetProperty(o => o.BillId, (Guid?)null), ct);
            order.BillId = null;
        }

        if (order.BillId is null)
        {
            var register = await pos.SelectOnlineRegisterAsync(order.LocationId, ct);
            if (register is null)
            {
                await FailAsync(online, order, "An diesem Standort gibt es keine aktive Kassa mehr.", logger, ct);
                return;
            }

            var bill = await pos.CreateBillAsync(new BillInput(register.Id, order.CustomerId, []), ct);
            if (bill.Error is { } billError)
            {
                await FailAsync(online, order, billError.Message, logger, ct);
                return;
            }

            var line = await pos.AddLineAsync(bill.Value!.Id, new BillLineInput(
                BillLineKind.Voucher, null, null, 1, order.Amount, 0, null, null, null, order.Kind, order.TreatmentId), supervisor: true, ct);
            if (line.Error is { } lineError)
            {
                await pos.DeleteBillAsync(bill.Value.Id, ct);
                await FailAsync(online, order, lineError.Message, logger, ct);
                return;
            }

            // Bedingt gemerkt: Fällt mit der Verbindung die Sperre weg, kann ein zweiter Lauf daneben arbeiten; dessen Rechnung gilt dann.
            var billId = bill.Value.Id;
            if (await online.VoucherOrders.Where(o => o.Id == order.Id && (o.BillId == null || o.BillId == billId))
                    .ExecuteUpdateAsync(u => u.SetProperty(o => o.BillId, billId), ct) == 0)
            {
                await pos.DeleteBillAsync(billId, ct);
                return;
            }

            order.BillId = billId;
        }

        var current = await pos.GetBillAsync(order.BillId.Value, ct);
        Guid receiptId;
        if (current is { Status: BillStatus.Settled, ReceiptIds.Count: > 0 })
        {
            receiptId = current.ReceiptIds[0];
        }
        else
        {
            var receipt = await pos.CheckoutAsync(order.BillId.Value, new CheckoutRequest(null,
                [new PaymentInput(PaymentMethod.Card, order.Amount, null, $"Online {order.Provider} {order.ProviderReference}")]), OnlineUser, ct);
            if (receipt.Error is { } checkoutError)
            {
                await FailAsync(online, order, checkoutError.Message, logger, ct);
                return;
            }

            receiptId = receipt.Value!.Id;
        }

        var voucher = await db.Vouchers.AsNoTracking().FirstAsync(v => v.SoldOnReceiptId == receiptId, ct);
        var at = OrderCompletion.Stamp(services.GetRequiredService<TimeProvider>());
        order.ReceiptId = receiptId;
        order.VoucherId = voucher.Id;
        order.Status = VoucherOrderStatus.Issued;
        order.IssuedAt = at;
        order.Error = null;

        // Der Versandweg kann seit der Bestellung weggefallen sein: ausgestellt ist der Gutschein, seinen Code zeigt die Bestellseite.
        OutgoingMail? mail = null;
        if (await services.GetRequiredService<SpaMailSender>().CanDeliverAsync(ct))
        {
            var dto = await services.GetRequiredService<VoucherShop>().ToDtoAsync(order, ct);
            var location = await db.Locations.AsNoTracking().FirstAsync(l => l.Id == order.LocationId, ct);
            var guest = GuestName.Of(await db.Customers.AsNoTracking().FirstAsync(c => c.Id == order.CustomerId, ct), location.TimeZone);
            var link = services.GetRequiredService<OnlinePortal>().Url("");
            var receiptDto = await pos.GetReceiptAsync(receiptId, ct);
            var receiptText = receiptDto is null ? receiptId.ToString() : $"{receiptDto.RegisterCode} Nr. {receiptDto.Number}, {receiptDto.IssuedAt:dd.MM.yyyy}";
            mail = OnlineMails.VoucherIssued(order.BuyerEmail, guest, dto, receiptText, link, order.Language).At(order.LocationId);
        }

        var won = await services.GetRequiredService<IOrderCompletion>().CompleteAsync(
            () => online.VoucherOrders.Where(o => o.Id == order.Id && o.Status == VoucherOrderStatus.Paid)
                .ExecuteUpdateAsync(u => u.SetProperty(o => o.ReceiptId, receiptId).SetProperty(o => o.VoucherId, voucher.Id)
                    .SetProperty(o => o.Status, VoucherOrderStatus.Issued).SetProperty(o => o.IssuedAt, at).SetProperty(o => o.Error, (string?)null), ct),
            () => online.VoucherOrders.AnyAsync(o => o.Id == order.Id && o.IssuedAt == at, ct),
            async bus =>
            {
                if (mail is not null)
                {
                    await bus.PublishGuestMailAsync(services.GetRequiredService<TenantContext>(), mail);
                }
            }, ct);
        if (!won || mail is null)
        {
            return;
        }

        // Vermerk für die Gutscheinliste (ADR 0092): die Mail ging an den Käufer, ohne dass jemand vom Team sie ausgelöst hat.
        db.SentDocuments.Add(new SentDocument
        {
            Kind = SentDocument.VoucherKind,
            TargetId = voucher.Id,
            To = order.BuyerEmail,
            Subject = mail.Subject,
            SentAt = services.GetRequiredService<TimeProvider>().GetUtcNow(),
        });
        await db.SaveChangesAsync(ct);
    }

    private static async Task FailAsync(OnlineDbContext online, VoucherOrder order, string error, ILogger logger, CancellationToken ct)
    {
        // Ein Lauf ohne Sperre kann den Auftrag inzwischen erledigt haben; dann bekommt er keinen Fehler.
        var message = error.Length > 500 ? error[..500] : error;
        await online.VoucherOrders.Where(o => o.Id == order.Id && o.Status == VoucherOrderStatus.Paid)
            .ExecuteUpdateAsync(u => u.SetProperty(o => o.Error, message), ct);
        IssueFailed(logger, order.Id, error);
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Online-Gutschein {OrderId} ist bezahlt, konnte aber nicht ausgestellt werden: {Error}")]
    private static partial void IssueFailed(ILogger logger, Guid orderId, string error);
}
