using System.Net;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace AispaStudio.Api.Tests;

public sealed class ReportTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static DateOnly ViennaToday =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Europe/Vienna")).DateTime);

    [Fact]
    public async Task Behandlungskarte_mit_Rezept_Vorlieben_Verlauf_und_abhakbarer_Vorbereitung()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var steps = await spa.PutAsync<List<PreparationStepDto>>($"/api/reports/treatments/{spa.MassageTreatment.Id}/preparation",
            new[] { new PreparationStepInput("Öl auf 38 °C anwärmen", 30), new PreparationStepInput("Liege mit frischem Laken", null) }, Ct);
        await spa.PutAsync<CustomerPreferences>($"/api/reports/customers/{spa.Customer.Id}/preferences",
            new CustomerPreferences("fest", "Lavendel", "24 °C", null, true, "Nacken", "Füße", null), Ct);
        var first = await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id);
        await spa.SetStatusAsync(first.Id, AppointmentStatus.Completed, Ct);
        var note = await spa.Client.PutAsJsonAsync($"/api/reports/appointments/{first.Id}/follow-up", new FollowUpNote("Mag festeren Druck im Nacken."), TestSpa.Json, Ct);
        var second = await spa.BookOkAsync(TestSpa.At(13), Ct, spa.Ben.Id);

        var firstCard = await spa.GetAsync<TreatmentCard>($"/api/reports/appointments/{first.Id}/card", Ct);
        var check = await spa.Client.PutAsJsonAsync($"/api/reports/appointments/{second.Id}/preparation/{steps[0].Id}", new PreparationCheck(true), TestSpa.Json, Ct);
        await spa.PutAsync<List<PreparationStepDto>>($"/api/reports/treatments/{spa.MassageTreatment.Id}/preparation",
            new[] { new PreparationStepInput("Öl auf 38 °C anwärmen", 30), new PreparationStepInput("Handtuch vorwärmen", 10) }, Ct);
        var card = await spa.GetAsync<TreatmentCard>($"/api/reports/appointments/{second.Id}/card", Ct);

        Assert.Equal(HttpStatusCode.NoContent, note.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, check.StatusCode);
        Assert.Equal((1, "Fragebogen fehlt (Erstbesuch)"), (firstCard.VisitNumber, firstCard.AnamnesisStatus));
        Assert.Equal((2, "Kein Fragebogen hinterlegt", "Raum A"), (card.VisitNumber, card.AnamnesisStatus, card.RoomName));
        var past = Assert.Single(card.History);
        Assert.Equal(("Anna", "Mag festeren Druck im Nacken."), (past.EmployeeName, past.Note));
        var recipe = card.Todo.Where(t => t.Source == "Rezept").ToList();
        Assert.Equal(["Öl auf 38 °C anwärmen", "Handtuch vorwärmen"], recipe.Select(t => t.Text));
        Assert.True(recipe[0].Done);
        Assert.False(recipe[1].Done);
        Assert.Equal(second.Start.AddMinutes(-30), recipe[0].DueAt);
        Assert.Contains(card.Todo, t => t.Text == "Duft: Lavendel");
        Assert.Contains(card.Todo, t => t.Text == "Nicht behandeln: Füße");
        Assert.Contains(card.Todo, t => t.Text == "Wenig Gespräch gewünscht");
        Assert.Contains(card.Todo, t => t.Source == "Notiz" && t.Text.Contains("festeren Druck", StringComparison.Ordinal));
        Assert.Contains(firstCard.Todo, t => t.Text.StartsWith("Erstbesuch", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Therapeutin_sieht_nur_den_eigenen_Tagesplan_und_eigene_Karten()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var own = await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id);
        var other = await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Ben.Id);
        using var anna = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Therapist, [spa.Location.Id], spa.Anna.Id);
        var path = $"/api/reports/locations/{spa.Location.Id}/day-plan?date={TestSpa.Monday:yyyy-MM-dd}";

        var plan = await anna.GetFromJsonAsync<DayPlanDto>(path, TestSpa.Json, Ct);
        var bens = await anna.GetAsync($"{path}&employeeId={spa.Ben.Id}", Ct);
        var ownCard = await anna.GetAsync($"/api/reports/appointments/{own.Id}/card", Ct);
        var otherCard = await anna.GetAsync($"/api/reports/appointments/{other.Id}/card", Ct);

        Assert.Equal("Anna", plan!.EmployeeName);
        Assert.Equal(own.Id, Assert.Single(plan.Cards).AppointmentId);
        Assert.Equal(TestSpa.At(9), Assert.Single(plan.Shifts).Start);
        Assert.Equal(HttpStatusCode.Forbidden, bens.StatusCode);
        Assert.Equal(HttpStatusCode.OK, ownCard.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, otherCard.StatusCode);
    }

    [Fact]
    public async Task Tagesstart_zeigt_Abwesenheit_Termine_ohne_Dienst_und_Erstbesuche()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id);
        await spa.BookOkAsync(TestSpa.At(12), Ct, spa.Ben.Id);
        await spa.PutAsync<RosterDayResult>($"/api/locations/{spa.Location.Id}/roster/{spa.Ben.Id}/{TestSpa.Monday:yyyy-MM-dd}",
            new RosterDayInput([new RosterEntry(RosterKind.Sick, null, null, null)], null), Ct);
        using var reception = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Reception, [spa.Location.Id]);
        using var therapist = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Therapist, [spa.Location.Id], spa.Anna.Id);
        var path = $"/api/reports/locations/{spa.Location.Id}/briefing?date={TestSpa.Monday:yyyy-MM-dd}";

        var briefing = await reception.GetFromJsonAsync<BriefingDto>(path, TestSpa.Json, Ct);
        var forbidden = await therapist.GetAsync(path, Ct);

        Assert.StartsWith("Heute 2 Behandlungen", briefing!.Summary, StringComparison.Ordinal);
        Assert.Contains(briefing.Staff, s => s is { Name: "Anna", State: "Dienst", Times: "09:00–17:00" });
        Assert.Contains(briefing.Staff, s => s is { Name: "Ben", State: "Krankenstand" });
        Assert.Contains(briefing.ActionNeeded, a => a.Text.Contains("Ben hat zu der Zeit keinen Dienst", StringComparison.Ordinal));
        Assert.Contains(briefing.Guests, g => g.Text.Contains("Erstbesuch", StringComparison.Ordinal));
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }

    [Fact]
    public async Task Der_Tagesstart_nennt_den_Anfangsbestand_je_Kassa_als_Zahl()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var austria = await spa.PostAsync<CashRegisterDto>("/api/pos/registers", new CashRegisterInput(spa.Location.Id, $"A-{Guid.NewGuid():N}"[..8],
            FiscalCountry.AT, "Test-Spa GmbH", "Test-Spa GmbH", "AT61 1904 3002 3457 3201", null), Ct);
        var swiss = await spa.PostAsync<CashRegisterDto>("/api/pos/registers", new CashRegisterInput(spa.Location.Id, $"C-{Guid.NewGuid():N}"[..8],
            FiscalCountry.CH, "Test-Spa AG", "Test-Spa AG", "CH93 0076 2011 6238 5295 7", null), Ct);
        var path = $"/api/reports/locations/{spa.Location.Id}/briefing?date={TestSpa.Monday:yyyy-MM-dd}";

        var before = await spa.GetAsync<BriefingDto>(path, Ct);
        await spa.PostAsync<DayClosingDto>($"/api/pos/registers/{austria.Id}/day-closings", new DayClosingInput(1250.50m, null), Ct);
        var after = await spa.GetAsync<BriefingDto>(path, Ct);

        // Given zwei aktive Kassen ohne Abschluss; Then hat jede einen Eintrag ohne Betrag und mit der Währung ihres Landes
        Assert.Equal(2, before.Registers!.Count);
        Assert.Equal(("EUR", (decimal?)null), (Assert.Single(before.Registers, r => r.RegisterId == austria.Id).Currency, Assert.Single(before.Registers, r => r.RegisterId == austria.Id).OpeningCash));
        Assert.Equal(("CHF", (decimal?)null), (Assert.Single(before.Registers, r => r.RegisterId == swiss.Id).Currency, Assert.Single(before.Registers, r => r.RegisterId == swiss.Id).OpeningCash));
        // When die österreichische Kassa mit 1.250,50 abgeschlossen wurde; Then ist das ihr Anfangsbestand als Zahl, die andere bleibt ohne
        var closed = Assert.Single(after.Registers!, r => r.RegisterId == austria.Id);
        Assert.Equal((austria.Code, 1250.50m), (closed.Code, closed.OpeningCash));
        Assert.Null(Assert.Single(after.Registers!, r => r.RegisterId == swiss.Id).OpeningCash);
        // Und der Satz für die KI steht wörtlich fest: Sein Wortlaut geht in den Fingerabdruck der gespeicherten Zusammenfassungen ein, eine Änderung lässt sie neu erzeugen
        Assert.Contains(after.Register, i => i.Text == $"Kassa {austria.Code}: Anfangsbestand laut letztem Abschluss 1.250,50 €.");
        Assert.Contains(after.Register, i => i.Text == $"Kassa {swiss.Code}: noch kein Tagesabschluss.");
    }

    [Fact]
    public async Task Tagesstart_und_Verlauf_nennen_die_Waehrung_des_Standorts()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var l = spa.Location;
        await spa.PutAsync<LocationDto>($"/api/locations/{l.Id}", new LocationInput(l.Name, l.TimeZone, "CHF", l.OpeningHours, l.Region, l.Contact), Ct);
        var register = await spa.PostAsync<CashRegisterDto>("/api/pos/registers", new CashRegisterInput(l.Id, $"C-{Guid.NewGuid():N}"[..8],
            FiscalCountry.CH, "Test-Spa AG", "Test-Spa AG", "CH93 0076 2011 6238 5295 7", null), Ct);
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, []), Ct);
        await spa.PostAsync<BillDto>($"/api/pos/bills/{bill.Id}/lines",
            new BillLineInput(BillLineKind.Custom, null, null, 1, 24m, 0, "Tee", TaxCategory.Normal, null, null, null), Ct);
        await spa.PostAsync<ReceiptDto>($"/api/pos/bills/{bill.Id}/checkout", new CheckoutRequest(null, [new PaymentInput(PaymentMethod.Cash, 24m, null, null)]), Ct);
        await spa.PostAsync<DayClosingDto>($"/api/pos/registers/{register.Id}/day-closings", new DayClosingInput(150m, null), Ct);

        var briefing = await spa.GetAsync<BriefingDto>($"/api/reports/locations/{l.Id}/briefing?date={TestSpa.Monday:yyyy-MM-dd}", Ct);
        var feed = await spa.GetAsync<ActivityPage>($"/api/locations/{l.Id}/history?kinds=Paid", Ct);

        Assert.Contains(briefing.Register, i => i.Text == $"Kassa {register.Code}: Anfangsbestand laut letztem Abschluss 150,00 CHF.");
        Assert.StartsWith("Bezahlt bar: 24,00 CHF", Assert.Single(feed.Items).Text, StringComparison.Ordinal);

        // Auch der Preis am Standort steht im Verlauf der Behandlung in seiner Währung.
        var t = spa.MassageTreatment;
        await spa.PutAsync<TreatmentDto>($"/api/treatments/{t.Id}", new TreatmentInput(t.Name, t.DurationMinutes, t.PreparationMinutes, t.FollowUpMinutes,
            t.BasePrice ?? t.Price, t.RequiredQualificationIds, t.RoomIds, t.EquipmentIds, t.Category, [new TreatmentLocationPriceDto(l.Id, 89m)]), Ct);
        var prices = await spa.GetAsync<List<HistoryEntry>>($"/api/treatments/{t.Id}/history", Ct);
        Assert.Contains(prices, e => e.Text.StartsWith($"Preis am Standort {l.Name} auf 89,00 CHF gesetzt", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Management_Kennzahlen_und_Pflichtberichte()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await spa.PostAsync<CashRegisterDto>("/api/pos/registers", new CashRegisterInput(spa.Location.Id, $"R-{Guid.NewGuid():N}"[..14],
            FiscalCountry.AT, "Test-Spa GmbH", "Test-Spa GmbH", "AT61 1904 3002 3457 3201", null), Ct);
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, []), Ct);
        await spa.PostAsync<BillDto>($"/api/pos/bills/{bill.Id}/lines",
            new BillLineInput(BillLineKind.Custom, null, null, 1, 12.50m, 0, "Tee", TaxCategory.Normal, null, null, null), Ct);
        await spa.PostAsync<ReceiptDto>($"/api/pos/bills/{bill.Id}/checkout", new CheckoutRequest(null, [new PaymentInput(PaymentMethod.Cash, 12.50m, null, null)]), Ct);
        var done = await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id);
        var missed = await spa.BookOkAsync(TestSpa.At(12), Ct, spa.Ben.Id);
        await spa.BookOkAsync(TestSpa.At(14), Ct, spa.Anna.Id);
        await spa.SetStatusAsync(done.Id, AppointmentStatus.Completed, Ct);
        await spa.SetStatusAsync(missed.Id, AppointmentStatus.NoShow, Ct);
        await spa.PutAsync<RosterDayResult>($"/api/locations/{spa.Location.Id}/roster/{spa.Ben.Id}/2027-03-08",
            new RosterDayInput([new RosterEntry(RosterKind.Sick, null, null, null)], null), Ct);
        using var reception = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Reception, [spa.Location.Id]);

        var report = await ManagementAtAsync(spa, AfterAppointments, ViennaToday, TestSpa.Monday);
        var compliance = await spa.GetAsync<ComplianceReportDto>($"/api/reports/locations/{spa.Location.Id}/compliance?date=2027-03-15", Ct);
        var forbidden = await reception.GetAsync($"/api/reports/locations/{spa.Location.Id}/compliance?date=2027-03-15", Ct);

        decimal Kpi(string key) => report.Kpis.Single(k => k.Key == key).Value!.Value;
        Assert.Equal(12.50m, Kpi("revenue"));
        Assert.Equal(10.42m, Kpi("revenueNet"));
        Assert.Equal(2, Kpi("appointments"));
        Assert.Equal(33.3m, Kpi("noShowRate"));
        Assert.Equal(1, Kpi("newCustomers"));
        Assert.Equal(0m, report.Kpis.Single(k => k.Key == "revenue").Previous);
        Assert.Equal(new RevenueLine("Bar", null, 12.50m, 12.50m), Assert.Single(report.RevenueByPayment));
        var massage = Assert.Single(report.Treatments);
        Assert.Equal((2, 0m), (massage.Appointments, massage.NetRevenue));
        Assert.Contains("2 Termine noch nicht kassiert.", report.Alerts);
        Assert.Contains(report.Alerts, a => a.StartsWith("No-Show-Quote", StringComparison.Ordinal));
        Assert.Contains(report.Employees, e => e.Name == "Anna" && e.TreatmentHours > 0);

        var kasse = Assert.Single(compliance.Registers);
        Assert.Equal($"/api/v1/pos/registers/{register.Id}/dep", kasse.ExportPath);
        Assert.Contains(kasse.Duties, d => d.Contains("Jahresbeleg", StringComparison.Ordinal));
        Assert.NotNull(kasse.StartedAt);
        var anna = compliance.WorkingTime.Single(w => w.Name == "Anna");
        var ben = compliance.WorkingTime.Single(w => w.Name == "Ben");
        Assert.Equal((40m, 5), (anna.PlannedHours, anna.WorkDays));
        Assert.Equal((32m, 4, 1), (ben.PlannedHours, ben.WorkDays, ben.SickDays));
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }

    [Fact]
    public async Task Verkaufter_Mehrzweckgutschein_ist_kein_Umsatz_der_Leistungen()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await RegisterAsync(spa);
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, []), Ct);
        bill = await spa.PostAsync<BillDto>($"/api/pos/bills/{bill.Id}/lines",
            new BillLineInput(BillLineKind.Custom, null, null, 1, 12.50m, 0, "Tee", TaxCategory.Normal, null, null, null), Ct);
        await CheckoutAsync(spa, bill);
        var voucher = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, []), Ct);
        voucher = await spa.PostAsync<BillDto>($"/api/pos/bills/{voucher.Id}/lines",
            new BillLineInput(BillLineKind.Voucher, null, null, 1, 50m, 0, null, null, null, VoucherKind.MultiPurpose, null), Ct);
        await CheckoutAsync(spa, voucher);

        var report = await ManagementAsync(spa, ViennaToday, ViennaToday);

        // Given ein Tee (12,50 € brutto, 10,42 € netto) und ein verkaufter Mehrzweckgutschein (50 €, eine Verbindlichkeit)
        // Then enthält „Umsatz brutto“ den Gutschein (bleibt so), der Umsatz und der Durchschnittsbon ohne Gutscheinverkauf aber nicht
        Assert.Equal(62.50m, Kpi(report, "revenue"));
        Assert.Equal(10.42m, Kpi(report, "serviceRevenueNet"));
        Assert.Equal(10.42m, Kpi(report, "serviceAverageTicket"));
    }

    [Fact]
    public async Task Folgetermin_zählt_auch_wenn_er_inzwischen_stattgefunden_hat()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var visit = await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id);
        var followUp = await spa.BookOkAsync(TestSpa.At(10, date: TestSpa.Monday.AddDays(7)), Ct, spa.Anna.Id);
        await spa.SetStatusAsync(visit.Id, AppointmentStatus.Completed, Ct);
        await spa.SetStatusAsync(followUp.Id, AppointmentStatus.Completed, Ct);

        var report = await ManagementAsync(spa, TestSpa.Monday, TestSpa.Monday);

        // Given der Gast war am Montag da und hatte eine Woche später schon den nächsten Termin, der inzwischen stattgefunden hat
        // Then hat er für den Montag einen Folgetermin gebucht
        Assert.Equal(100m, Kpi(report, "rebookingRate"));
    }

    [Fact]
    public async Task Umsatz_je_Behandlung_und_Person_kommt_aus_dem_Beleg_mit_Rabatt()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await RegisterAsync(spa);
        var appointment = await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id);
        await spa.SetStatusAsync(appointment.Id, AppointmentStatus.CheckedIn, Ct);
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, []), Ct);
        bill = await spa.PostAsync<BillDto>($"/api/pos/bills/{bill.Id}/lines",
            new BillLineInput(BillLineKind.Appointment, appointment.Id, null, 1, null, 10m, null, null, null, null, null), Ct);
        await CheckoutAsync(spa, bill);

        var report = await ManagementAsync(spa, ViennaToday, TestSpa.Monday);

        // Given eine Massage zum Terminpreis 79 €, kassiert mit 10 € Rabatt: 69 € brutto, 57,50 € netto
        // Then zählen Behandlung und Person 57,50 € (laut Terminpreis wären es 65,83 €); die Massage dauert 50 Minuten,
        // je Behandlungsstunde sind das 69 € (laut Terminpreis 79 €)
        Assert.Equal(69m, Kpi(report, "revenue"));
        Assert.Equal(57.50m, Assert.Single(report.Treatments).NetRevenue);
        Assert.Equal(69m, report.Employees.Single(e => e.Name == "Anna").RevenuePerHour);
    }

    [Fact]
    public async Task Mit_Einzweckgutschein_bezahlte_Behandlung_zählt_null_Euro_und_ist_kassiert()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await RegisterAsync(spa);
        var sale = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, []), Ct);
        sale = await spa.PostAsync<BillDto>($"/api/pos/bills/{sale.Id}/lines",
            new BillLineInput(BillLineKind.Voucher, null, null, 1, 79m, 0, null, null, null, VoucherKind.SinglePurpose, spa.MassageTreatment.Id), Ct);
        var voucher = Assert.Single((await CheckoutAsync(spa, sale)).IssuedVouchers);
        var appointment = await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id);
        await spa.SetStatusAsync(appointment.Id, AppointmentStatus.CheckedIn, Ct);
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, [appointment.Id]), Ct);
        await spa.PostAsync<ReceiptDto>($"/api/pos/bills/{bill.Id}/checkout",
            new CheckoutRequest(null, [new PaymentInput(PaymentMethod.Voucher, 0, voucher.Code, null)]), Ct);

        var report = await ManagementAsync(spa, ViennaToday, TestSpa.Monday);

        // Given ein Einzweckgutschein für die Massage, heute verkauft (Umsatz 65,83 € netto) und am Montag eingelöst
        // Then zählt die Behandlung 0 €, weil der Umsatz schon beim Verkauf entstand, und sie gilt als kassiert
        Assert.Equal(65.83m, Kpi(report, "serviceRevenueNet"));
        Assert.Equal(0m, Assert.Single(report.Treatments).NetRevenue);
        Assert.DoesNotContain(report.Alerts, a => a.Contains("nicht kassiert", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Stornierter_Beleg_nimmt_den_Umsatz_der_Behandlung_zurück()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await RegisterAsync(spa);
        var appointment = await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id);
        await spa.SetStatusAsync(appointment.Id, AppointmentStatus.CheckedIn, Ct);
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, [appointment.Id]), Ct);
        var receipt = await CheckoutAsync(spa, bill);
        await spa.PostAsync<ReceiptDto>($"/api/pos/receipts/{receipt.Id}/void", new VoidRequest("Falsche Behandlung"), Ct);

        var report = await ManagementAtAsync(spa, AfterAppointments, ViennaToday, TestSpa.Monday);

        // Given die Massage wurde kassiert und der Beleg storniert; Then zählt sie 0 € und ist wieder offen
        Assert.Equal(0m, Assert.Single(report.Treatments).NetRevenue);
        Assert.Contains("1 Termin noch nicht kassiert.", report.Alerts);
    }

    [Fact]
    public async Task Marge_rechnet_jeden_Termin_mit_den_Kosten_seines_Monats()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await spa.PutAsync<LocationCostSettingsDto>($"/api/costs/locations/{spa.Location.Id}/settings", new LocationCostSettingsDto(30m, 30m, 891m, 50, 75), Ct);
        var february = TestSpa.Monday.AddDays(-7);
        await spa.BookOkAsync(TestSpa.At(10, date: february), Ct, spa.Anna.Id);
        await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id);
        async Task<decimal> UnitCostAsync(string month) =>
            (await spa.GetAsync<CostAnalysisDto>($"/api/costs/locations/{spa.Location.Id}/analysis?month={month}", Ct))
            .Treatments.Single(t => t.TreatmentId == spa.MassageTreatment.Id).Total!.Value;
        var (februaryCost, marchCost) = (await UnitCostAsync("2027-02"), await UnitCostAsync("2027-03"));

        var report = await ManagementAsync(spa, february, TestSpa.Monday);

        // Given je ein noch nicht kassierter Termin im Februar und im März, deren Monate verschiedene Stückkosten haben
        // Then ist die Marge je Termin der Mittelwert beider Monate, nicht zweimal die Kosten des März
        Assert.NotEqual(februaryCost, marchCost);
        Assert.Equal(Math.Round(-(februaryCost + marchCost) / 2, 2), Assert.Single(report.Treatments).MarginPerAppointment);
    }

    [Fact]
    public async Task Kleine_Kassendifferenz_unter_fünf_Euro_ist_keine_Warnung()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await RegisterAsync(spa);
        await spa.PostAsync<DayClosingDto>($"/api/pos/registers/{register.Id}/day-closings", new DayClosingInput(1.38m, null), Ct);

        var report = await ManagementAsync(spa, ViennaToday, ViennaToday);

        // Given ein Tagesabschluss mit 1,38 € zu viel in der Lade; Then steht das nicht unter den Warnungen
        Assert.DoesNotContain(report.Alerts, a => a.StartsWith("Kassendifferenzen", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Kassendifferenz_steht_je_Tag_mit_Überschuss_und_Fehlbetrag_und_nur_mit_Beträgen()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var over = await RegisterAsync(spa);
        var under = await RegisterAsync(spa);
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(under.Id, null, []), Ct);
        bill = await spa.PostAsync<BillDto>($"/api/pos/bills/{bill.Id}/lines",
            new BillLineInput(BillLineKind.Custom, null, null, 1, 12.50m, 0, "Tee", TaxCategory.Normal, null, null, null), Ct);
        await CheckoutAsync(spa, bill);
        await spa.PostAsync<DayClosingDto>($"/api/pos/registers/{over.Id}/day-closings", new DayClosingInput(1.38m, null), Ct);
        await spa.PostAsync<DayClosingDto>($"/api/pos/registers/{under.Id}/day-closings", new DayClosingInput(10m, null), Ct);
        using var manager = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Manager, [spa.Location.Id]);

        var report = await ManagementAsync(spa, ViennaToday, ViennaToday);
        var plain = (await manager.GetFromJsonAsync<ManagementReportDto>(
            $"/api/reports/locations/{spa.Location.Id}/management?from={ViennaToday:yyyy-MM-dd}&until={ViennaToday:yyyy-MM-dd}", TestSpa.Json, Ct))!;

        // Given eine Kassa mit 1,38 € zu viel und eine mit 2,50 € zu wenig am selben Tag; Then heben sie sich in der Tageszeile nicht auf
        Assert.Equal(new CashDifferenceDay(ViennaToday, 2, 1.38m, -2.50m, -1.12m), Assert.Single(report.CashDifferences!));
        // And ohne „Berichte mit Beträgen“ fehlt die Auswertung
        Assert.Null(plain.CashDifferences);
    }

    [Fact]
    public async Task Umsatzsteuer_je_Satz_summiert_die_Beträge_der_Belege_und_nur_mit_Beträgen()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await RegisterAsync(spa);
        async Task SellAsync(decimal amount, TaxCategory category)
        {
            var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, []), Ct);
            bill = await spa.PostAsync<BillDto>($"/api/pos/bills/{bill.Id}/lines",
                new BillLineInput(BillLineKind.Custom, null, null, 1, amount, 0, "Tee", category, null, null, null), Ct);
            await CheckoutAsync(spa, bill);
        }

        await SellAsync(0.99m, TaxCategory.Normal);
        await SellAsync(0.99m, TaxCategory.Normal);
        await SellAsync(11m, TaxCategory.Reduced1);
        using var manager = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Manager, [spa.Location.Id]);

        var report = await ManagementAsync(spa, ViennaToday, ViennaToday);
        var plain = (await manager.GetFromJsonAsync<ManagementReportDto>(
            $"/api/reports/locations/{spa.Location.Id}/management?from={ViennaToday:yyyy-MM-dd}&until={ViennaToday:yyyy-MM-dd}", TestSpa.Json, Ct))!;

        // Given zwei Belege zu 0,99 € mit 20 % (je Beleg 0,83 € netto und 0,16 € Steuer) und einer zu 11 € mit 10 %
        // Then zählt je Satz die Summe der Belege (1,66 und 0,32), nicht der neu gerechnete Satz über den Zeitraum (1,65 und 0,33)
        Assert.Equal([new TaxLineDto(TaxCategory.Normal, 20m, 1.98m, 1.66m, 0.32m), new TaxLineDto(TaxCategory.Reduced1, 10m, 11m, 10m, 1m)], report.TaxByRate!);
        // And ohne „Berichte mit Beträgen“ fehlt die Auswertung
        Assert.Null(plain.TaxByRate);
    }

    [Fact]
    public async Task Wertgutscheinverkauf_und_Rappenrundung_stehen_als_nicht_steuerbar_und_in_keinem_Steuersatz()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var austria = await RegisterAsync(spa);
        var swiss = await spa.PostAsync<CashRegisterDto>("/api/pos/registers", new CashRegisterInput(spa.Location.Id, $"C-{Guid.NewGuid():N}"[..8],
            FiscalCountry.CH, "Test-Spa AG", "Test-Spa AG", "CH93 0076 2011 6238 5295 7", null), Ct);
        async Task<BillDto> BillAsync(Guid register, BillLineInput line)
        {
            var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register, null, []), Ct);
            return await spa.PostAsync<BillDto>($"/api/pos/bills/{bill.Id}/lines", line, Ct);
        }

        await CheckoutAsync(spa, await BillAsync(austria.Id, new BillLineInput(BillLineKind.Custom, null, null, 1, 12m, 0, "Massage", TaxCategory.Normal, null, null, null)));
        await CheckoutAsync(spa, await BillAsync(austria.Id, new BillLineInput(BillLineKind.Voucher, null, null, 1, 50m, 0, null, null, null, VoucherKind.MultiPurpose, null)));
        var rounded = await BillAsync(swiss.Id, new BillLineInput(BillLineKind.Custom, null, null, 1, 10.03m, 0, "Tee", TaxCategory.Normal, null, null, null));
        await spa.PostAsync<ReceiptDto>($"/api/pos/bills/{rounded.Id}/checkout", new CheckoutRequest(null, [new PaymentInput(PaymentMethod.Cash, 10.05m, null, null)]), Ct);

        var report = await ManagementAsync(spa, ViennaToday, ViennaToday);

        // Given eine Behandlung zu 12 €, ein Wertgutschein zu 50 € und eine Schweizer Barzahlung mit 0,02 Rundung; Then steht kein 0-%-Satz in der Tabelle
        Assert.Equal([new TaxLineDto(TaxCategory.Normal, 8.1m, 10.03m, 9.28m, 0.75m), new TaxLineDto(TaxCategory.Normal, 20m, 12m, 10m, 2m)], report.TaxByRate!);
        // And beides steht getrennt als nicht steuerbar
        Assert.Equal([new NonTaxableAmount("Wertgutscheine (nicht steuerbar)", 50m), new NonTaxableAmount("Rundungsdifferenz (5 Rappen)", 0.02m)], report.NotTaxable!);
    }

    [Fact]
    public async Task Lohnkosten_sind_eingetragene_Stunden_mal_Stundensatz_und_nur_mit_beiden_Rechten()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var day = ViennaToday.AddDays(-1);
        var zone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Vienna");
        DateTimeOffset At(int hour) => new(TimeZoneInfo.ConvertTimeToUtc(day.ToDateTime(new TimeOnly(hour, 0)), zone), TimeSpan.Zero);
        await spa.PutAsync<EmployeeCostDto>($"/api/costs/employees/{spa.Anna.Id}", new EmployeeCostInput(36m), Ct);
        await spa.PutAsync<LocationCostSettingsDto>($"/api/costs/locations/{spa.Location.Id}/settings", new LocationCostSettingsDto(0m, 30m, 0m, 70, 75), Ct);
        foreach (var (employee, from, until) in new[] { (spa.Anna.Id, 9, 12), (spa.Anna.Id, 13, 17), (spa.Ben.Id, 8, 12) })
        {
            await spa.PostAsync<TimeRecordDto>($"/api/locations/{spa.Location.Id}/time-records", new TimeRecordInput(employee, At(from), At(until), "laut Stundenzettel"), Ct);
        }

        var path = $"/api/reports/locations/{spa.Location.Id}/management?from={day:yyyy-MM-dd}&until={day:yyyy-MM-dd}";
        async Task<IReadOnlyList<LaborCostRow>?> SeenByAsync(HttpClient client) => (await client.GetFromJsonAsync<ManagementReportDto>(path, TestSpa.Json, Ct))!.LaborCosts;
        using var backoffice = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Backoffice, [spa.Location.Id]);
        using var manager = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Manager, [spa.Location.Id]);
        using var reception = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Reception, [spa.Location.Id]);
        var receptionId = (await reception.GetFromJsonAsync<CurrentUser>("/api/auth/me", TestSpa.Json, Ct))!.Id;
        (await spa.Client.PutAsJsonAsync($"/api/staff/{receptionId}",
            new StaffAccessInput(StaffRole.Reception, false, [spa.Location.Id], null, true, AmountReports: true), TestSpa.Json, Ct)).EnsureSuccessStatusCode();

        var rows = (await SeenByAsync(backoffice))!;

        // Given Anna 3 und 4 Stunden mit eigenem Satz 36 €, Ben 4 Stunden ohne eigenen Satz (Standard 30 €)
        Assert.Equal([new LaborCostRow(spa.Anna.Id, "Anna", 7m, 36m, false, 252m), new LaborCostRow(spa.Ben.Id, "Ben", 4m, 30m, true, 120m)], rows);
        // And die Standortleitung ohne „Berichte mit Beträgen“ und die Rezeption mit diesem Recht sehen keine Lohnkosten
        Assert.Null(await SeenByAsync(manager));
        Assert.Null(await SeenByAsync(reception));
    }

    [Fact]
    public async Task Offene_Gutscheine_nennen_den_Behandlungsgutschein_wie_die_Kassa()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await RegisterAsync(spa);
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, []), Ct);
        bill = await spa.PostAsync<BillDto>($"/api/pos/bills/{bill.Id}/lines",
            new BillLineInput(BillLineKind.Voucher, null, null, 1, 80m, 0, null, null, null, VoucherKind.SinglePurpose, spa.MassageTreatment.Id), Ct);
        await CheckoutAsync(spa, bill);

        var report = await ManagementAsync(spa, ViennaToday, ViennaToday);

        Assert.Equal("Behandlungsgutschein", Assert.Single(report.OpenVouchers!.Rows).Kind);
    }

    [Fact]
    public async Task Offene_Gutscheine_stehen_einzeln_mit_maskiertem_Code_und_nur_mit_Beträgen()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await RegisterAsync(spa);
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, []), Ct);
        bill = await spa.PostAsync<BillDto>($"/api/pos/bills/{bill.Id}/lines",
            new BillLineInput(BillLineKind.Voucher, null, null, 1, 80m, 0, null, null, null, VoucherKind.MultiPurpose, null), Ct);
        var code = Assert.Single((await CheckoutAsync(spa, bill)).IssuedVouchers).Code;
        var path = $"/api/reports/locations/{spa.Location.Id}/management?from={ViennaToday:yyyy-MM-dd}&until={ViennaToday:yyyy-MM-dd}";
        using var manager = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Manager, [spa.Location.Id]);

        var json = await spa.Client.GetStringAsync(path, Ct);
        var report = await ManagementAsync(spa, ViennaToday, ViennaToday);
        var plain = (await manager.GetFromJsonAsync<ManagementReportDto>(path, TestSpa.Json, Ct))!;

        // Given ein verkaufter Wertgutschein zu 80 €; Then steht er mit den letzten vier Zeichen in der Liste, der volle Code nirgends im Bericht
        Assert.Equal(new OpenVoucherRow($"••••{code[^4..]}", "Wertgutschein", ViennaToday, null, 80m, null, false, "EUR"), Assert.Single(report.OpenVouchers!.Rows));
        Assert.Equal((1, 80m), (report.OpenVouchers.Count, report.OpenVouchers.Balance));
        Assert.DoesNotContain(code, json, StringComparison.Ordinal);
        // And ohne „Berichte mit Beträgen“ fehlt die Liste
        Assert.Null(plain.OpenVouchers);
    }

    [Fact]
    public async Task Stornos_unter_24_Stunden_zählen_nach_dem_Zeitpunkt_der_Absage_und_ohne_Absagen_des_Betriebs()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var booked = new List<AppointmentDto>();
        foreach (var (hour, employee) in new[] { (10, spa.Anna.Id), (12, spa.Anna.Id), (14, spa.Anna.Id), (10, spa.Ben.Id), (14, spa.Ben.Id) })
        {
            booked.Add(await spa.BookOkAsync(TestSpa.At(hour), Ct, employee));
        }

        foreach (var appointment in booked.Take(4))
        {
            await spa.PostAsync<AppointmentDto>($"/api/appointments/{appointment.Id}/cancel", new CancelAppointmentRequest(null), Ct);
        }

        await spa.PostAsync<AppointmentDto>($"/api/appointments/{booked[4].Id}/cancel", new CancelAppointmentRequest(null), Ct);
        await using (var db = new Npgsql.NpgsqlConnection(fixture.ConnectionString))
        {
            await db.OpenAsync(Ct);
            async Task ExecuteAsync(string sql)
            {
                await using var command = new Npgsql.NpgsqlCommand(sql, db);
                Assert.Equal(1, await command.ExecuteNonQueryAsync(Ct));
            }

            string CancellationOf(Guid id) => $$"""row_key = '{"Id": "{{id}}"}'::jsonb AND changes ? 'Status'""";
            // Den Zeitpunkt der Absage setzt der Test im Verlauf: knapp unter, genau auf der Grenze und nach Beginn; beim vierten fehlt der Eintrag.
            var moments = new[] { booked[0].Start.AddHours(-24).AddMinutes(1), booked[1].Start.AddHours(-24), booked[2].Start.AddMinutes(5) };
            for (var i = 0; i < moments.Length; i++)
            {
                await ExecuteAsync($"UPDATE sync.history SET changed_at = '{moments[i]:O}' WHERE {CancellationOf(booked[i].Id)}");
            }

            await ExecuteAsync($"DELETE FROM sync.history WHERE {CancellationOf(booked[3].Id)}");
            await ExecuteAsync($"""UPDATE aispa."Appointments" SET "CancelledByBusiness" = TRUE WHERE "Id" = '{booked[4].Id}'""");
        }

        var report = await ManagementAsync(spa, TestSpa.Monday, TestSpa.Monday);

        // Given vier Stornos durch Gäste (eine Minute unter 24 Stunden, genau 24 Stunden, nach Beginn, ohne Eintrag) und eine Absage des Betriebs
        Assert.Equal(new LateCancellationSummary(1, 1, 1, 1), report.LateCancellations);
    }

    [Fact]
    public async Task Krankenstand_steht_nur_als_Summe_der_Tage_und_nie_für_die_Rezeption()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        foreach (var (employee, date) in new[] { (spa.Anna.Id, TestSpa.Monday), (spa.Ben.Id, TestSpa.Monday), (spa.Anna.Id, TestSpa.Monday.AddDays(-1)) })
        {
            await spa.PutAsync<RosterDayResult>($"/api/locations/{spa.Location.Id}/roster/{employee}/{date:yyyy-MM-dd}",
                new RosterDayInput([new RosterEntry(RosterKind.Sick, null, null, null)], null), Ct);
        }

        var root = $"/api/reports/locations/{spa.Location.Id}/management";
        var query = $"from={TestSpa.Monday:yyyy-MM-dd}&until={TestSpa.Monday:yyyy-MM-dd}";
        using var backoffice = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Backoffice, [spa.Location.Id]);
        using var manager = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Manager, [spa.Location.Id]);
        using var reception = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Reception, [spa.Location.Id]);
        var receptionId = (await reception.GetFromJsonAsync<CurrentUser>("/api/auth/me", TestSpa.Json, Ct))!.Id;
        (await spa.Client.PutAsJsonAsync($"/api/staff/{receptionId}",
            new StaffAccessInput(StaffRole.Reception, false, [spa.Location.Id], null, true, AmountReports: true), TestSpa.Json, Ct)).EnsureSuccessStatusCode();
        async Task<SickLeaveSummary?> SeenByAsync(HttpClient client) => (await client.GetFromJsonAsync<ManagementReportDto>($"{root}?{query}", TestSpa.Json, Ct))!.SickLeave;
        async Task<bool> InWorkbookAsync(HttpClient client)
        {
            var bytes = await client.GetByteArrayAsync($"{root}/export?{query}&format=xlsx&content=report", Ct);
            using var workbook = new ClosedXML.Excel.XLWorkbook(new MemoryStream(bytes));
            return workbook.Worksheets.Any(s => s.Name == "Krankenstand");
        }

        // Given am Montag zwei Personen krank, am Vortag eine; Then sehen Backoffice und Standortleitung nur die Tage zusammen
        Assert.Equal(new SickLeaveSummary(2, 1), await SeenByAsync(backoffice));
        Assert.Equal(new SickLeaveSummary(2, 1), await SeenByAsync(manager));
        Assert.True(await InWorkbookAsync(manager));
        // And die Rezeption sieht sie auch mit „Berichte mit Beträgen“ weder im Bericht noch in der Arbeitsmappe
        Assert.Null(await SeenByAsync(reception));
        Assert.False(await InWorkbookAsync(reception));

        // And die Pflichtberichte nennen den Krankenstand je Person nur denselben Rollen, die Rezeption bekommt keinen Wert
        async Task<(bool Hidden, int Days)> InComplianceAsync(HttpClient client)
        {
            var compliance = (await client.GetFromJsonAsync<ComplianceReportDto>($"/api/reports/locations/{spa.Location.Id}/compliance?date={TestSpa.Monday:yyyy-MM-dd}", TestSpa.Json, Ct))!;
            return (compliance.SickLeaveHidden, compliance.WorkingTime.Sum(w => w.SickDays));
        }

        Assert.Equal((false, 2), await InComplianceAsync(backoffice));
        Assert.Equal((false, 2), await InComplianceAsync(manager));
        Assert.Equal((true, 0), await InComplianceAsync(reception));
    }

    [Fact]
    public async Task Stornos_durch_Gäste_ohne_automatische_Freigaben_und_bereinigte_Dubletten()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var cases = new[]
        {
            (10, spa.Anna.Id, "Gast verhindert"),
            (12, spa.Anna.Id, "Freigegeben: Anzahlung nicht bezahlt"),
            (14, spa.Anna.Id, "Freigegeben: keine Karte für die Ausfallgebühr hinterlegt"),
            (10, spa.Ben.Id, "Doppelt übernommene Treatwell-Buchung TW-4711"),
            (12, spa.Ben.Id, "Vormerkung freigegeben"),
        };
        foreach (var (hour, employee, reason) in cases)
        {
            var appointment = await spa.BookOkAsync(TestSpa.At(hour), Ct, employee);
            await spa.PostAsync<AppointmentDto>($"/api/appointments/{appointment.Id}/cancel", new CancelAppointmentRequest(reason), Ct);
        }

        var report = await ManagementAsync(spa, TestSpa.Monday, TestSpa.Monday);

        // Given ein Storno des Gastes, zwei automatische Freigaben, eine vom Team freigegebene Vormerkung und eine bereinigte Treatwell-Dublette, alle lange vor Beginn
        Assert.Equal(new LateCancellationSummary(0, 1, 0, 0, 3), report.LateCancellations);
    }

    [Fact]
    public async Task Einzweckgutschein_bleibt_Umsatz_und_Gutscheine_zählen_verkauft_und_eingelöst()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await RegisterAsync(spa);
        var gifts = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, []), Ct);
        await spa.PostAsync<BillDto>($"/api/pos/bills/{gifts.Id}/lines",
            new BillLineInput(BillLineKind.Voucher, null, null, 1, 100m, 0, null, null, null, VoucherKind.SinglePurpose, spa.MassageTreatment.Id), Ct);
        gifts = await spa.PostAsync<BillDto>($"/api/pos/bills/{gifts.Id}/lines",
            new BillLineInput(BillLineKind.Voucher, null, null, 1, 40m, 0, null, null, null, VoucherKind.MultiPurpose, null), Ct);
        var sold = await CheckoutAsync(spa, gifts);
        var value = sold.IssuedVouchers.Single(v => v.Kind == VoucherKind.MultiPurpose);
        var tea = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, []), Ct);
        tea = await spa.PostAsync<BillDto>($"/api/pos/bills/{tea.Id}/lines",
            new BillLineInput(BillLineKind.Custom, null, null, 1, 12.50m, 0, "Tee", TaxCategory.Normal, null, null, null), Ct);
        await spa.PostAsync<ReceiptDto>($"/api/pos/bills/{tea.Id}/checkout",
            new CheckoutRequest(null, [new PaymentInput(PaymentMethod.Voucher, 12.50m, value.Code, null)]), Ct);

        var report = await ManagementAsync(spa, ViennaToday, ViennaToday);

        // Given ein Einzweckgutschein für die Massage (100 €, beim Verkauf mit 20 % versteuert), ein Wertgutschein (40 €)
        // und ein Tee (12,50 €), der mit dem Wertgutschein bezahlt wurde
        // Then bleibt der Einzweckgutschein Umsatz, der Tee wird es beim Einlösen, der Wertgutschein beim Verkauf nicht
        Assert.Equal(93.75m, Kpi(report, "serviceRevenueNet"));
        Assert.Equal(140m, Kpi(report, "vouchersSold"));
        Assert.Equal(12.50m, Kpi(report, "vouchersRedeemed"));
    }

    [Fact]
    public async Task Hinweis_wenn_die_Vorperiode_vor_dem_ersten_Termin_beginnt()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id);

        var firstWeek = await ManagementAsync(spa, TestSpa.Monday, TestSpa.Monday.AddDays(6));
        var secondWeek = await ManagementAsync(spa, TestSpa.Monday.AddDays(7), TestSpa.Monday.AddDays(13));

        // Given der erste Termin des Standorts am Montag; Then fehlt der Woche davor der Verlauf, der Woche danach nicht
        Assert.Contains(firstWeek.Alerts, a => a.StartsWith("Vergleich reicht vor den Beginn der Aufzeichnung am 01.03.2027", StringComparison.Ordinal));
        Assert.DoesNotContain(secondWeek.Alerts, a => a.StartsWith("Vergleich reicht", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Vergleich_waehlbar_Vormonat_und_Vorjahr_nennen_ihren_Zeitraum_und_ohne_Angabe_bleibt_es_die_Vorperiode()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var path = $"/api/reports/locations/{spa.Location.Id}/management?from=2026-11-01&until=2026-11-26";

        var standard = await spa.GetAsync<ManagementReportDto>(path, Ct);
        var month = await spa.GetAsync<ManagementReportDto>(path + "&compare=month", Ct);
        var year = await spa.GetAsync<ManagementReportDto>(path + "&compare=year", Ct);
        var wholeMonth = await spa.GetAsync<ManagementReportDto>(
            $"/api/reports/locations/{spa.Location.Id}/management?from=2026-11-01&until=2026-11-30&compare=month", Ct);
        var unknown = await spa.Client.GetAsync(path + "&compare=week", Ct);

        // Given der 1. bis 26. November; Then gilt ohne Angabe der gleich lange Zeitraum davor, „month“ ist 1. bis 26. Oktober und „year“ der Vorjahreszeitraum,
        // ein ganzer November wird mit dem ganzen Oktober verglichen und eine unbekannte Wahl abgelehnt
        Assert.Equal((new DateOnly(2026, 10, 6), new DateOnly(2026, 10, 31)), (standard.CompareFrom, standard.CompareUntil));
        Assert.Equal((new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 26)), (month.CompareFrom, month.CompareUntil));
        Assert.Equal((new DateOnly(2025, 11, 1), new DateOnly(2025, 11, 26)), (year.CompareFrom, year.CompareUntil));
        Assert.Equal(new DateOnly(2026, 10, 31), wholeMonth.CompareUntil);
        Assert.Equal(global::System.Net.HttpStatusCode.BadRequest, unknown.StatusCode);
    }

    [Fact]
    public async Task Kennzahlen_sagen_ob_ein_hoeherer_Wert_gut_ist_und_neutrale_Werte_bleiben_leer()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);

        var report = await ManagementAsync(spa, TestSpa.Monday, TestSpa.Monday);

        // Then ist mehr Umsatz gut, mehr No-Shows sind schlecht und offene Gutscheine sind weder noch
        Assert.True(report.Kpis.Single(k => k.Key == "revenue").HigherIsBetter);
        Assert.False(report.Kpis.Single(k => k.Key == "noShowRate").HigherIsBetter);
        Assert.Null(report.Kpis.Single(k => k.Key == "voucherLiabilities").HigherIsBetter);
    }

    [Fact]
    public async Task Offene_Gutscheine_sagen_ganzer_Betrieb_erst_bei_mehreren_Standorten()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);

        var single = (await ManagementAsync(spa, TestSpa.Monday, TestSpa.Monday)).Kpis;
        _ = await AnswerKit.LocationAsync(spa, "Zweiter Standort", null);
        var several = (await ManagementAsync(spa, TestSpa.Monday, TestSpa.Monday)).Kpis;

        // Given ein Standort; Then bleibt die Kachel ohne Zusatz; When ein zweiter Standort dazukommt, Then sagt nur die betriebsweite Kachel „ganzer Betrieb“ (T-129)
        Assert.Null(single.Single(k => k.Key == "voucherLiabilities").Note);
        Assert.Equal("ganzer Betrieb", several.Single(k => k.Key == "voucherLiabilities").Note);
        Assert.Single(several, k => k.Note is not null);
    }

    [Fact]
    public async Task Künftiger_Termin_ohne_Beleg_ist_keine_Warnung()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id);

        var before = await ManagementAtAsync(spa, TestSpa.At(9), TestSpa.Monday, TestSpa.Monday);
        var after = await ManagementAtAsync(spa, AfterAppointments, TestSpa.Monday, TestSpa.Monday);

        // Given ein Termin am Montag um 10 Uhr ohne Beleg; Then fehlt die Kassa-Warnung, solange er nicht vorbei ist, und steht, sobald er vorbei ist
        Assert.DoesNotContain(before.Alerts, a => a.Contains("nicht kassiert", StringComparison.Ordinal));
        Assert.Contains("1 Termin noch nicht kassiert.", after.Alerts);
    }

    [Fact]
    public async Task Deckungsbeitrag_ist_Belegumsatz_minus_Vollkosten_des_Monats_und_Umsatz_je_Behandlungsstunde_aus_dem_Beleg()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await spa.PutAsync<LocationCostSettingsDto>($"/api/costs/locations/{spa.Location.Id}/settings", new LocationCostSettingsDto(30m, 30m, 891m, 50, 75), Ct);
        var register = await RegisterAsync(spa);
        var appointment = await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id);
        await spa.SetStatusAsync(appointment.Id, AppointmentStatus.CheckedIn, Ct);
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, []), Ct);
        bill = await spa.PostAsync<BillDto>($"/api/pos/bills/{bill.Id}/lines",
            new BillLineInput(BillLineKind.Appointment, appointment.Id, null, 1, null, 10m, null, null, null, null, null), Ct);
        await CheckoutAsync(spa, bill);
        var marchCost = (await spa.GetAsync<CostAnalysisDto>($"/api/costs/locations/{spa.Location.Id}/analysis?month=2027-03", Ct))
            .Treatments.Single(t => t.TreatmentId == spa.MassageTreatment.Id).Total!.Value;

        var report = await ManagementAsync(spa, ViennaToday, TestSpa.Monday);

        // Given eine Massage (50 Minuten) im März, mit 10 € Rabatt kassiert: 57,50 € netto statt 65,83 € laut Terminpreis
        // Then ist der Deckungsbeitrag 57,50 € minus die Vollkosten des März, und je Behandlungsstunde zählen 69 € aus dem Beleg
        Assert.Equal(57.50m - marchCost, Kpi(report, "contributionMargin"));
        Assert.Equal(Math.Round((57.50m - marchCost) / 57.50m * 100, 1), Kpi(report, "contributionMarginRate"));
        Assert.Equal(69m, Kpi(report, "serviceRevenuePerTreatmentHour"));
        Assert.Equal(57.50m, Kpi(report, "revenuePerGuest"));
    }

    [Fact]
    public async Task Marge_und_Deckungsbeitrag_im_Bericht_sieht_nur_wer_Betraege_sieht_und_den_Standort_verwaltet()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await spa.PutAsync<LocationCostSettingsDto>($"/api/costs/locations/{spa.Location.Id}/settings", new LocationCostSettingsDto(200m, 30m, 891m, 50, 75), Ct);
        var register = await RegisterAsync(spa);
        var appointment = await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id);
        await spa.SetStatusAsync(appointment.Id, AppointmentStatus.CheckedIn, Ct);
        await CheckoutAsync(spa, await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, [appointment.Id]), Ct));
        using var backoffice = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Backoffice, [spa.Location.Id]);

        var full = await ManagementAsync(spa, ViennaToday, TestSpa.Monday);
        var reduced = (await backoffice.GetFromJsonAsync<ManagementReportDto>(
            $"/api/reports/locations/{spa.Location.Id}/management?from={ViennaToday:yyyy-MM-dd}&until={TestSpa.Monday:yyyy-MM-dd}", TestSpa.Json, Ct))!;

        // Given eine kassierte Massage, deren Vollkosten über dem Umsatz liegen; Then sieht die Inhaberin Marge, Deckungsbeitrag, Warnung und beide Hinweise
        var treatment = Assert.Single(full.Treatments);
        Assert.True(treatment.MarginPerAppointment < 0);
        string[] marginInsights = ["margin", $"treatmentMargin:{treatment.TreatmentId}"];
        Assert.Equal(marginInsights, full.Insights!.Select(i => i.Key).Intersect(marginInsights));
        // And dem Backoffice fehlen genau diese Werte; Umsatz je Behandlung, die übrigen Kennzahlen, Warnungen und Hinweise bleiben
        Assert.False(reduced.AmountsHidden);
        Assert.Equal(treatment with { MarginPerAppointment = null }, Assert.Single(reduced.Treatments));
        Assert.Equal(full.Kpis.Where(k => k.Key is not ("contributionMargin" or "contributionMarginRate")), reduced.Kpis);
        Assert.Contains(treatment.Name, Assert.Single(full.Alerts.Except(reduced.Alerts)), StringComparison.Ordinal);
        Assert.Equal(full.Insights!.Where(i => !marginInsights.Contains(i.Key)), reduced.Insights);
    }

    [Fact]
    public async Task Entgangener_Umsatz_steht_für_No_Show_und_Storno_getrennt_und_weniger_ist_besser()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        foreach (var (hour, employee) in new[] { (10, spa.Anna.Id), (12, spa.Ben.Id) })
        {
            var missed = await spa.BookOkAsync(TestSpa.At(hour), Ct, employee);
            await spa.SetStatusAsync(missed.Id, AppointmentStatus.NoShow, Ct);
        }

        var cancelled = await spa.BookOkAsync(TestSpa.At(14), Ct, spa.Anna.Id);
        await spa.PostAsync<AppointmentDto>($"/api/appointments/{cancelled.Id}/cancel", new CancelAppointmentRequest(null), Ct);

        var report = await ManagementAsync(spa, TestSpa.Monday, TestSpa.Monday);

        // Given zwei Massagen zu 79 € ohne Erscheinen und eine stornierte; Then fehlen 158 € durch No-Show und 79 € durch Storno
        Assert.Equal(158m, Kpi(report, "lostRevenueNoShow"));
        Assert.Equal(79m, Kpi(report, "lostRevenueCancellation"));
        Assert.False(report.Kpis.Single(k => k.Key == "lostRevenueNoShow").HigherIsBetter);
    }

    [Fact]
    public async Task Verlauf_hat_bis_62_Tage_einen_Punkt_je_Tag_und_darüber_einen_je_Woche()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await spa.BookOkAsync(TestSpa.At(10, date: TestSpa.Monday.AddDays(1)), Ct, spa.Anna.Id);

        var days = await ManagementAsync(spa, TestSpa.Monday, TestSpa.Monday.AddDays(61));
        var weeks = await ManagementAsync(spa, TestSpa.Monday, TestSpa.Monday.AddDays(62));

        // Given ein Termin am Dienstag; Then zeigen 62 Tage 62 Tagespunkte und 63 Tage neun Wochen von Montag bis Sonntag, je mit dem Termin am richtigen Punkt
        Assert.Equal(62, days.Trend!.Count);
        Assert.Equal((TestSpa.Monday.AddDays(1), TestSpa.Monday.AddDays(1), 1), (days.Trend[1].From, days.Trend[1].Until, days.Trend[1].Appointments));
        Assert.Equal(9, weeks.Trend!.Count);
        Assert.Equal((TestSpa.Monday, TestSpa.Monday.AddDays(6), 1), (weeks.Trend[0].From, weeks.Trend[0].Until, weeks.Trend[0].Appointments));
        Assert.Equal(0, weeks.Trend[1].Appointments);
    }

    [Fact]
    public void Ohne_Betragsrecht_fehlen_Deckungsbeitrag_Anteile_aus_Umsätzen_und_der_Umsatz_im_Verlauf()
    {
        var shown = new ManagementReportDto(Guid.Empty, TestSpa.Monday, TestSpa.Monday,
            [new("contributionMarginRate", "Deckungsbeitrag in Prozent", 40, 35, "%", true), new("productShare", "Produktanteil", 12, 10, "%", true),
                new("staffUtilization", "Auslastung Personal", 60, 50, "%", true)],
            [], [], [], [], [], Trend: [new(TestSpa.Monday, TestSpa.Monday, 100m, 2, 50m)]);

        var hidden = Reporting.ManagementReports.WithoutAmounts(shown);

        // Then bleiben Auslastung und Anzahl, Quoten aus Geldbeträgen und der Umsatz je Tag fehlen
        Assert.Equal(["staffUtilization"], hidden.Kpis.Select(k => k.Key));
        Assert.Equal(new TrendPoint(TestSpa.Monday, TestSpa.Monday, null, 2, 50m), Assert.Single(hidden.Trend!));
    }

    [Fact]
    public async Task Auslastung_nach_Wochentag_und_Tageszeit_teilt_Termine_an_den_Grenzen_und_Termine_stehen_nach_Herkunft()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await spa.BookOkAsync(TestSpa.At(9, 10), Ct, spa.Ben.Id);
        await spa.BookOkAsync(TestSpa.At(10, 30), Ct, spa.Anna.Id);

        var report = await ManagementAsync(spa, TestSpa.Monday, TestSpa.Monday);

        // Given Anna und Ben im Dienst von 9 bis 17 Uhr, eine Massage um 9:10 und eine um 10:30 (50 Minuten, 20 davon nach 11 Uhr)
        // Then ist der Vormittag zu 80 von 240 Minuten belegt, der Mittag zu 20 von 360, der Nachmittag leer und der Abend ohne Dienst
        Assert.Equal(new WeekdayLoad(DayOfWeek.Monday, 33.3m, 5.6m, 0m, null), Assert.Single(report.LoadByWeekday!));
        Assert.Equal(50m, report.WeakLoadBelow);
        Assert.Equal([new ChannelKpi(AppointmentSource.Reception, "Rezeption", 2)], report.Channels);
        Assert.Equal(2, report.Rooms!.Sum(r => r.Appointments));
    }

    [Fact]
    public async Task Abwandernde_Stammgäste_haben_drei_Besuche_seit_über_90_Tagen_keinen_und_keinen_künftigen_Termin_und_ihr_Name_bleibt_aus_den_KI_Fakten()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var udo = await spa.PostAsync<CustomerDto>("/api/customers", new CustomerInput("Udo", $"Bald{Guid.NewGuid():N}", null, null, null, null), Ct);
        var ida = await spa.PostAsync<CustomerDto>("/api/customers", new CustomerInput("Ida", $"Selten{Guid.NewGuid():N}", null, null, null, null), Ct);
        foreach (var hour in new[] { 10, 12, 14 })
        {
            await spa.BookOkAsync(TestSpa.At(hour), Ct, spa.Anna.Id);
            await spa.BookOkAsync(TestSpa.At(hour), Ct, spa.Ben.Id, customer: udo.Id);
        }

        await spa.BookOkAsync(TestSpa.At(16), Ct, spa.Anna.Id, customer: ida.Id);
        await spa.BookOkAsync(TestSpa.At(16), Ct, spa.Ben.Id, customer: ida.Id);
        var later = TestSpa.Monday.AddDays(105);
        await spa.BookOkAsync(TestSpa.At(10, date: later), Ct, spa.Anna.Id, customer: udo.Id);

        var report = await ManagementAtAsync(spa, TestSpa.At(10, date: TestSpa.Monday.AddDays(98)), TestSpa.Monday, TestSpa.Monday);

        // Given 98 Tage nach drei Besuchen von Eva und Udo und zwei von Ida; Udo hat noch einen Termin vor sich
        // Then wandert nur Eva ab, mit letztem Besuch und drei Besuchen, und die Fakten für die KI nennen die Anzahl, nicht ihren Namen
        Assert.Equal(1, Kpi(report, "lapsingRegulars"));
        var eva = Assert.Single(report.LapsingGuests!);
        Assert.Equal((spa.Customer.Id, TestSpa.Monday, 3), (eva.CustomerId, eva.LastVisit, eva.Visits));
        Assert.NotNull(report.TopGuests);
        var facts = Reporting.ManagementSummaries.FactsText(report);
        Assert.Contains("Abwandernde Stammgäste (heute): 1", facts, StringComparison.Ordinal);
        Assert.DoesNotContain(eva.Name, facts, StringComparison.Ordinal);

        // And ohne das Recht auf Gästenamen (so rufen KI-Kommentar und Mail auf) fehlen die Listen
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<Tenancy.TenantContext>().Use(spa.TenantId);
        var withoutNames = await scope.ServiceProvider.GetRequiredService<Reporting.ManagementReports>()
            .ManagementAsync(spa.Location.Id, TestSpa.Monday, TestSpa.Monday, true, Ct);
        Assert.Null(withoutNames!.LapsingGuests);
        Assert.Null(withoutNames.TopGuests);
    }

    [Fact]
    public async Task Vorschau_zeigt_vier_Wochen_ab_heute_mit_gebuchtem_Umsatz_und_gebuchter_Auslastung()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id);
        await spa.BookOkAsync(TestSpa.At(10, date: TestSpa.Monday.AddDays(7)), Ct, spa.Anna.Id);

        var report = await ManagementAtAsync(spa, TestSpa.At(8), TestSpa.Monday, TestSpa.Monday);

        // Given heute ist der Testmontag, je Montag eine Massage zu 79 € und Anna und Ben je acht Stunden im Dienst
        // Then zeigen die ersten beiden Wochen je einen Termin, 79 € und 50 von 960 Minuten, die letzten zwei nichts
        Assert.Equal(TestSpa.Monday, report.ForecastAsOf);
        Assert.Equal(
            [
                new ForecastWeek(TestSpa.Monday, TestSpa.Monday.AddDays(6), 1, 79m, 5.2m),
                new ForecastWeek(TestSpa.Monday.AddDays(7), TestSpa.Monday.AddDays(13), 1, 79m, 5.2m),
                new ForecastWeek(TestSpa.Monday.AddDays(14), TestSpa.Monday.AddDays(20), 0, 0m, 0m),
                new ForecastWeek(TestSpa.Monday.AddDays(21), TestSpa.Monday.AddDays(27), 0, 0m, 0m),
            ], report.Forecast);
    }

    [Fact]
    public void Ohne_Betragsrecht_fehlen_die_Ausgaben_der_besten_Gäste_und_der_gebuchte_Umsatz_der_Vorschau()
    {
        var shown = new ManagementReportDto(Guid.Empty, TestSpa.Monday, TestSpa.Monday, [], [], [], [], [], [])
        {
            TopGuests = [new(Guid.Empty, "Eva", 3, 240m)],
            Forecast = [new(TestSpa.Monday, TestSpa.Monday.AddDays(6), 4, 316m, 20m)],
        };

        var hidden = Reporting.ManagementReports.WithoutAmounts(shown);

        // Then bleiben Besuche, Termine und Auslastung, die Beträge fehlen
        Assert.Equal(new GuestKpi(Guid.Empty, "Eva", 3, null), Assert.Single(hidden.TopGuests!));
        Assert.Equal(new ForecastWeek(TestSpa.Monday, TestSpa.Monday.AddDays(6), 4, null, 20m), Assert.Single(hidden.Forecast!));
    }

    private static decimal Kpi(ManagementReportDto report, string key) => report.Kpis.Single(k => k.Key == key).Value!.Value;

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    /// <summary>Die Testtermine liegen am Montag zwischen 9 und 17 Uhr; mit dieser Uhr sind sie alle vorbei, egal wann der Test läuft.</summary>
    private static DateTimeOffset AfterAppointments => TestSpa.At(23);

    /// <summary>
    /// Bericht mit fester Uhr. Angemeldet wird an dieser API, ein Cookie der Test-API von heute wäre dort schon abgelaufen (wie in <see cref="PosDayListTests"/>);
    /// Belege und Termine entstehen vorher mit der echten Uhr.
    /// </summary>
    private async Task<ManagementReportDto> ManagementAtAsync(TestSpa spa, DateTimeOffset now, DateOnly from, DateOnly until)
    {
        await using var host = fixture.Factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<TimeProvider>(new FixedTime(now))));
        using var anonymous = host.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var signIn = await anonymous.PostAsJsonAsync("/api/auth/dev/register",
            new DevRegistration($"test-{Guid.NewGuid():N}@aispa.test", "Test Person", StaffRole.Owner, [spa.Location.Id], null), TestSpa.Json, Ct);
        signIn.EnsureSuccessStatusCode();
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        client.DefaultRequestHeaders.Add("Cookie", string.Join("; ", signIn.Headers.GetValues("Set-Cookie").Select(c => c.Split(';')[0])));
        return (await client.GetFromJsonAsync<ManagementReportDto>(
            $"/api/reports/locations/{spa.Location.Id}/management?from={from:yyyy-MM-dd}&until={until:yyyy-MM-dd}", TestSpa.Json, Ct))!;
    }

    private static Task<ManagementReportDto> ManagementAsync(TestSpa spa, DateOnly from, DateOnly until) =>
        spa.GetAsync<ManagementReportDto>($"/api/reports/locations/{spa.Location.Id}/management?from={from:yyyy-MM-dd}&until={until:yyyy-MM-dd}", Ct);

    [Fact]
    public async Task Mail_aus_der_Maske_enthält_weder_die_Gutscheinliste_noch_den_Krankenstand()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await RegisterAsync(spa);
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, []), Ct);
        bill = await spa.PostAsync<BillDto>($"/api/pos/bills/{bill.Id}/lines",
            new BillLineInput(BillLineKind.Voucher, null, null, 1, 80m, 0, null, null, null, VoucherKind.MultiPurpose, null), Ct);
        var code = Assert.Single((await CheckoutAsync(spa, bill)).IssuedVouchers).Code;
        await spa.PutAsync<RosterDayResult>($"/api/locations/{spa.Location.Id}/roster/{spa.Anna.Id}/{TestSpa.Monday:yyyy-MM-dd}",
            new RosterDayInput([new RosterEntry(RosterKind.Sick, null, null, null)], null), Ct);
        var query = $"from={TestSpa.Monday:yyyy-MM-dd}&until={TestSpa.Monday:yyyy-MM-dd}";
        var root = $"/api/reports/locations/{spa.Location.Id}/management";
        var to = $"leitung-{Guid.NewGuid():N}@example.at";

        var saved = PdfText.Text(await spa.Client.GetByteArrayAsync($"{root}/pdf?{query}", Ct));
        using var sent = await spa.Client.PostAsJsonAsync($"{root}/send?{query}", new SendDocumentRequest(to), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.Accepted, sent.StatusCode);
        var mail = await fixture.Mailbox.WaitForAsync(to, m => m.Attachments is { Count: > 0 }, Ct, TimeSpan.FromSeconds(60));
        var mailed = PdfText.Text(Assert.Single(mail.Attachments!).Content);

        // Given ein offener Gutschein und ein Krankenstand; Then stehen beide im gespeicherten PDF und keines im PDF an die eingetippte Adresse
        var masked = $"••••{code[^4..]}";
        Assert.Contains(masked, saved, StringComparison.Ordinal);
        Assert.Contains("Krankenstandstage", saved, StringComparison.Ordinal);
        Assert.DoesNotContain(masked, mailed, StringComparison.Ordinal);
        Assert.DoesNotContain("Krankenstandstage", mailed, StringComparison.Ordinal);
    }

    private static Task<CashRegisterDto> RegisterAsync(TestSpa spa) =>
        spa.PostAsync<CashRegisterDto>("/api/pos/registers", new CashRegisterInput(spa.Location.Id, $"R-{Guid.NewGuid():N}"[..14],
            FiscalCountry.AT, "Test-Spa GmbH", "Test-Spa GmbH", "AT61 1904 3002 3457 3201", null), Ct);

    private static Task<ReceiptDto> CheckoutAsync(TestSpa spa, BillDto bill) =>
        spa.PostAsync<ReceiptDto>($"/api/pos/bills/{bill.Id}/checkout", new CheckoutRequest(null, [new PaymentInput(PaymentMethod.Cash, bill.Open, null, null)]), Ct);
}
