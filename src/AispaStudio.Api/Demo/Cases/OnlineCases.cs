using System.Globalization;
using AispaStudio.Api.MailIntake;
using AispaStudio.Api.Online;
using AispaStudio.Api.Pos;
using AispaStudio.Api.Scheduling;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Demo.Cases;

/// <summary>
/// Fälle rund um Online-Zahlungen und Treatwell. Sie laufen nur mit der Testzahlung (<see cref="DemoCases.AddAsync"/>), nie gegen einen
/// echten Anbieter. Die Dienste bekommen eine stumme Queue; die Folgeschritte (Beleg, Einzug, Erstattung) ruft jeder Fall selbst auf.
/// Diese Folgeschritte laufen mit der echten Uhr, deshalb kommen die Fälle nach allen Kassafällen.
/// </summary>
internal static class OnlineCases
{
    private const string Graz = "Graz";
    private const string Salzburg = "Salzburg";
    private const string ReturnUrl = "https://demo.aispa.test/buchen";
    private const string TreatwellSender = "buchungen@treatwell.at";

    /// <summary>Weit genug voraus, dass die Absagefrist (48 Stunden in Graz) noch nicht läuft.</summary>
    private static readonly int[] Ahead = [4, 5, 6, 7, 3, 2];

    private static readonly int[] Past = [-1, -2, -3, -4, -5, -6, -7];

    public static IReadOnlyList<DemoCase> All { get; } =
    [
        new("Anzahlung angefragt", OpenDepositAsync),
        new("Anzahlung bezahlt", PaidDepositAsync),
        new("Anzahlung verfallen", ExpiredDepositAsync),
        new("Anzahlung erstattet", RefundedDepositAsync),
        new("Karte hinterlegt", SavedCardAsync),
        new("Ausfallgebühr eingezogen", NoShowFeeAsync),
        new("Gutscheinbestellung offen", OpenVoucherOrderAsync),
        new("Gutscheinbestellung abgebrochen", CancelledVoucherOrderAsync),
        new("Gutscheinbestellung bezahlt, nicht ausgestellt", StuckVoucherOrderAsync),
        new("Gutscheinbestellung erstattet", RefundedVoucherOrderAsync),
        new("Treatwell vorausbezahlt", PrepaidTreatwellAsync),
        new("Treatwell mit offener Zuordnung", UnassignedTreatwellAsync),
        new("Treatwell mit Zeitkollision", CollidingTreatwellAsync),
    ];

    private static async Task OpenDepositAsync(DemoCaseContext context, CancellationToken ct)
    {
        var appointment = await BookUpcomingAsync(context, Graz, "Olga", "Anzahlung-Offen",
            "Anzahlung per Link angefordert und noch nicht bezahlt; der Termin bleibt stehen", ct);
        await StartDepositAsync(context, appointment.Id, context.Now, requested: true, ct);
    }

    private static async Task PaidDepositAsync(DemoCaseContext context, CancellationToken ct)
    {
        var appointment = await BookUpcomingAsync(context, Graz, "Bruno", "Anzahlung-Bezahlt",
            "Anzahlung online bezahlt, der Anzahlungsbeleg wird beim Kassieren angerechnet", ct);
        await PayDepositAsync(context, appointment.Id, ct);
    }

    private static async Task ExpiredDepositAsync(DemoCaseContext context, CancellationToken ct)
    {
        var appointment = await BookUpcomingAsync(context, Graz, "Vera", "Anzahlung-Verfallen",
            "Online gebucht und die Anzahlung nicht bezahlt: der Termin wurde automatisch storniert", ct);
        var (_, deposit) = await StartDepositAsync(context, appointment.Id, context.Now.AddDays(-2), requested: false, ct);

        await context.AtAsync(context.Now, async () =>
        {
            await ReleaseUnpaidDepositHandler.Handle(new ReleaseUnpaidDeposit(deposit.Id, context.Now), Scopes(context), ct);
            // Die Freigabe läuft mit der echten Uhr; geändert wurde der Termin wie bei allen Fällen zur Zeit des Einspielens.
            await context.Db.Appointments.Where(a => a.Id == appointment.Id)
                .ExecuteUpdateAsync(u => u.SetProperty(a => a.UpdatedAt, context.Now).SetProperty(a => a.CancelledAt, context.Now), ct);
            return true;
        }, ct);

        await RequireDepositAsync(context, deposit.Id, OnlineDepositStatus.Released, ct);
    }

    private static async Task RefundedDepositAsync(DemoCaseContext context, CancellationToken ct)
    {
        var appointment = await BookUpcomingAsync(context, Graz, "Erich", "Anzahlung-Erstattet",
            "Anzahlung bezahlt, rechtzeitig abgesagt: Beleg storniert und Geld zurück", ct);
        var deposit = await PayDepositAsync(context, appointment.Id, ct);
        DemoCaseContext.Require(await context.AtAsync(context.Now,
            () => context.Booking.CancelAsync(appointment.Id, "Gast hat online abgesagt", ct), ct));

        await VoidAndRefundAsync(context, deposit.ReceiptId!.Value, RefundOnlineDepositHandler.Reason, ct);

        await RequireDepositAsync(context, deposit.Id, OnlineDepositStatus.Refunded, ct);
    }

    private static async Task SavedCardAsync(DemoCaseContext context, CancellationToken ct)
    {
        var appointment = await BookUpcomingAsync(context, Salzburg, "Karin", "Karte-Hinterlegt",
            "Karte für die Ausfallgebühr hinterlegt, belastet wird nur bei Nichterscheinen", ct);
        await SaveCardAsync(context, appointment.Id, context.Now, ct);
    }

    private static async Task NoShowFeeAsync(DemoCaseContext context, CancellationToken ct)
    {
        await context.MoveToAsync(Salzburg, ct);
        var guest = await context.NewCustomerAsync("Armin", "Ausfallgebühr",
            "Nicht erschienen, die Ausfallgebühr wurde von der hinterlegten Karte eingezogen", ct);
        var appointment = await context.BookOpenAsync(guest.Id, context.Days([.. Past, -8, -9, -10, -11, -12, -13]), await PlaceholderGuestCases.TreatmentsAsync(context, ct),
            s => s.End < context.Now, null, ct);
        var cards = await SaveCardAsync(context, appointment.Id, appointment.Start.AddDays(-2), ct);

        await ChargeNoShowAsync(context, cards, appointment.Id, appointment.Start, ct);
    }

    private static async Task OpenVoucherOrderAsync(DemoCaseContext context, CancellationToken ct) =>
        await OrderVoucherAsync(context, "Otto", "Onlinegutschein-Offen", "Gutschein online bestellt, Zahlung noch offen", 50m, context.Now, ct);

    private static async Task CancelledVoucherOrderAsync(DemoCaseContext context, CancellationToken ct)
    {
        var (shop, order) = await OrderVoucherAsync(context, "Agnes", "Onlinegutschein-Abgebrochen",
            "Gutschein online bestellt und die Zahlung abgebrochen", 60m, context.Now, ct);
        await shop.TestPaymentAsync(order.Token, paid: false, ct);
    }

    private static async Task StuckVoucherOrderAsync(DemoCaseContext context, CancellationToken ct)
    {
        // Älter als das Zeitfenster der Nachholung (PaymentRecovery), sonst stellt sie den Gutschein nach 15 Minuten aus.
        var (shop, order) = await OrderVoucherAsync(context, "Hubert", "Onlinegutschein-Hängt",
            "Gutschein vor drei Tagen bezahlt, aber nie ausgestellt (zum Nachsehen)", 70m, context.Now.AddDays(-3), ct);
        await shop.TestPaymentAsync(order.Token, paid: true, ct);
    }

    private static async Task RefundedVoucherOrderAsync(DemoCaseContext context, CancellationToken ct)
    {
        var (shop, order) = await OrderVoucherAsync(context, "Elsa", "Onlinegutschein-Erstattet",
            "Gutschein online gekauft, danach storniert und das Geld erstattet", 80m, context.Now, ct);
        await shop.TestPaymentAsync(order.Token, paid: true, ct);
        await IssueOnlineVoucherHandler.Handle(new IssueOnlineVoucher(order.OrderId), Scopes(context), ct);
        var issued = await Online(context).VoucherOrders.AsNoTracking().FirstAsync(o => o.Id == order.OrderId, ct);
        if (issued is not { Status: VoucherOrderStatus.Issued, ReceiptId: { } receiptId })
        {
            throw new InvalidOperationException($"Gutschein nicht ausgestellt: {issued.Status}");
        }

        await VoidAndRefundAsync(context, receiptId, "Gast ist vom Kauf zurückgetreten", ct);
    }

    private static async Task PrepaidTreatwellAsync(DemoCaseContext context, CancellationToken ct)
    {
        const string Email = "paula.treatwell@example.at";
        var guest = await context.NewCustomerAsync("Paula", "Treatwell-Bezahlt", "Über Treatwell gebucht und dort schon bezahlt", ct);
        guest.Email = Email;
        await context.Db.SaveChangesAsync(ct);
        var (treatment, start) = await FreeTimeAsync(context, ct);
        var total = treatment.Price.ToString("0.00", CultureInfo.GetCultureInfo("de-AT"));

        var mail = await ReceiveTreatwellAsync(context, "TW-BEISPIEL-1", treatment.Name, start,
            ["Kunde: Paula Treatwell-Bezahlt", $"E-Mail: {Email}", "Zahlungsstatus: Online bezahlt (Treatwell Pay)", $"Gesamtbetrag: € {total}"], ct);

        Require(mail, InboundMailStatus.Booked);
    }

    private static async Task UnassignedTreatwellAsync(DemoCaseContext context, CancellationToken ct)
    {
        await context.NewCustomerAsync("Theresia", "Treatwell-Zuordnung",
            "Gleicher Name kommt ohne Kontaktdaten über Treatwell: im Posteingang zuordnen oder als neu bestätigen", ct);
        var (treatment, start) = await FreeTimeAsync(context, ct);

        var mail = await ReceiveTreatwellAsync(context, "TW-BEISPIEL-2", treatment.Name, start, ["Kunde: Theresia Treatwell-Zuordnung"], ct);

        Require(mail, InboundMailStatus.Booked);
    }

    private static async Task CollidingTreatwellAsync(DemoCaseContext context, CancellationToken ct)
    {
        var guest = await context.NewCustomerAsync("Konstanze", "Kollision-Belegt",
            "Hat das Gerät zu der Zeit, für die danach eine Treatwell-Buchung kam (im Posteingang)", ct);
        // Das Gerät gibt es nur einmal: zur selben Zeit kann auch keine andere Person ausweichen.
        var treatment = await context.Db.Treatments.AsNoTracking().Where(t => t.IsActive && t.Name.StartsWith("Hydrafacial"))
            .OrderBy(t => t.Name).FirstAsync(ct);
        var appointment = await context.BookOpenAsync(guest.Id, context.AheadDays(Ahead), [treatment.Id], s => s.Start > context.Now, null, ct);

        var mail = await ReceiveTreatwellAsync(context, "TW-BEISPIEL-3", treatment.Name, appointment.Start, ["Kunde: Kilian Doppelbuchung"], ct);

        Require(mail, InboundMailStatus.NeedsReview);
    }

    private static async Task<AppointmentDto> BookUpcomingAsync(DemoCaseContext context, string location, string firstName, string lastName,
        string note, CancellationToken ct)
    {
        await context.MoveToAsync(location, ct);
        var guest = await context.NewCustomerAsync(firstName, lastName, note, ct);
        return await context.BookOpenAsync(guest.Id, context.AheadDays(Ahead), await PlaceholderGuestCases.TreatmentsAsync(context, ct),
            s => s.Start > context.Now, null, ct);
    }

    private static async Task<(Deposits Deposits, DepositOrder Deposit)> StartDepositAsync(DemoCaseContext context, Guid appointmentId,
        DateTimeOffset at, bool requested, CancellationToken ct)
    {
        context.Clock.Now = at;
        var deposits = ActivatorUtilities.CreateInstance<Deposits>(context.Services, context.Clock, SilentMessageBus.Create());
        var appointment = await LoadAsync(context, appointmentId, ct);
        var rules = await context.Services.GetRequiredService<OnlineRules>().ForAsync(context.Location.Id, ct);
        var deposit = await deposits.AddAsync(appointment, context.Location.Currency, rules, GuestEmail(appointmentId), "de", ct, requested)
            ?? throw new InvalidOperationException("Der Standort verlangt für den Termin keine Anzahlung.");
        await deposits.StartAsync(deposit, appointment.Treatment.Name, context.Location.Name, ReturnUrl, ct);
        Online(context).ChangeTracker.Clear();
        return (deposits, deposit);
    }

    /// <summary>Anzahlung angefordert, bezahlt und als Beleg an der Kassa des Standorts.</summary>
    private static async Task<DepositOrder> PayDepositAsync(DemoCaseContext context, Guid appointmentId, CancellationToken ct)
    {
        var (deposits, deposit) = await StartDepositAsync(context, appointmentId, context.Now, requested: true, ct);
        await deposits.ConfirmPaymentAsync(deposit.Id, deposit.ProviderReference!, ct);
        await ReceiptOnlineDepositHandler.Handle(new ReceiptOnlineDeposit(deposit.Id), Scopes(context), ct);
        return await RequireDepositAsync(context, deposit.Id, OnlineDepositStatus.Receipted, ct);
    }

    private static async Task<DepositOrder> RequireDepositAsync(DemoCaseContext context, Guid depositId, OnlineDepositStatus expected,
        CancellationToken ct)
    {
        // Die Folgeschritte schlucken Fehler und merken sie sich nur; ohne diese Prüfung fiele ein gescheiterter Fall nicht auf.
        var deposit = await Online(context).Deposits.AsNoTracking().FirstAsync(d => d.Id == depositId, ct);
        return deposit.Status == expected
            ? deposit
            : throw new InvalidOperationException($"Anzahlung steht auf {deposit.Status} statt {expected}: {deposit.Error}");
    }

    /// <summary>Wie über den Link der Rezeption: Zustimmung des Gasts, dann die Karte im Testbetrieb hinterlegt; ohne Freigabefrist.</summary>
    private static async Task<CardGuarantees> SaveCardAsync(DemoCaseContext context, Guid appointmentId, DateTimeOffset at, CancellationToken ct)
    {
        context.Clock.Now = at;
        var cards = ActivatorUtilities.CreateInstance<CardGuarantees>(context.Services, context.Clock, SilentMessageBus.Create());
        var appointment = await LoadAsync(context, appointmentId, ct);
        var rules = await context.Services.GetRequiredService<OnlineRules>().ForAsync(context.Location.Id, ct);
        _ = await cards.AddAsync(appointment, context.Location.Currency, rules, GuestEmail(appointmentId), "de", consented: false, ct)
            ?? throw new InvalidOperationException("Der Standort verlangt für den Termin keine Ausfallgebühr.");
        await Online(context).SaveChangesAsync(ct);
        if (!await cards.AcceptAsync(appointment, ReturnUrl, ct) || !await cards.TestAsync(appointmentId, saved: true, ct))
        {
            throw new InvalidOperationException("Die Karte ließ sich nicht hinterlegen.");
        }

        Online(context).ChangeTracker.Clear();
        return cards;
    }

    private static async Task ChargeNoShowAsync(DemoCaseContext context, CardGuarantees cards, Guid appointmentId, DateTimeOffset start,
        CancellationToken ct)
    {
        DemoCaseContext.Require(await context.AtAsync(start.AddMinutes(30),
            () => context.Booking.ChangeStatusAsync(appointmentId, AppointmentStatus.NoShow, ct), ct));
        // Mit der echten Uhr: Der Folgeschritt misst seine Frist daran und trüge die Belastung sonst als abgelaufen ein.
        context.Clock.Now = context.Services.GetRequiredService<TimeProvider>().GetUtcNow();
        if (await cards.ChargeAsync(appointmentId, context.ReceptionUserId, ct) is not CardGuarantees.ChargeOutcome.Started)
        {
            throw new InvalidOperationException("Die Ausfallgebühr ließ sich nicht belasten.");
        }

        context.Clock.Now = context.Now;
        var guarantees = Online(context).CardGuarantees.AsNoTracking().Where(g => g.AppointmentId == appointmentId);
        await ChargeNoShowFeeHandler.Handle(new ChargeNoShowFee((await guarantees.FirstAsync(ct)).Id), Scopes(context), ct);
        var charged = await guarantees.FirstAsync(ct);
        if (charged.Status != CardGuaranteeStatus.Charged)
        {
            throw new InvalidOperationException($"Ausfallgebühr steht auf {charged.Status}: {charged.Error}");
        }
    }

    private static async Task<(VoucherShop Shop, VoucherOrderStarted Order)> OrderVoucherAsync(DemoCaseContext context, string firstName,
        string lastName, string note, decimal amount, DateTimeOffset at, CancellationToken ct)
    {
        var email = $"{DemoText.Ascii(firstName)}.gutschein@example.at";
        var buyer = await context.NewCustomerAsync(firstName, lastName, note, ct);
        buyer.Email = email;
        await context.Db.SaveChangesAsync(ct);

        context.Clock.Now = at;
        var shop = ActivatorUtilities.CreateInstance<VoucherShop>(context.Services, context.Clock, SilentMessageBus.Create());
        var request = new VoucherOrderRequest(context.Location.Id, VoucherKind.MultiPurpose, amount, null,
            new OnlineContact(firstName, lastName, email, null), null, null, true, "de");
        var outcome = await shop.OrderAsync(request, null, ct);
        Online(context).ChangeTracker.Clear();
        return outcome is VoucherShop.OrderOutcome.Started started
            ? (shop, started.Order)
            : throw new InvalidOperationException($"Gutschein ließ sich nicht bestellen: {outcome}");
    }

    /// <summary>
    /// Storno an der Kassa und Erstattung, in der Reihenfolge der Queue-Schritte. Selbst aufgerufen, damit die Erstattung beim Ende des
    /// Einspielens erledigt ist.
    /// </summary>
    private static async Task VoidAndRefundAsync(DemoCaseContext context, Guid receiptId, string reason, CancellationToken ct)
    {
        // Die Kassa mit der echten Uhr: der Beleg davor hat sie auch.
        var pos = context.Services.GetRequiredService<PosService>();
        var voided = DemoCaseContext.Require(await pos.VoidAsync(receiptId, reason, null, supervisor: true, ct));
        var refunds = ActivatorUtilities.CreateInstance<OnlineRefunds>(context.Services, SilentMessageBus.Create());
        var payment = await refunds.PaymentOfAsync(receiptId, ct) ?? throw new InvalidOperationException("Zum Beleg gibt es keine Online-Zahlung.");
        if (payment.BillId is { } billId && await pos.CloseAfterVoidAsync(billId, ct) is { } error)
        {
            throw new InvalidOperationException(error.Message);
        }

        await refunds.RequestAsync(receiptId, voided.Id, reason, null, ct);
        var requested = Online(context).Refunds.AsNoTracking().Where(r => r.ReceiptId == receiptId);
        var refund = await requested.FirstAsync(ct);
        Online(context).ChangeTracker.Clear();
        await RefundOnlinePaymentHandler.Handle(new RefundOnlinePayment(refund.Id, refund.Attempts), Scopes(context), ct);
        var result = await requested.FirstAsync(ct);
        if (result.Status != OnlineRefundStatus.Refunded)
        {
            throw new InvalidOperationException($"Erstattung steht auf {result.Status}: {result.Error}");
        }
    }

    /// <summary>
    /// Die erste freie Zeit am Nachmittag der kommenden Tage, damit die Treatwell-Buchung sicher in den Kalender passt; ist die erste
    /// Behandlung ausgebucht, die nächste.
    /// </summary>
    private static async Task<(Treatment Treatment, DateTimeOffset Start)> FreeTimeAsync(DemoCaseContext context, CancellationToken ct)
    {
        foreach (var treatmentId in await PlaceholderGuestCases.TreatmentsAsync(context, ct))
        {
            foreach (var date in context.AheadDays([.. Ahead, 1]))
            {
                var free = (await context.FreeSlotsAsync(treatmentId, date, ct)).Where(s => s.Start > context.Now).Select(s => s.Start);
                if (free.OrderBy(s => TimeZoneInfo.ConvertTime(s, context.Zone).Hour < 13).ThenBy(s => s).ToList() is [var start, ..])
                {
                    return (await context.Db.Treatments.AsNoTracking().FirstAsync(x => x.Id == treatmentId, ct), start);
                }
            }
        }

        throw new InvalidOperationException("Keine freie Zeit für die Treatwell-Buchung.");
    }

    /// <summary>Eine Treatwell-Benachrichtigung, gleich verarbeitet wie im Betrieb (Absender bestätigt).</summary>
    private static async Task<InboundMail> ReceiveTreatwellAsync(DemoCaseContext context, string reference, string treatment,
        DateTimeOffset start, IReadOnlyList<string> guestLines, CancellationToken ct)
    {
        var local = TimeZoneInfo.ConvertTime(start, context.Zone);
        var german = CultureInfo.GetCultureInfo("de-AT");
        List<string> lines =
        [
            "Hallo,", "", "Sie haben eine neue Buchung über Treatwell erhalten.", "",
            $"Buchungsnummer: {reference}",
            $"Salon: {context.Location.Name}",
            $"Leistung: {treatment}",
            $"Datum: {local.ToString("dddd, d. MMMM yyyy", german)}",
            $"Uhrzeit: {local.ToString("HH:mm", german)} Uhr",
            .. guestLines,
            "", "Ihr Treatwell-Team",
        ];
        var mail = new InboundMail
        {
            MessageId = $"<beispiel-fall-{reference}@treatwell.at>",
            From = TreatwellSender,
            FromName = "Treatwell",
            To = "termine@example.at",
            Subject = "Neue Buchung über Treatwell",
            Body = string.Join('\n', lines),
            ReceivedAt = context.Now,
            // Mit der echten Uhr: Sonst gälte die Mail sofort als liegen geblieben, und der Takt verarbeitete sie neben diesem Fall.
            QueuedAt = context.Services.GetRequiredService<TimeProvider>().GetUtcNow(),
            SenderVerified = true,
        };
        context.Db.InboundMails.Add(mail);
        await context.Db.SaveChangesAsync(ct);

        await context.AtAsync(context.Now, async () =>
        {
            // Beispieldaten ohne KI-Aufruf, auch wenn ein Schlüssel eingerichtet ist: Ein Leser ohne IAiJson liest die Mail mit den festen Regeln.
            var reader = new PlatformMailReader(new ServiceCollection().BuildServiceProvider(), context.Services.GetRequiredService<ILogger<PlatformMailReader>>());
            var processor = ActivatorUtilities.CreateInstance<MailIntakeProcessor>(context.Services, context.Booking, context.Clock,
                SilentMessageBus.Create(), reader);
            await processor.ProcessAsync(mail.Id, ct);
            return true;
        }, ct);
        return await context.Db.InboundMails.AsNoTracking().FirstAsync(m => m.Id == mail.Id, ct);
    }

    private static void Require(InboundMail mail, InboundMailStatus expected)
    {
        if (mail.Status != expected)
        {
            throw new InvalidOperationException($"Treatwell-Mail steht auf {mail.Status} statt {expected}: {mail.Note}");
        }
    }

    private static Task<Appointment> LoadAsync(DemoCaseContext context, Guid appointmentId, CancellationToken ct) =>
        context.Db.Appointments.AsNoTracking().Include(a => a.Treatment).FirstAsync(a => a.Id == appointmentId, ct);

    /// <summary>Reservierte Beispieladresse; die Gäste selbst bleiben ohne Mail, damit kein anderer Schritt sie aufgreift.</summary>
    private static string GuestEmail(Guid appointmentId) => $"gast-{appointmentId:N}@example.at";

    private static OnlineDbContext Online(DemoCaseContext context) => context.Services.GetRequiredService<OnlineDbContext>();

    private static IServiceScopeFactory Scopes(DemoCaseContext context) => context.Services.GetRequiredService<IServiceScopeFactory>();
}
