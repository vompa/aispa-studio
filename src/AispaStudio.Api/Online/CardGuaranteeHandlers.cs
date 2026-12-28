using System.Globalization;
using System.Net;
using AispaStudio.Api.Data;
using AispaStudio.Api.Mail;
using AispaStudio.Api.Pos;
using AispaStudio.Api.Scheduling;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Online;

/// <summary>Nachricht in der Queue: beim Zahlungsanbieter die Seite zum Hinterlegen der Karte anlegen.</summary>
public sealed record StartCardGuarantee(CardSetupStart Setup);

/// <summary>Nachricht in der Queue: die Kassenaufsicht hat die Ausfallgebühr ausgelöst.</summary>
public sealed record ChargeNoShowFee(Guid GuaranteeId);

/// <summary>Legt die Seite zum Hinterlegen an. Scheitert der Anbieter, ist die Hinterlegung „abgebrochen“ und kann neu beginnen.</summary>
public static partial class StartCardGuaranteeHandler
{
    public static async Task Handle(StartCardGuarantee message, IServiceScopeFactory scopes, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var online = services.GetRequiredService<OnlineDbContext>();
        var guarantee = await online.CardGuarantees.FirstOrDefaultAsync(g => g.Id == message.Setup.GuaranteeId, ct);
        if (guarantee is null || guarantee.Status != CardGuaranteeStatus.Pending || guarantee.Attempts != message.Setup.Attempt
            || guarantee.SetupUrl is not null)
        {
            return;
        }

        var provider = services.GetServices<IOnlinePaymentProvider>().LastOrDefault(p => p.Name == guarantee.Provider);
        try
        {
            var session = provider is null
                ? throw new InvalidOperationException($"Zahlungsanbieter „{guarantee.Provider}“ ist nicht eingerichtet.")
                : await provider.StartCardSetupAsync(message.Setup, ct);
            guarantee.SessionReference = session.Reference;
            guarantee.SetupUrl = session.PaymentUrl;
        }
        catch (Exception e) when (e is HttpRequestException or InvalidOperationException or KeyNotFoundException)
        {
            guarantee.Status = CardGuaranteeStatus.Failed;
            guarantee.Error = Short($"Seite zum Hinterlegen konnte nicht angelegt werden: {e.Message}");
            StartFailed(services.GetRequiredService<ILogger<CardGuarantee>>(), guarantee.Id, e.Message);
        }

        await online.SaveChangesAsync(ct);
    }

    internal static string Short(string text) => text.Length > 500 ? text[..500] : text;

    [LoggerMessage(Level = LogLevel.Error, Message = "Kartenhinterlegung {GuaranteeId} konnte nicht angelegt werden: {Error}")]
    private static partial void StartFailed(ILogger logger, Guid guaranteeId, string error);
}

/// <summary>
/// Belastet die hinterlegte Karte und verbucht die Gebühr an der Kasse des Standorts: Rechnung mit der Position „Ausfallgebühr“
/// (Steuersatz und Erlöskonto der Behandlung), bezahlt mit „Karte“ und der Referenz des Anbieters. So gibt es Beleg, Signatur und
/// Tagesabschluss wie für jeden Umsatz. Kennung der Belastung und Rechnung werden zuerst gemerkt: läuft die Nachricht erneut,
/// wird weder doppelt belastet noch doppelt verbucht. Kommt vom Anbieter keine Antwort (Zeitlimit, Netz, 5xx), bleibt die Gebühr
/// auf „wird belastet“ und wird mit demselben Idempotenzschlüssel wiederholt, höchstens <see cref="KeyWindow"/> lang.
/// </summary>
/// <remarks>
/// Ohne eigene Spalten: Bei <see cref="CardGuaranteeStatus.Charging"/> steht in <see cref="CardGuarantee.ChargedAt"/>, wann die
/// Belastung ausgelöst wurde, und ein Text in <see cref="CardGuarantee.Error"/> heißt, dass der Anbieter gefragt wurde.
/// <see cref="CardGuaranteeStatus.ChargeFailed"/> mit <c>ChargedAt</c> und ohne <c>ChargeReference</c> heißt: Ausgang unklar.
/// </remarks>
public static partial class ChargeNoShowFeeHandler
{
    /// <summary>Stripe behält Idempotenzschlüssel mindestens 24 Stunden; danach wäre derselbe Schlüssel eine neue Belastung.</summary>
    internal static readonly TimeSpan KeyWindow = TimeSpan.FromHours(12);

    private const string Asked = "Beim Zahlungsanbieter angefragt, Antwort offen.";

    private const string Unclear = "Ausgang unklar: Bitte beim Zahlungsanbieter prüfen, ob die Gebühr belastet wurde. Ist sie schon "
        + "abgebucht, wird sie beim erneuten Belasten nur verbucht; sonst wird abgebucht.";

    public static async Task Handle(ChargeNoShowFee message, IServiceScopeFactory scopes, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var online = services.GetRequiredService<OnlineDbContext>();
        var db = services.GetRequiredService<AispaDbContext>();
        var pos = services.GetRequiredService<PosService>();
        var logger = services.GetRequiredService<ILogger<CardGuarantee>>();
        await using var held = await services.GetRequiredService<IOrderLock>().AcquireAsync(message.GuaranteeId, ct);

        var guarantee = await online.CardGuarantees.AsNoTracking().FirstOrDefaultAsync(g => g.Id == message.GuaranteeId, ct);
        if (guarantee is null || guarantee.Status != CardGuaranteeStatus.Charging)
        {
            return;
        }

        // Gilt auch für eine Nachricht, die erst nach langem Stillstand anläuft.
        if (guarantee.ChargeReference is null && guarantee.ChargedAt <= services.GetRequiredService<TimeProvider>().GetUtcNow() - KeyWindow)
        {
            await ExpireAsync(online, guarantee, logger, ct);
            return;
        }

        // Im Hintergrund gibt es keinen angemeldeten Mandanten: die Kasse schreibt im Spa des Standorts.
        if (await TenantModel.TenantOfAsync(db.Locations.Where(l => l.Id == guarantee.LocationId), ct) is not { } tenantId)
        {
            await FailAsync(online, guarantee, "Standort nicht gefunden.", logger, ct);
            return;
        }

        services.GetRequiredService<TenantContext>().Use(tenantId);
        var appointment = await db.Appointments.AsNoTracking().Include(a => a.Treatment).Include(a => a.Customer)
            .FirstAsync(a => a.Id == guarantee.AppointmentId, ct);
        var location = await db.Locations.AsNoTracking().FirstAsync(l => l.Id == guarantee.LocationId, ct);
        var local = TimeZoneInfo.ConvertTime(appointment.Start, LocalTime.Zone(location.TimeZone));
        var description = $"Ausfallgebühr {appointment.Treatment.Name} {local:dd.MM.yyyy HH:mm}";

        // Eine an der Kassa gelöschte offene Rechnung wird neu angelegt.
        if (guarantee.BillId is { } known && await pos.IsBillDiscardedAsync(known, ct))
        {
            await ForgetBillAsync(online, guarantee, known, ct);
        }

        var register = guarantee.BillId is null ? await pos.SelectOnlineRegisterAsync(guarantee.LocationId, ct) : null;
        if (register is null && guarantee.BillId is null)
        {
            await FailAsync(online, guarantee, guarantee.ChargeReference is null
                ? "An diesem Standort gibt es keine aktive Kassa; es wurde nichts belastet."
                : "Belastet, aber nicht verbucht: an diesem Standort gibt es keine aktive Kassa.", logger, ct);
            return;
        }

        var provider = services.GetServices<IOnlinePaymentProvider>().LastOrDefault(p => p.Name == guarantee.Provider);
        var charge = new SavedCardCharge(tenantId, guarantee.Id, guarantee.CardReference ?? "", guarantee.ProviderCustomer,
            guarantee.FeeAmount, guarantee.Currency, $"{description}, {location.Name}");
        if (guarantee.ChargeReference is null && (provider is null || guarantee.CardReference is null))
        {
            await FailAsync(online, guarantee, $"Nicht belastet: Zahlungsanbieter „{guarantee.Provider}“ ist nicht eingerichtet.", logger, ct);
            return;
        }

        // Vor dem Verbuchen und vor dem Belasten: Was weiß der Anbieter schon? Ein Fehler dabei lässt den Fall offen.
        var earlier = new EarlierCharge(null, 0);
        if (provider is not null && guarantee.CardRemovedAt is null && !await IsBookedAsync(pos, guarantee.BillId, ct))
        {
            try
            {
                earlier = await provider.FindSavedCardChargeAsync(charge, ct);
            }
            // Noch nie beim Anbieter angefragt: Dann ist sicher nichts belastet, und der Grund gehört sofort an den Termin.
            catch (Exception e) when (guarantee is { ChargeReference: null, Error: null } && IsRefusal(e))
            {
                await FailAsync(online, guarantee, $"Nicht belastet: {e.Message}", logger, ct);
                return;
            }
            // Die Belastung ist bekannt und der Anbieter lehnt das Nachschlagen klar ab (z. B. Zugang entzogen):
            // Das Geld braucht seinen Beleg, verbucht wird die volle Gebühr. Vorübergehende Fehler werden wiederholt.
            catch (Exception e) when (guarantee.ChargeReference is not null && IsRefusal(e))
            {
                LookupRefused(logger, guarantee.Id, e.Message);
            }
        }

        if (earlier.Reference is not null && earlier.Refunded >= guarantee.FeeAmount)
        {
            if (guarantee.BillId is { } open)
            {
                await pos.DeleteBillAsync(open, ct);
                await ForgetBillAsync(online, guarantee, open, ct);
            }

            await online.CardGuarantees.Where(g => g.Id == guarantee.Id && g.ReceiptId == null)
                .ExecuteUpdateAsync(u => u.SetProperty(g => g.ChargeReference, (string?)null), ct);
            await FailAsync(online, guarantee,
                $"Nicht belastet: Beim Zahlungsanbieter wurde die Zahlung erstattet ({Money(earlier.Refunded, guarantee.Currency)}). "
                + "Es gibt keinen Beleg, und die Gebühr wird nicht erneut belastet.", logger, ct, answered: true);
            return;
        }

        // Nach einer Teilerstattung lautet der Beleg über den behaltenen Betrag, mit derselben Steuer.
        var amount = guarantee.FeeAmount - earlier.Refunded;
        var note = earlier.Refunded > 0
            ? $"Beim Zahlungsanbieter wurden {Money(earlier.Refunded, guarantee.Currency)} erstattet; der Beleg lautet über {Money(amount, guarantee.Currency)}."
            : null;
        if (note is not null && guarantee.BillId is { } full && !await IsBookedAsync(pos, full, ct))
        {
            await pos.DeleteBillAsync(full, ct);
            await ForgetBillAsync(online, guarantee, full, ct);
            register = await pos.SelectOnlineRegisterAsync(guarantee.LocationId, ct);
            if (register is null)
            {
                await FailAsync(online, guarantee, "Belastet, aber nicht verbucht: an diesem Standort gibt es keine aktive Kassa.", logger, ct);
                return;
            }
        }

        if (guarantee.ChargeReference is null)
        {
            string? booked = earlier.Reference;
            if (booked is null)
            {
                // Vor dem Aufruf vermerkt: Nach Zeitlimit oder Absturz lässt sich nichts mehr schreiben.
                if (await online.CardGuarantees.Where(g => g.Id == guarantee.Id && g.Status == CardGuaranteeStatus.Charging)
                        .ExecuteUpdateAsync(u => u.SetProperty(g => g.Error, Asked), ct) == 0)
                {
                    return;
                }

                CardChargeResult result;
                try
                {
                    result = await provider!.ChargeSavedCardAsync(charge, ct);
                }
                catch (Exception e) when (guarantee.Error is null && IsRefusal(e))
                {
                    result = new CardChargeResult(false, null, e.Message);
                }

                if (!result.Succeeded)
                {
                    await FailAsync(online, guarantee, $"Nicht belastet: {result.Error}", logger, ct, answered: true);
                    return;
                }

                booked = result.Reference;
            }

            guarantee.ChargeReference = booked ?? $"{guarantee.Provider}-{guarantee.Id:N}";
            var reference = guarantee.ChargeReference;
            // Ohne Blick auf den Status: Die Kennung der gelungenen Belastung darf auch neben einem gescheiterten zweiten Lauf nicht verloren gehen.
            await online.CardGuarantees.Where(g => g.Id == guarantee.Id && (g.ChargeReference == null || g.ChargeReference == reference))
                .ExecuteUpdateAsync(u => u.SetProperty(g => g.ChargeReference, reference), ct);
        }

        if (guarantee.BillId is null)
        {
            var settings = await db.TreatmentPosSettings.AsNoTracking().FirstOrDefaultAsync(s => s.TreatmentId == appointment.TreatmentId, ct);
            var bill = await pos.CreateBillAsync(new BillInput(register!.Id, guarantee.CustomerId, []), ct);
            if (bill.Error is { } billError)
            {
                await FailAsync(online, guarantee, $"Belastet, aber nicht verbucht: {billError.Message}", logger, ct);
                return;
            }

            var line = await pos.AddLineAsync(bill.Value!.Id, new BillLineInput(
                BillLineKind.Custom, null, null, 1, amount, 0, description,
                settings?.TaxCategory ?? TaxCategory.Normal, settings?.RevenueAccountId ?? PosModel.Treatments.Id, null, null), supervisor: true, ct);
            if (line.Error is { } lineError)
            {
                await pos.DeleteBillAsync(bill.Value.Id, ct);
                await FailAsync(online, guarantee, $"Belastet, aber nicht verbucht: {lineError.Message}", logger, ct);
                return;
            }

            // Bedingt gemerkt wie beim Gutschein: Fällt mit der Verbindung die Sperre weg, gilt die Rechnung des anderen Laufs.
            var billId = bill.Value.Id;
            if (await online.CardGuarantees.Where(g => g.Id == guarantee.Id && (g.BillId == null || g.BillId == billId))
                    .ExecuteUpdateAsync(u => u.SetProperty(g => g.BillId, billId), ct) == 0)
            {
                await pos.DeleteBillAsync(billId, ct);
                return;
            }

            guarantee.BillId = billId;
        }

        var current = await pos.GetBillAsync(guarantee.BillId.Value, ct);
        Guid receiptId;
        if (current is { Status: BillStatus.Settled, ReceiptIds.Count: > 0 })
        {
            receiptId = current.ReceiptIds[0];
        }
        else
        {
            var receipt = await pos.CheckoutAsync(guarantee.BillId.Value, new CheckoutRequest(null,
                [new PaymentInput(PaymentMethod.Card, amount, null, $"Online {guarantee.Provider} {guarantee.ChargeReference}")]),
                guarantee.ChargedBy, ct);
            if (receipt.Error is { } checkoutError)
            {
                await FailAsync(online, guarantee, $"Belastet, aber nicht verbucht: {checkoutError.Message}", logger, ct);
                return;
            }

            receiptId = receipt.Value!.Id;
        }

        var receiptDto = await pos.GetReceiptAsync(receiptId, ct);
        var receiptText = receiptDto is null ? receiptId.ToString() : $"{receiptDto.RegisterCode} Nr. {receiptDto.Number}, {receiptDto.IssuedAt:dd.MM.yyyy}";
        var mail = OnlineMails.NoShowFeeCharged(
            guarantee.Email, GuestName.Of(await db.Customers.AsNoTracking().FirstAsync(c => c.Id == guarantee.CustomerId, ct), location.TimeZone), appointment.Treatment.Name, appointment.Start, location.TimeZone, location.Name,
            receiptDto?.Total ?? amount,
            guarantee.Currency, receiptText, guarantee.Language);
        var guests = services.GetRequiredService<GuestMessages>();
        var text = string.IsNullOrWhiteSpace(mail.To);

        var at = OrderCompletion.Stamp(services.GetRequiredService<TimeProvider>());
        var won = await services.GetRequiredService<IOrderCompletion>().CompleteAsync(
            // Wer den Beleg hat, gewinnt: auch gegen einen Lauf ohne Sperre, der „nicht verbucht“ schon eingetragen hat.
            () => online.CardGuarantees.Where(g => g.Id == guarantee.Id && g.ReceiptId == null
                    && (g.Status == CardGuaranteeStatus.Charging || g.Status == CardGuaranteeStatus.ChargeFailed))
                .ExecuteUpdateAsync(u => u.SetProperty(g => g.ReceiptId, receiptId).SetProperty(g => g.ChargedAt, at)
                    .SetProperty(g => g.Status, CardGuaranteeStatus.Charged).SetProperty(g => g.Error, note), ct),
            () => online.CardGuarantees.AnyAsync(g => g.Id == guarantee.Id && g.ChargedAt == at, ct),
            bus => text ? Task.CompletedTask : guests.SendAsync(mail, guarantee.CustomerId, null, ct, bus), ct);

        // Eine SMS geht nicht über die Queue und erst, wenn der Abschluss gespeichert ist.
        if (won && text)
        {
            await guests.SendAsync(mail, guarantee.CustomerId, null, ct);
        }
    }

    private static async Task<bool> IsBookedAsync(PosService pos, Guid? billId, CancellationToken ct) =>
        billId is { } id && await pos.GetBillAsync(id, ct) is { Status: BillStatus.Settled, ReceiptIds.Count: > 0 };

    private static async Task ForgetBillAsync(OnlineDbContext online, CardGuarantee guarantee, Guid billId, CancellationToken ct)
    {
        await online.CardGuarantees.Where(g => g.Id == guarantee.Id && g.BillId == billId)
            .ExecuteUpdateAsync(u => u.SetProperty(g => g.BillId, (Guid?)null), ct);
        guarantee.BillId = null;
    }

    private static string Money(decimal amount, string currency) => $"{amount.ToString("N2", CultureInfo.GetCultureInfo("de-AT"))} {currency}";

    /// <summary>Eine eindeutige Absage ohne Belastung: Einrichtung fehlt oder der Anbieter weist die Anfrage zurück.</summary>
    private static bool IsRefusal(Exception e) => e is InvalidOperationException or KeyNotFoundException
        || e is HttpRequestException
        {
            StatusCode: >= HttpStatusCode.BadRequest and < HttpStatusCode.InternalServerError
            and not HttpStatusCode.RequestTimeout and not HttpStatusCode.Conflict and not HttpStatusCode.TooManyRequests
        };

    /// <summary>
    /// Gescheitert. Wurde der Anbieter schon gefragt und fehlt seine Antwort, behauptet nur eine Antwort von ihm
    /// (<paramref name="answered"/>) „nicht belastet“; sonst bleibt die Gebühr offen, bis <see cref="ExpireAsync"/> sie als unklar einträgt.
    /// </summary>
    private static async Task FailAsync(
        OnlineDbContext online, CardGuarantee guarantee, string error, ILogger logger, CancellationToken ct, bool answered = false)
    {
        ChargeFailed(logger, guarantee.Id, error);
        if (!answered && guarantee is { ChargeReference: null, Error: not null })
        {
            return;
        }

        var message = StartCardGuaranteeHandler.Short(error);
        await online.CardGuarantees.Where(g => g.Id == guarantee.Id && g.Status == CardGuaranteeStatus.Charging)
            .ExecuteUpdateAsync(u => u.SetProperty(g => g.Status, CardGuaranteeStatus.ChargeFailed).SetProperty(g => g.Error, message)
                .SetProperty(g => g.ChargedAt, (DateTimeOffset?)null), ct);
    }

    /// <summary>Die Zeit für Wiederholungen ist um: Danach löst nur noch die Leitung eine Belastung aus.</summary>
    internal static async Task ExpireAsync(OnlineDbContext online, CardGuarantee guarantee, ILogger logger, CancellationToken ct)
    {
        var unclear = guarantee is { ChargeReference: null, Error: not null };
        var error = guarantee.ChargeReference is not null
            ? "Belastet, aber nicht verbucht: „Ausfallgebühr belasten“ erneut auslösen. Es wird nur verbucht, nicht noch einmal belastet."
            : unclear ? Unclear : "Nicht belastet: Der Vorgang wurde nicht abgeschlossen. Bitte erneut belasten.";
        var startedAt = guarantee.ChargedAt;
        var keep = unclear ? startedAt : null;
        ChargeFailed(logger, guarantee.Id, error);
        await online.CardGuarantees.Where(g => g.Id == guarantee.Id && g.Status == CardGuaranteeStatus.Charging && g.ChargedAt == startedAt)
            .ExecuteUpdateAsync(u => u.SetProperty(g => g.Status, CardGuaranteeStatus.ChargeFailed).SetProperty(g => g.Error, error)
                .SetProperty(g => g.ChargedAt, keep), ct);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Ausfallgebühr {GuaranteeId} nicht abgeschlossen: {Error}")]
    private static partial void ChargeFailed(ILogger logger, Guid guaranteeId, string error);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Ausfallgebühr {GuaranteeId} wird ohne Nachschlag beim Anbieter verbucht: {Error}")]
    private static partial void LookupRefused(ILogger logger, Guid guaranteeId, string error);
}
