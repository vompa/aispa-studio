using System.Globalization;
using AispaStudio.Api.Access;
using AispaStudio.Api.Data;
using AispaStudio.Api.Pos;
using AispaStudio.Api.Scheduling;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Demo.Cases;

/// <summary>
/// Sonderfälle an der Kassa WIEN-1: Zahlungen, Gutscheine, Stornos, Rabatte, Anzahlungen und Belege ohne Verkauf. Alle Belege tragen die
/// Zeit des Einspielens, denn die Signaturkette erlaubt kein Zurückdatieren. Nach einem Storno ruft der Betrieb zusätzlich Erstattung und
/// Kartenterminal auf (<see cref="ReceiptVoided"/>); ohne Online-Zahlung und angebundenes Terminal ist dort nichts zu tun.
/// </summary>
internal static class CashDeskCases
{
    private const string FreeLine = "Leihbademantel";
    private const decimal CashDiscountPercent = 3m;
    private const decimal ManualDiscountPercent = 30m;
    private const decimal DepositShare = 0.3m;

    // Zuerst nur die gängigen Behandlungen über alle Tage: an einem vollen Tag kostet sonst jede weitere Behandlung eine eigene Suche.
    private const int CommonTreatments = 3;

    // So weit zurück wird der zweite Besuch eines Gastes gesucht (nur im eingespielten Zeitraum).
    private const int EarlierDays = 21;
    private static readonly TimeSpan ShortNotice = TimeSpan.FromHours(3);

    public static IReadOnlyList<DemoCase> All { get; } =
    [
        // Zuerst die Fälle mit zwei vergangenen Terminen: nach den vielen Einzelbesuchen fände sich dafür schwerer Platz.
        new("Nachgetragener Gast, Gutschein, Storno", NamedGuestVoucherVoidAsync),
        new("Mehrere Termine auf einer Rechnung", TwoAppointmentsAsync),
        new("Paket ganz verbraucht", (c, ct) => PackageAsync(c, "Paul", "Paket-Aufgebraucht", 2, 2, ct)),
        new("Trinkgeld", TipAsync),
        new("Teilzahlung", PartialPaymentAsync),
        new("Offene Rechnung", OpenBillAsync),
        new("Freie Zeile", (c, ct) => CustomLineAsync(c, "Frida", "Freiezeile", "freie Zeile auf der Rechnung", FreeLine, 6m, TaxCategory.Normal, ct)),
        new("Steuersatz 10 %", (c, ct) => CustomLineAsync(c, "Zehra", "Zehnprozent", "Position mit 10 % Umsatzsteuer", "Frühstückskorb im Ruheraum", 14m,
            TaxCategory.Reduced1, ct)),
        new("Paket teilweise verbraucht", (c, ct) => PackageAsync(c, "Pia", "Paket-Angebrochen", 5, 1, ct)),
        new("Gutschein mit Restwert", VoucherRemainderAsync),
        new("Gutschein höher als die Rechnung", VoucherAboveTotalAsync),
        new("Storno eines Gutscheinverkaufs", VoidVoucherSaleAsync),
        new("Storno einer Gutschein-Einlösung", VoidRedemptionAsync),
        new("Storno eines Produktverkaufs", VoidProductSaleAsync),
        new("Storno durch die Rezeption", VoidByReceptionAsync),
        new("Rabatt mit PIN-Freigabe", DiscountWithPinAsync),
        new("Barzahlungsrabatt", CashDiscountAsync),
        new("Kurzfrist-Aktion", LastMinuteAsync),
        new("Rechnung an eine Firma", CompanyInvoiceAsync),
        new("Anzahlung beim Kassieren abgezogen", DepositSettledAsync),
        new("Anzahlung zurückgegeben", DepositReturnedAsync),
        new("Nullbeleg", NullReceiptAsync),
        new("Ersatzbeleg nach Ausfall", SubstituteReceiptAsync),
        new("Gast ohne Namen, Anzahlung, Gast sagt ab", CancelledByGuestWithDepositAsync),
        new("Gast ohne Namen, Anzahlung, Spa sagt ab", CancelledByBusinessWithDepositAsync),
        new("Kundenrabatt, Aktion und Gutschein", CombinedDiscountsAsync),
        new("Anzahlung und Behandlungsgutschein", DepositAndTreatmentVoucherAsync),
        new("Storno eines Belegs von gestern", VoidYesterdayAsync),
    ];

    // ---------- Zahlungen ----------

    private static async Task TipAsync(DemoCaseContext context, CancellationToken ct)
    {
        var customer = await context.NewCustomerAsync("Tina", "Trinkgeld", "mit Karte bezahlt, 8 € Trinkgeld", ct);
        var visit = await VisitAsync(context, customer.Id, ct);
        var bill = await context.CreateBillAsync(customer.Id, [visit.Id], ct);
        await context.PayAsync(bill.Id, new CheckoutRequest(null, [DemoCaseContext.Card(bill.Open + 8m)], 8m), ct);
    }

    private static async Task PartialPaymentAsync(DemoCaseContext context, CancellationToken ct)
    {
        var customer = await context.NewCustomerAsync("Theo", "Teilzahlung", "Behandlung bezahlt, das Produkt noch offen", ct);
        var visit = await VisitAsync(context, customer.Id, ct);
        var bill = await context.CreateBillAsync(customer.Id, [visit.Id], ct);
        bill = await AddArticleAsync(context, bill.Id, ct);
        var treatment = bill.Lines.Single(l => l.Kind == BillLineKind.Appointment);
        await context.PayAsync(bill.Id, new CheckoutRequest([new LineAllocation(treatment.Id, treatment.Amount)], [DemoCaseContext.Card(treatment.Amount)]), ct);
    }

    private static async Task OpenBillAsync(DemoCaseContext context, CancellationToken ct)
    {
        var customer = await context.NewCustomerAsync("Oskar", "Offenerechnung", "Rechnung angelegt, noch nicht bezahlt", ct);
        var visit = await VisitAsync(context, customer.Id, ct);
        await context.CreateBillAsync(customer.Id, [visit.Id], ct);
    }

    private static async Task TwoAppointmentsAsync(DemoCaseContext context, CancellationToken ct)
    {
        var customer = await context.NewCustomerAsync("Sabine", "Sammelrechnung", "zwei Besuche aus zwei Wochen auf einer Rechnung", ct);
        var visits = await DoubleVisitAsync(context, customer.Id, ct);
        await context.CheckoutAsync(customer.Id, [.. visits.Select(v => v.Id)], ct);
    }

    private static async Task CustomLineAsync(DemoCaseContext context, string firstName, string lastName, string note, string description, decimal price,
        TaxCategory tax, CancellationToken ct)
    {
        var customer = await context.NewCustomerAsync(firstName, lastName, note, ct);
        var bill = await context.CreateBillAsync(customer.Id, [], ct);
        var line = new BillLineInput(BillLineKind.Custom, null, null, 1, price, 0, description, tax, null, null, null);
        bill = DemoCaseContext.Require(await context.Pos.AddLineAsync(bill.Id, line, supervisor: false, ct));
        await context.PayAsync(bill.Id, new CheckoutRequest(null, [DemoCaseContext.Card(bill.Open)]), ct);
    }

    private static async Task NullReceiptAsync(DemoCaseContext context, CancellationToken ct)
    {
        context.Clock.Now = context.Now;
        DemoCaseContext.Require(await context.Pos.NullReceiptAsync(await context.RegisterIdAsync(ct), ct));
    }

    /// <summary>Vor zwei Stunden ohne Verbindung bar kassiert und jetzt nacherfasst (unter 48 Stunden, also ohne Meldepflicht).</summary>
    private static async Task SubstituteReceiptAsync(DemoCaseContext context, CancellationToken ct)
    {
        var customer = await context.NewCustomerAsync("Ernst", "Ersatzbeleg", "bei einem Ausfall kassiert, später nacherfasst", ct);
        var article = await ArticleAsync(context, ct);
        context.Clock.Now = context.Now;
        var input = new SubstituteReceiptInput(Guid.CreateVersion7(), $"E-EMPFANG1-{context.Today:yyyyMMdd}-001", context.Now.AddHours(-2), customer.Id,
            null, [new SubstituteArticle(article.Id, 1)], [new PaymentInput(PaymentMethod.Cash, article.Price, null, null)], article.Price);
        var receipt = DemoCaseContext.Require(await context.Pos.ReenterSubstituteAsync(await context.RegisterIdAsync(ct), input, context.ReceptionUserId, ct));
        await context.Stock.BookReceiptAsync(receipt.Id, ct);
    }

    private static async Task CompanyInvoiceAsync(DemoCaseContext context, CancellationToken ct)
    {
        var customer = await context.NewCustomerAsync("Franziska", "Firmenbeleg", "Rechnung auf die Firma ausgestellt", ct);
        var visit = await VisitAsync(context, customer.Id, ct);
        var bill = await context.CreateBillAsync(customer.Id, [visit.Id], ct);
        var receipt = await context.PayAsync(bill.Id, new CheckoutRequest(null, [DemoCaseContext.Card(bill.Open)]), ct);
        var recipient = new InvoiceRecipient("Beispiel Handels GmbH", "Beispielgasse 7, 1010 Wien", "ATU00000000");
        DemoCaseContext.Require(await context.Pos.AddRecipientAsync(receipt.Id, recipient, context.ReceptionUserId, ct));
    }

    // ---------- Gutscheine und Pakete ----------

    private static async Task PackageAsync(DemoCaseContext context, string firstName, string lastName, int units, int used, CancellationToken ct)
    {
        var customer = await context.NewCustomerAsync(firstName, lastName, $"Paket mit {units} Behandlungen, {used} eingelöst", ct);
        IReadOnlyList<AppointmentDto> visited = used > 1
            ? await DoubleVisitAsync(context, customer.Id, ct)
            : [await VisitAsync(context, customer.Id, ct)];
        var treatment = await TreatmentOfAsync(context, visited[0].Id, ct);
        List<Guid> visits = [.. visited.Select(v => v.Id)];
        var package = await SellVoucherAsync(context, customer.Id,
            new BillLineInput(BillLineKind.Voucher, null, null, 1, null, 0, null, null, null, VoucherKind.SinglePurpose, treatment, Units: units), ct);
        var bill = await context.CreateBillAsync(customer.Id, visits, ct);
        await context.PayAsync(bill.Id, new CheckoutRequest(null, [Redeem(package, 0)]), ct);
    }

    /// <summary>Der Gast löst nur einen Teil ein und zahlt den Rest mit Karte; auf dem Gutschein bleibt Guthaben.</summary>
    private static async Task VoucherRemainderAsync(DemoCaseContext context, CancellationToken ct)
    {
        var customer = await context.NewCustomerAsync("Greta", "Gutschein-Restwert", "Gutschein teilweise eingelöst, Guthaben übrig", ct);
        var visit = await VisitAsync(context, customer.Id, ct);
        var voucher = await SellValueVoucherAsync(context, customer.Id, 100m, ct);
        var bill = await context.CreateBillAsync(customer.Id, [visit.Id], ct);
        var share = Math.Min(40m, bill.Open - 1m);
        await context.PayAsync(bill.Id, new CheckoutRequest(null, [Redeem(voucher, share), DemoCaseContext.Card(bill.Open - share)]), ct);
    }

    private static async Task VoucherAboveTotalAsync(DemoCaseContext context, CancellationToken ct)
    {
        var customer = await context.NewCustomerAsync("Hanno", "Gutschein-Höher", "Gutschein ist mehr wert als die Rechnung", ct);
        var visit = await VisitAsync(context, customer.Id, ct);
        var voucher = await SellValueVoucherAsync(context, customer.Id, 300m, ct);
        var bill = await context.CreateBillAsync(customer.Id, [visit.Id], ct);
        await context.PayAsync(bill.Id, new CheckoutRequest(null, [Redeem(voucher, bill.Open)]), ct);
    }

    // ---------- Storno ----------

    private static async Task VoidVoucherSaleAsync(DemoCaseContext context, CancellationToken ct)
    {
        var customer = await context.NewCustomerAsync("Stefan", "Storno-Gutscheinverkauf", "Gutscheinverkauf storniert", ct);
        var voucher = await SellValueVoucherAsync(context, customer.Id, 80m, ct);
        var sale = await context.Db.Vouchers.AsNoTracking().Where(v => v.Id == voucher.Id).Select(v => v.SoldOnReceiptId).SingleAsync(ct);
        await VoidAndCloseAsync(context, sale, "Falschen Betrag verkauft", ct);
    }

    private static async Task VoidRedemptionAsync(DemoCaseContext context, CancellationToken ct)
    {
        var customer = await context.NewCustomerAsync("Erwin", "Storno-Einlösung", "Einlösung storniert, Gutschein hat wieder den vollen Wert", ct);
        var voucher = await SellValueVoucherAsync(context, customer.Id, 100m, ct);
        var bill = await AddArticleAsync(context, (await context.CreateBillAsync(customer.Id, [], ct)).Id, ct);
        var receipt = await context.PayAsync(bill.Id, new CheckoutRequest(null, [Redeem(voucher, bill.Open)]), ct);
        await VoidAndCloseAsync(context, receipt.Id, "Gast möchte den Gutschein aufheben", ct);
    }

    private static async Task VoidProductSaleAsync(DemoCaseContext context, CancellationToken ct)
    {
        var customer = await context.NewCustomerAsync("Peter", "Storno-Produkt", "Produktverkauf storniert", ct);
        var bill = await AddArticleAsync(context, (await context.CreateBillAsync(customer.Id, [], ct)).Id, ct);
        var receipt = await context.PayAsync(bill.Id, new CheckoutRequest(null, [new PaymentInput(PaymentMethod.Cash, bill.Open, null, null)]), ct);
        await VoidAndCloseAsync(context, receipt.Id, "Produkt originalverpackt zurückgegeben", ct);
    }

    /// <summary>Fehlgriff beim Kassieren: die Rezeption storniert ihren eigenen Beleg gleich selbst und kassiert neu.</summary>
    private static async Task VoidByReceptionAsync(DemoCaseContext context, CancellationToken ct)
    {
        var customer = await context.NewCustomerAsync("Rosa", "Storno-Rezeption", "falsche Zahlungsart, an der Rezeption storniert und neu kassiert", ct);
        var visit = await VisitAsync(context, customer.Id, ct);
        var bill = await context.CreateBillAsync(customer.Id, [visit.Id], ct);
        var wrong = await context.PayAsync(bill.Id, new CheckoutRequest(null, [DemoCaseContext.Card(bill.Open)]), ct);
        await VoidAsync(context, wrong.Id, "Gast hat bar bezahlt", context.ReceptionUserId, supervisor: false, ct);
        await context.PayAsync(bill.Id, new CheckoutRequest(null, [new PaymentInput(PaymentMethod.Cash, bill.Open, null, null)]), ct);
    }

    /// <summary>Ein Beleg aus dem Verlauf, dessen Tag schon abgeschlossen ist: der Storno zählt zum heutigen Tag.</summary>
    private static async Task VoidYesterdayAsync(DemoCaseContext context, CancellationToken ct)
    {
        var register = await context.RegisterIdAsync(ct);
        var midnight = LocalTime.ToUtc(context.Today, TimeOnly.MinValue, context.Zone);
        var closed = await context.Db.DayClosings.AsNoTracking().Where(d => d.RegisterId == register && d.Until < midnight)
            .MaxAsync(d => d.Until, ct);
        // Die höchste Nummer ist in beiden Wegen des Einspielens derselbe Beleg.
        var receipt = await context.Db.Receipts.AsNoTracking()
            .Where(r => r.RegisterId == register && r.Kind == ReceiptKind.Sale && r.IssuedAt < closed
                && r.Payments.All(p => p.Method == PaymentMethod.Card)
                && r.Lines.All(l => l.VoucherId == null && l.DepositId == null)
                && !context.Db.AppointmentDeposits.Any(d => d.ReceiptId == r.Id)
                && !context.Db.Receipts.Any(v => v.VoidsReceiptId == r.Id))
            .OrderByDescending(r => r.Number).Select(r => r.Id).FirstAsync(ct);
        await VoidAndCloseAsync(context, receipt, DemoCaseContext.NotePrefix + "gestern doppelt kassiert", ct);
    }

    // ---------- Rabatte ----------

    private static async Task DiscountWithPinAsync(DemoCaseContext context, CancellationToken ct)
    {
        var customer = await context.NewCustomerAsync("Petra", "Pinrabatt", "30 % Rabatt, von der Inhaberin mit PIN freigegeben", ct);
        var visit = await VisitAsync(context, customer.Id, ct);
        var bill = await context.CreateBillAsync(customer.Id, [visit.Id], ct);
        var owner = await UserAsync(context, "inhaberin", ct);
        var (approver, error) = await QuickSwitch.ApproveAsync(new SupervisorApproval(owner, DemoAccounts.OwnerPin), context.Location.Id, context.Db,
            context.Services.GetRequiredService<UserManager<AispaUser>>(), context.Now, ct);
        if (approver is null)
        {
            throw new InvalidOperationException(error);
        }

        bill = DemoCaseContext.Require(await context.Pos.SetDiscountAsync(bill.Id, bill.Lines[0].Id, new LineDiscountInput(0, ManualDiscountPercent),
            supervisor: true, approver, ct));
        await context.PayAsync(bill.Id, new CheckoutRequest(null, [DemoCaseContext.Card(bill.Open)]), ct);
    }

    /// <summary>Der Barzahlungsrabatt ist sonst aus; er gilt nur für diesen Beleg und wird in jedem Fall wieder zurückgestellt.</summary>
    private static async Task CashDiscountAsync(DemoCaseContext context, CancellationToken ct)
    {
        var customer = await context.NewCustomerAsync("Barbara", "Barzahlerin", "bar bezahlt, mit 3 % Barzahlungsrabatt", ct);
        var visit = await VisitAsync(context, customer.Id, ct);
        var tenant = context.Db.Tenants.Where(t => t.Id == context.Db.CurrentTenantId);
        var before = await tenant.Select(t => t.CashDiscountPercent).SingleAsync(ct);
        await tenant.ExecuteUpdateAsync(s => s.SetProperty(t => t.CashDiscountPercent, CashDiscountPercent), ct);
        try
        {
            var bill = await context.CreateBillAsync(customer.Id, [visit.Id], ct);
            await context.PayAsync(bill.Id, new CheckoutRequest(null, [new PaymentInput(PaymentMethod.Cash, bill.Open, null, null)]), ct);
        }
        finally
        {
            await tenant.ExecuteUpdateAsync(s => s.SetProperty(t => t.CashDiscountPercent, before), CancellationToken.None);
        }
    }

    private static async Task LastMinuteAsync(DemoCaseContext context, CancellationToken ct)
    {
        var customer = await context.NewCustomerAsync("Kurt", "Kurzentschlossen", "drei Stunden vorher gebucht, Aktion an der Kassa angewendet", ct);
        var visit = await context.BookShortNoticeAsync(customer.Id, PastDays(context).Concat(context.Days(-8, -9, -10)), await PlaceholderGuestCases.TreatmentsAsync(context, ct),
            slot => slot.End < context.Now, ShortNotice, ct);
        var bill = await context.CreateBillAsync(customer.Id, [visit.Id], ct);
        bill = await ApplyPromotionAsync(context, bill.Id, DemoPromotions.LastMinuteName, ct);
        await context.PayAsync(bill.Id, new CheckoutRequest(null, [DemoCaseContext.Card(bill.Open)]), ct);
    }

    /// <summary>
    /// Jede Position bekommt nur einen Rabatt: der Kundenrabatt gilt hier nur für Produkte, die Aktion für die Behandlung, und ein Teil wird
    /// mit einem Gutschein bezahlt.
    /// </summary>
    private static async Task CombinedDiscountsAsync(DemoCaseContext context, CancellationToken ct)
    {
        var customer = await context.NewCustomerAsync("Doris", "Dreifachrabatt", "Kundenrabatt auf Produkte, Aktion auf die Behandlung, Gutschein", ct);
        customer.DiscountPercent = 10m;
        customer.DiscountScope = CustomerDiscountScope.Products;
        await context.Db.SaveChangesAsync(ct);
        var promoted = await context.Db.Promotions.AsNoTracking().Where(p => p.Name == DemoPromotions.RunningName)
            .SelectMany(p => p.Treatments).Join(context.Db.Treatments, p => p.TreatmentId, t => t.Id, (_, t) => new { t.Id, t.Name })
            .OrderBy(t => t.Name).Select(t => t.Id).ToListAsync(ct);
        var visit = await context.BookAsync(customer.Id, PastDays(context).Concat(context.Days(-8, -9, -10)), promoted,
            slot => slot.End < context.Now, ct);
        var voucher = await SellValueVoucherAsync(context, customer.Id, 50m, ct);
        var bill = await context.CreateBillAsync(customer.Id, [visit.Id], ct);
        await AddArticleAsync(context, bill.Id, ct);
        bill = await ApplyPromotionAsync(context, bill.Id, DemoPromotions.RunningName, ct);
        await context.PayAsync(bill.Id, new CheckoutRequest(null, [Redeem(voucher, 25m), DemoCaseContext.Card(bill.Open - 25m)]), ct);
    }

    // ---------- Anzahlungen ----------

    /// <summary>Die Anzahlung wird erst jetzt erfasst (Belege lassen sich nicht zurückdatieren) und beim Kassieren der Behandlung abgezogen.</summary>
    private static async Task DepositSettledAsync(DemoCaseContext context, CancellationToken ct)
    {
        var customer = await context.NewCustomerAsync("Anja", "Anzahlung-Verrechnet", "Anzahlung beim Kassieren abgezogen", ct);
        var visit = await OpenVisitAsync(context, customer.Id, ct);
        await PayDepositAsync(context, customer.Id, visit, ct);
        await context.SettleAsync([visit], ct);
        await context.CheckoutAsync(customer.Id, [visit.Id], ct);
    }

    private static async Task DepositReturnedAsync(DemoCaseContext context, CancellationToken ct)
    {
        var customer = await context.NewCustomerAsync("Anke", "Anzahlung-Retour", "Anzahlung zurückgegeben, Termin bleibt", ct);
        var appointment = await context.BookOpenAsync(customer.Id, context.AheadDays(3, 4, 5, 6, 7, 2, 1),
            await PlaceholderGuestCases.TreatmentsAsync(context, ct), slot => slot.Start > context.Now, null, ct);
        await PayDepositAsync(context, customer.Id, appointment, ct);
        await ReturnDepositAsync(context, appointment.Id, "Gast zahlt lieber alles vor Ort", ct);
    }

    /// <summary>Sagt der Gast ab, bleibt die an der Kassa bezahlte Anzahlung offen, bis die Leitung entscheidet.</summary>
    private static async Task CancelledByGuestWithDepositAsync(DemoCaseContext context, CancellationToken ct)
    {
        var (booked, _) = await GroupWithDepositAsync(context, "Gabi", "Anzahlung-Gastabsage",
            "Anzahlung für den Gast ohne Namen, die Gruppe hat abgesagt", ct);
        DemoCaseContext.Require(await context.AtAsync(context.Now,
            () => CancelGroupAsync(context, booked.GroupId, "Gast hat die ganze Gruppe abgesagt", ct), ct));
    }

    /// <summary>Sagt das Spa ab, gibt die Leitung die an der Kassa bezahlte Anzahlung von Hand zurück.</summary>
    private static async Task CancelledByBusinessWithDepositAsync(DemoCaseContext context, CancellationToken ct)
    {
        var (booked, unnamed) = await GroupWithDepositAsync(context, "Simone", "Anzahlung-Spaabsage",
            "Anzahlung für den Gast ohne Namen, das Spa hat abgesagt und sie zurückgegeben", ct);
        foreach (var appointment in booked.Appointments)
        {
            DemoCaseContext.Require(await context.AtAsync(context.Now,
                () => context.Booking.CancelAsync(appointment.Id, "Raum nach Wasserschaden gesperrt", ct, byBusiness: true), ct));
        }

        await ReturnDepositAsync(context, unnamed.Id, "Absage durch das Spa", ct);
    }

    /// <summary>
    /// Ein Behandlungsgutschein über den vollen Preis und eine Anzahlung auf denselben Termin wären zusammen zu viel; die Kassa verlangt, die
    /// Anzahlung zuerst zurückzugeben.
    /// </summary>
    private static async Task DepositAndTreatmentVoucherAsync(DemoCaseContext context, CancellationToken ct)
    {
        var customer = await context.NewCustomerAsync("Gisela", "Anzahlung-Gutschein",
            "Anzahlung zurückgegeben, dann ganz mit einem Behandlungsgutschein bezahlt", ct);
        var visit = await OpenVisitAsync(context, customer.Id, ct);
        await PayDepositAsync(context, customer.Id, visit, ct);
        var voucher = await SellVoucherAsync(context, customer.Id, new BillLineInput(BillLineKind.Voucher, null, null, 1, visit.Price, 0, null, null, null,
            VoucherKind.SinglePurpose, await TreatmentOfAsync(context, visit.Id, ct)), ct);
        await context.SettleAsync([visit], ct);
        await ReturnDepositAsync(context, visit.Id, "Gast löst stattdessen einen Gutschein ein", ct);
        var bill = await context.CreateBillAsync(customer.Id, [visit.Id], ct);
        await context.PayAsync(bill.Id, new CheckoutRequest(null, [Redeem(voucher, bill.Open)]), ct);
    }

    private static async Task NamedGuestVoucherVoidAsync(DemoCaseContext context, CancellationToken ct)
    {
        var booker = await context.NewCustomerAsync("Nadine", "Begleitung-Gutschein", "hat für sich und eine Begleitung ohne Namen gebucht", ct);
        var treatments = await PlaceholderGuestCases.TreatmentsAsync(context, ct);
        (List<GroupBookingItem>, List<GroupAreaItem>) Parts(Guid treatment) => (PlaceholderGuestCases.TwoGuests(booker.Id, treatment), []);
        IEnumerable<GroupSlot> Past(IEnumerable<GroupSlot> slots) =>
            PlaceholderGuestCases.AfternoonFirst(context, slots.Where(s => s.End < context.Now));
        var booked = await context.TryBookGroupAsync(PastDays(context), [.. treatments.Take(CommonTreatments)], Parts, Past, ct)
            ?? await context.BookGroupAsync(context.BackDays(PastOffsets), treatments, Parts, Past, ct);
        var guest = await context.NewCustomerAsync("Nico", "Nachgetragen-Storno",
            "Begleitung nachträglich eingetragen, Gutschein eingelöst, Beleg storniert", ct);
        var unnamed = await UnnamedAsync(context, booked.GroupId, ct);
        DemoCaseContext.Require(await context.AtAsync(context.Now, () => context.Booking.AssignGuestAsync(unnamed, guest.Id, ct), ct));
        var voucher = await SellValueVoucherAsync(context, booker.Id, 200m, ct);
        var bill = await context.CreateBillAsync(guest.Id, [unnamed], ct);
        var receipt = await context.PayAsync(bill.Id, new CheckoutRequest(null, [Redeem(voucher, bill.Open)]), ct);
        await VoidAndCloseAsync(context, receipt.Id, "Falschen Gutschein eingelöst", ct);
    }

    // ---------- Hilfen ----------

    private static readonly int[] PastOffsets = [-2, -3, -4, -5, -6, -1, -7, 0];

    private static IEnumerable<DateOnly> PastDays(DemoCaseContext context) => context.Days(PastOffsets);

    /// <summary>Ein abgeschlossener Besuch in den letzten Tagen.</summary>
    private static async Task<AppointmentDto> VisitAsync(DemoCaseContext context, Guid customerId, CancellationToken ct)
    {
        var visit = await OpenVisitAsync(context, customerId, ct);
        await context.SettleAsync([visit], ct);
        return visit;
    }

    /// <summary>Wie <see cref="VisitAsync"/>, aber noch „Gebucht“: erst kommt die Anzahlung.</summary>
    private static async Task<AppointmentDto> OpenVisitAsync(DemoCaseContext context, Guid customerId, CancellationToken ct)
    {
        var treatments = await PlaceholderGuestCases.TreatmentsAsync(context, ct);
        bool Past(AvailableSlot slot) => slot.End < context.Now;
        return await context.TryBookOpenAsync(customerId, PastDays(context), [.. treatments.Take(CommonTreatments)], Past, null, ct)
            ?? await context.BookOpenAsync(customerId, context.BackDays(PastOffsets), treatments, Past, null, ct);
    }

    /// <summary>
    /// Zwei Besuche mit derselben Behandlung, wenn möglich in verschiedenen Kalenderwochen. Reicht der Verlauf dafür nicht (eine Woche, eingespielt
    /// am Sonntag oder Montagfrüh), liegen beide in derselben.
    /// </summary>
    private static async Task<IReadOnlyList<AppointmentDto>> DoubleVisitAsync(DemoCaseContext context, Guid customerId, CancellationToken ct)
    {
        var first = await VisitAsync(context, customerId, ct);
        int Week(DateOnly date) => ISOWeek.GetWeekOfYear(date.ToDateTime(TimeOnly.MinValue));
        var taken = Week(LocalTime.LocalDate(first.Start, context.Zone));
        var days = context.Days([.. Enumerable.Range(1, EarlierDays).Select(i => -i), 0]).ToList();
        List<Guid> treatment = [await TreatmentOfAsync(context, first.Id, ct)];
        bool Fits(AvailableSlot slot) => slot.End < context.Now && (slot.End <= first.Start || slot.Start >= first.End);
        var second = await context.TryBookOpenAsync(customerId, days.Where(d => Week(d) != taken), treatment, Fits, null, ct)
            ?? await context.BookOpenAsync(customerId, days, treatment, Fits, null, ct);
        await context.SettleAsync([second], ct);
        return [first, second];
    }

    private static Task<Guid> TreatmentOfAsync(DemoCaseContext context, Guid appointmentId, CancellationToken ct) =>
        context.Db.Appointments.AsNoTracking().Where(a => a.Id == appointmentId).Select(a => a.TreatmentId).SingleAsync(ct);

    private static Task<string> UserAsync(DemoCaseContext context, string mailbox, CancellationToken ct) =>
        context.Db.Users.AsNoTracking().Where(u => u.Email == DemoAccounts.Email(mailbox)).Select(u => u.Id).FirstAsync(ct);

    private static Task<Article> ArticleAsync(DemoCaseContext context, CancellationToken ct) =>
        context.Db.Articles.AsNoTracking().Where(a => a.IsActive && a.Name != PosDemoData.SaunaDayPass && PosDemoData.HistoryArticles.Contains(a.Name)).OrderBy(a => a.Name).FirstAsync(ct);

    private static async Task<BillDto> AddArticleAsync(DemoCaseContext context, Guid billId, CancellationToken ct)
    {
        var line = new BillLineInput(BillLineKind.Article, null, (await ArticleAsync(context, ct)).Id, 1, null, 0, null, null, null, null, null);
        return DemoCaseContext.Require(await context.Pos.AddLineAsync(billId, line, supervisor: false, ct));
    }

    private static async Task<BillDto> ApplyPromotionAsync(DemoCaseContext context, Guid billId, string name, CancellationToken ct)
    {
        var promotion = await context.Db.Promotions.AsNoTracking().Where(p => p.Name == name).Select(p => p.Id).SingleAsync(ct);
        return DemoCaseContext.Require(await context.Pos.ApplyPromotionAsync(billId, promotion, ct));
    }

    private static async Task<VoucherDto> SellVoucherAsync(DemoCaseContext context, Guid customerId, BillLineInput line, CancellationToken ct)
    {
        var bill = await context.CreateBillAsync(customerId, [], ct);
        bill = DemoCaseContext.Require(await context.Pos.AddLineAsync(bill.Id, line, supervisor: false, ct));
        var receipt = await context.PayAsync(bill.Id, new CheckoutRequest(null, [DemoCaseContext.Card(bill.Open)]), ct);
        return receipt.IssuedVouchers.Single();
    }

    private static Task<VoucherDto> SellValueVoucherAsync(DemoCaseContext context, Guid customerId, decimal value, CancellationToken ct) =>
        SellVoucherAsync(context, customerId,
            new BillLineInput(BillLineKind.Voucher, null, null, 1, value, 0, null, null, null, VoucherKind.MultiPurpose, null), ct);

    private static PaymentInput Redeem(VoucherDto voucher, decimal amount) => new(PaymentMethod.Voucher, amount, voucher.Code, null);

    private static async Task VoidAsync(DemoCaseContext context, Guid receiptId, string reason, string userId, bool supervisor, CancellationToken ct)
    {
        context.Clock.Now = context.Now;
        var receipt = DemoCaseContext.Require(await context.Pos.VoidAsync(receiptId, reason, userId, supervisor, ct));
        await context.Stock.BookReceiptAsync(receipt.Id, ct);
    }

    /// <summary>Die Standortleitung storniert; die dadurch wieder offene Rechnung wird verworfen.</summary>
    private static async Task VoidAndCloseAsync(DemoCaseContext context, Guid receiptId, string reason, CancellationToken ct)
    {
        await VoidAsync(context, receiptId, reason, await UserAsync(context, "leitung.wien", ct), supervisor: true, ct);
        var bill = await context.Db.Receipts.AsNoTracking().Where(r => r.Id == receiptId).Select(r => r.BillId!.Value).SingleAsync(ct);
        if (await context.Pos.DeleteBillAsync(bill, ct) is { } error)
        {
            throw new InvalidOperationException(error.ToString());
        }
    }

    private static async Task PayDepositAsync(DemoCaseContext context, Guid customerId, AppointmentDto appointment, CancellationToken ct)
    {
        var amount = decimal.Round(appointment.Price * DepositShare, 2);
        var bill = await context.CreateBillAsync(customerId, [], ct);
        var line = new BillLineInput(BillLineKind.Deposit, appointment.Id, null, 1, amount, 0, null, null, null, null, null);
        bill = DemoCaseContext.Require(await context.Pos.AddLineAsync(bill.Id, line, supervisor: false, ct));
        await context.PayAsync(bill.Id, new CheckoutRequest(null, [DemoCaseContext.Card(amount)]), ct);
    }

    private static async Task ReturnDepositAsync(DemoCaseContext context, Guid appointmentId, string reason, CancellationToken ct)
    {
        context.Clock.Now = context.Now;
        var returns = new DepositReturns(context.Db, context.Pos, SilentMessageBus.Create());
        var returned = DemoCaseContext.Require(await returns.ReturnAsync(appointmentId, reason, await UserAsync(context, "leitung.wien", ct), ct));
        await context.Stock.BookReceiptAsync(returned.VoidReceipt.Id, ct);
    }

    /// <summary>Zwei kommen, die zweite Person noch ohne Namen; für sie zahlt die buchende Person eine Anzahlung.</summary>
    private static async Task<(GroupBookingResult Booked, AppointmentDto Unnamed)> GroupWithDepositAsync(DemoCaseContext context, string firstName,
        string lastName, string note, CancellationToken ct)
    {
        var booker = await context.NewCustomerAsync(firstName, lastName, note, ct);
        var booked = await PlaceholderGuestCases.BookTwoGuestsAsync(context, booker.Id, [4, 5, 6, 3, 2, 7, 1],
            slots => PlaceholderGuestCases.Upcoming(context, slots), ct);
        var id = await UnnamedAsync(context, booked.GroupId, ct);
        var unnamed = booked.Appointments.Single(a => a.Id == id);
        await PayDepositAsync(context, booker.Id, unnamed, ct);
        return (booked, unnamed);
    }

    private static Task<Guid> UnnamedAsync(DemoCaseContext context, Guid groupId, CancellationToken ct) =>
        context.Db.Appointments.AsNoTracking().Where(a => a.GroupId == groupId && a.PlaceholderGuest != null).Select(a => a.Id).SingleAsync(ct);

    private static Task<BookingOutcome> CancelGroupAsync(DemoCaseContext context, Guid groupId, string reason, CancellationToken ct) =>
        context.Booking.CancelGroupAsync(context.Location.Id, groupId, reason, ct);
}
