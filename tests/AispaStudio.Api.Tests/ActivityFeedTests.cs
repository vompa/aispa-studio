using System.Net;
using AispaStudio.Api.Data;
using AispaStudio.Api.MailIntake;
using AispaStudio.Api.Online;
using AispaStudio.Api.Pos;
using AispaStudio.Api.Sync;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace AispaStudio.Api.Tests;

/// <summary>
/// Seite „Verlauf“ (Arbeitsanweisung Verlauf, Aufgabe A): <c>GET /api/locations/{id}/history</c> liefert alles, was im Betrieb passiert ist, seitenweise und
/// gefiltert; Zahlungen kommen aus der Kassa dazu und stehen auch im Verlauf des Termins. Die Einträge entstehen zur echten Uhrzeit, die Termine liegen im März 2027.
/// </summary>
public sealed class ActivityFeedTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly TimeZoneInfo Vienna = TimeZoneInfo.FindSystemTimeZoneById("Europe/Vienna");

    private static DateOnly ViennaToday => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, Vienna).DateTime);

    private static string Path(TestSpa spa, string query = "") => $"/api/locations/{spa.Location.Id}/history{query}";

    [Fact]
    public async Task Buchen_Verschieben_Stornieren_und_Status_stehen_neueste_zuerst_mit_Art_Gast_Person_und_Werten()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var appointment = await spa.BookOkAsync(TestSpa.At(14), Ct, spa.Anna.Id);
        _ = await spa.PostAsync<AppointmentDto>($"/api/appointments/{appointment.Id}/move", new MoveAppointmentRequest(TestSpa.At(15, 30), spa.Anna.Id, null, null), Ct);
        await spa.SetStatusAsync(appointment.Id, AppointmentStatus.CheckedIn, Ct);
        _ = await spa.PostAsync<AppointmentDto>($"/api/appointments/{appointment.Id}/cancel", new CancelAppointmentRequest("Gast krank"), Ct);

        var page = await spa.GetAsync<ActivityPage>(Path(spa), Ct);

        var texts = page.Items.Where(i => i.AppointmentId == appointment.Id).Select(i => (i.Kind, i.Text)).ToList();
        Assert.Equal(
        [
            (ActivityKind.Cancelled, "Storniert von Test Person: Gast krank"),
            (ActivityKind.StatusChanged, "Eingecheckt automatisch"),
            (ActivityKind.Moved, "Verschoben von Test Person: 14:00 → 15:30"),
            (ActivityKind.Booked, "Angelegt von Test Person"),
        ], texts);
        var moved = page.Items.Single(i => i.Kind == ActivityKind.Moved);
        Assert.Equal(("Test Person", ActivityChannel.Reception, spa.Customer.Id, spa.MassageTreatment.Id, spa.Anna.Id),
            (moved.Actor, moved.Channel, moved.CustomerId, moved.TreatmentId, moved.EmployeeId));
        Assert.StartsWith("Eva Muster", moved.CustomerName, StringComparison.Ordinal);
        Assert.Equal((spa.MassageTreatment.Name, spa.Anna.DisplayName, (DateTimeOffset?)TestSpa.At(15, 30)), (moved.TreatmentName, moved.EmployeeName, moved.AppointmentStart));
        var booked = page.Items.Single(i => i.Kind == ActivityKind.Booked);
        Assert.Equal((spa.MassageTreatment.Name, spa.Anna.DisplayName, (DateTimeOffset?)TestSpa.At(14)), (booked.TreatmentName, booked.EmployeeName, booked.AppointmentStart));
        Assert.All(page.Items, i => Assert.Null(i.Amount));
        Assert.Equal(new ActivityValue("Beginn", "01.03.2027 14:00", "01.03.2027 15:30"), Assert.Single(moved.Values));
        var cancelled = page.Items.Single(i => i.Kind == ActivityKind.Cancelled);
        Assert.Contains(new ActivityValue("Grund", null, "Gast krank"), cancelled.Values);
        Assert.Null(page.NextBefore);
        Assert.True(page.Items.Zip(page.Items.Skip(1)).All(p => p.First.At >= p.Second.At));
    }

    [Fact]
    public async Task Kassieren_bar_und_Karte_und_Beleg_Storno_stehen_als_Zahlungen_im_Verlauf_und_im_Termin()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await CreateRegisterAsync(spa);
        var cash = await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id);
        await spa.SetStatusAsync(cash.Id, AppointmentStatus.CheckedIn, Ct);
        var cashBill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, [cash.Id]), Ct);
        var cashReceipt = await CheckoutAsync(spa, cashBill.Id, new PaymentInput(PaymentMethod.Cash, 100m, null, null));
        var card = await spa.BookOkAsync(TestSpa.At(12), Ct, spa.Ben.Id);
        await spa.SetStatusAsync(card.Id, AppointmentStatus.CheckedIn, Ct);
        var cardBill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, [card.Id]), Ct);
        var cardReceipt = await CheckoutAsync(spa, cardBill.Id, new PaymentInput(PaymentMethod.Card, 79m, null, "Terminal 4711"));
        var voided = await spa.PostAsync<ReceiptDto>($"/api/pos/receipts/{cardReceipt.Id}/void", new VoidRequest("Falscher Gast"), Ct);

        var page = await spa.GetAsync<ActivityPage>(Path(spa, "?kinds=Paid&kinds=ReceiptVoided"), Ct);

        Assert.Equal(
        [
            (ActivityKind.ReceiptVoided, $"Beleg {register.Code} Nr. {cardReceipt.Number} storniert von Test Person: Falscher Gast"),
            (ActivityKind.Paid, $"Bezahlt Karte: 79,00 € kassiert von Test Person (Beleg {register.Code} Nr. {cardReceipt.Number})"),
            (ActivityKind.Paid, $"Bezahlt bar: 79,00 € kassiert von Test Person (Beleg {register.Code} Nr. {cashReceipt.Number})"),
        ], page.Items.Select(i => (i.Kind, i.Text)));
        var paid = page.Items.Single(i => i.Text.Contains("bar", StringComparison.Ordinal));
        Assert.Equal((cash.Id, spa.Customer.Id, "Test Person", ActivityChannel.Reception), (paid.AppointmentId, paid.CustomerId, paid.Actor, paid.Channel));
        Assert.Equal(card.Id, page.Items[0].AppointmentId);
        Assert.Equal((voided.Id, cardReceipt.Id), (page.Items[0].ReceiptId, page.Items[1].ReceiptId));
        Assert.All(page.Items, i => Assert.True(i.Seq < 0));
        Assert.Equal((-79m, "Karte", $"{register.Code} Nr. {voided.Number}"), (page.Items[0].Amount, page.Items[0].PaymentMethod, page.Items[0].ReceiptNumber));
        Assert.Equal((79m, "bar", $"{register.Code} Nr. {cashReceipt.Number}"), (paid.Amount, paid.PaymentMethod, paid.ReceiptNumber));
        Assert.Equal(voided.Id, (await spa.GetAsync<ReceiptDto>($"/api/pos/receipts/{cardReceipt.Id}", Ct)).VoidedByReceiptId);

        // Dieselben Sätze im Verlauf des Termins, zeitlich einsortiert (neueste oben).
        var history = await spa.GetAsync<List<HistoryEntry>>($"/api/appointments/{card.Id}/history", Ct);
        Assert.Equal(
        [
            $"Beleg {register.Code} Nr. {cardReceipt.Number} storniert von Test Person: Falscher Gast",
            $"Bezahlt Karte: 79,00 € kassiert von Test Person (Beleg {register.Code} Nr. {cardReceipt.Number})",
            "Eingecheckt automatisch",
            "Angelegt von Test Person",
        ], history.Select(e => e.Text));
        Assert.True(history.Zip(history.Skip(1)).All(p => p.First.At >= p.Second.At));
    }

    [Fact]
    public async Task Verkauf_ohne_Termin_steht_mit_der_Ware_im_Verlauf_und_die_Suche_findet_ihn()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await CreateRegisterAsync(spa);
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, []), Ct);
        await spa.PostAsync<BillDto>($"/api/pos/bills/{bill.Id}/lines",
            new BillLineInput(BillLineKind.Custom, null, null, 1, 24m, 0, "Tee", TaxCategory.Normal, null, null, null), Ct);
        var receipt = await CheckoutAsync(spa, bill.Id, new PaymentInput(PaymentMethod.Cash, 24m, null, null));
        var voided = await spa.PostAsync<ReceiptDto>($"/api/pos/receipts/{receipt.Id}/void", new VoidRequest("Doppelt gebucht"), Ct);

        var page = await spa.GetAsync<ActivityPage>(Path(spa, "?kinds=Paid&kinds=ReceiptVoided"), Ct);

        Assert.Equal(
        [
            (ActivityKind.ReceiptVoided, $"Beleg {register.Code} Nr. {receipt.Number} storniert von Test Person: Doppelt gebucht"),
            (ActivityKind.Paid, $"Bezahlt bar: 24,00 € kassiert von Test Person für Tee (Beleg {register.Code} Nr. {receipt.Number})"),
        ], page.Items.Select(i => (i.Kind, i.Text)));
        Assert.All(page.Items, i => Assert.Null(i.AppointmentId));
        Assert.Equal((voided.Id, receipt.Id), (page.Items[0].ReceiptId, page.Items[1].ReceiptId));

        // Die Suche kennt auch die Ware auf dem Beleg.
        var found = await spa.GetAsync<ActivityPage>(Path(spa, "?search=tee"), Ct);
        Assert.Equal([voided.Id, receipt.Id], found.Items.Select(i => i.ReceiptId));
    }

    [Fact]
    public async Task Online_bezahlte_Anzahlung_steht_als_Anzahlung_ohne_Person_mit_Kanal_Online()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await CreateRegisterAsync(spa);
        _ = await spa.PutAsync<LocationOnlineRules>($"/api/locations/{spa.Location.Id}/online-rules",
            new LocationOnlineRules(true, 60, 365, 24, 15, null, false, 0, 0, false, 30), Ct);
        using var online = spa.OnlineClient();
        var booked = await TestSpa.ReadAsync<OnlineBookingConfirmation>(await online.PostAsJsonAsync("/api/online/bookings",
            new OnlineBookingRequest(spa.Location.Id, spa.MassageTreatment.Id, TestSpa.At(10), new OnlineContact("Ida", "Anzahl", $"ida-{Guid.NewGuid():N}@example.at", null),
                null, true, "de", true), TestSpa.Json, Ct), Ct);
        var paid = await online.PostAsJsonAsync($"/api/online/bookings/{booked.ManageToken}/deposit/test", new TestPaymentResult(true), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.OK, paid.StatusCode);
        var deposit = await spa.GetAsync<DepositStaffDto>($"/api/appointments/{booked.Appointment.Id}/deposit", Ct);
        for (var attempt = 0; attempt < 50 && deposit.Status != OnlineDepositStatus.Receipted; attempt++)
        {
            await Task.Delay(200, Ct);
            deposit = await spa.GetAsync<DepositStaffDto>($"/api/appointments/{booked.Appointment.Id}/deposit", Ct);
        }

        var page = await spa.GetAsync<ActivityPage>(Path(spa, "?kinds=Deposit"), Ct);

        var entry = Assert.Single(page.Items);
        var receipt = await spa.GetAsync<ReceiptDto>($"/api/pos/receipts/{deposit.ReceiptId}", Ct);
        Assert.Equal($"Anzahlung 23,70 € Karte (Beleg {register.Code} Nr. {receipt.Number})", entry.Text);
        Assert.Equal((23.70m, "Karte", $"{register.Code} Nr. {receipt.Number}"), (entry.Amount, entry.PaymentMethod, entry.ReceiptNumber));
        Assert.Equal((booked.Appointment.Id, (string?)null, ActivityChannel.Online), (entry.AppointmentId, entry.Actor, entry.Channel));
        var history = await spa.GetAsync<List<HistoryEntry>>($"/api/appointments/{booked.Appointment.Id}/history", Ct);
        Assert.Contains(history.Select(e => e.Text), t => t.StartsWith("Anzahlung 23,70 € Karte", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Kundin_anlegen_und_aendern_Preis_Dienst_und_Rolle_stehen_mit_ihrer_Art_und_den_Werten_im_Verlauf()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (lena, lenaId) = await StaffAsync(spa, "Lena", StaffRole.Reception);
        using var client = lena;
        var guest = await spa.PostAsync<CustomerDto>("/api/customers", new CustomerInput("Lea", $"Neu{Guid.NewGuid():N}", null, "0664 111", null, null), Ct);
        _ = await spa.PutAsync<CustomerDto>($"/api/customers/{guest.Id}", new CustomerInput(guest.FirstName, guest.LastName, null, "0664 222", null, null), Ct);
        _ = await spa.PutAsync<TreatmentDto>($"/api/treatments/{spa.MassageTreatment.Id}",
            new TreatmentInput("Massage", 50, 5, 10, 89m, [spa.Massage.Id], [spa.RoomA.Id, spa.RoomB.Id], []), Ct);
        _ = await spa.PutAsync<RosterDayResult>($"/api/locations/{spa.Location.Id}/roster/{spa.Ben.Id}/{TestSpa.Monday:yyyy-MM-dd}",
            new RosterDayInput([new RosterEntry(RosterKind.Vacation, null, null, null)], null), Ct);
        var role = await spa.Client.PutAsJsonAsync($"/api/staff/{lenaId}", new StaffAccessInput(StaffRole.Manager, false, [spa.Location.Id], null, true), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.OK, role.StatusCode);

        var page = await spa.GetAsync<ActivityPage>(Path(spa), Ct);

        var byKind = page.Items.ToLookup(i => i.Kind);
        Assert.Equal("Geändert von Test Person: Rolle Rezeption → Standortleitung", byKind[ActivityKind.AccessChanged].First().Text);
        Assert.Equal(new ActivityValue("Rolle", "Rezeption", "Standortleitung"), Assert.Single(byKind[ActivityKind.AccessChanged].First().Values));
        Assert.Equal($"Urlaub am {TestSpa.Monday:dd.MM.yyyy} eingetragen von Test Person", byKind[ActivityKind.RosterChanged].First().Text);
        Assert.Equal(spa.Ben.Id, byKind[ActivityKind.RosterChanged].First().EmployeeId);
        Assert.Equal((spa.Ben.DisplayName, "Lena"), (byKind[ActivityKind.RosterChanged].First().EmployeeName, byKind[ActivityKind.AccessChanged].First().EmployeeName));
        var price = byKind[ActivityKind.TreatmentChanged].First();
        Assert.Equal(("Geändert von Test Person: Preis 79,00 € → 89,00 €", spa.MassageTreatment.Id, "Massage"), (price.Text, price.TreatmentId, price.TreatmentName));
        Assert.Equal(new ActivityValue("Preis", "79,00 €", "89,00 €"), Assert.Single(price.Values));
        var csv = await spa.Client.GetStringAsync($"/api/locations/{spa.Location.Id}/history/export?format=csv&from={ViennaToday:yyyy-MM-dd}&until={ViennaToday:yyyy-MM-dd}", Ct);
        Assert.Contains(";Massage · Geändert von Test Person: Preis 79,00 € → 89,00 €;", csv, StringComparison.Ordinal);
        Assert.DoesNotContain($"{spa.Ben.DisplayName} · Urlaub am ", csv, StringComparison.Ordinal);
        Assert.Contains((await spa.GetAsync<ActivityPage>(Path(spa, "?search=Lena"), Ct)).Items, i => i.Kind == ActivityKind.AccessChanged);
        Assert.Contains(";Lena · Geändert von Test Person: Rolle Rezeption", csv, StringComparison.Ordinal);
        var changed = byKind[ActivityKind.CustomerChanged].Single(i => i.CustomerId == guest.Id);
        Assert.Equal(("Geändert von Test Person: Telefon +43 664 111 → +43 664 222", $"Lea {guest.LastName}"), (changed.Text, changed.CustomerName));
        Assert.Equal("Angelegt von Test Person", byKind[ActivityKind.CustomerCreated].Single(i => i.CustomerId == guest.Id).Text);
    }

    [Fact]
    public async Task Filter_nach_Zeitraum_Art_Person_Kanal_und_Gast_schraenken_die_Antwort_ein()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (lena, lenaId) = await StaffAsync(spa, "Lena", StaffRole.Reception);
        using var client = lena;
        var other = await spa.PostAsync<CustomerDto>("/api/customers", new CustomerInput("Max", $"Filter{Guid.NewGuid():N}", null, null, null, null), Ct);
        var byOwner = await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id);
        var byLena = await TestSpa.ReadAsync<AppointmentDto>(await lena.PostAsJsonAsync("/api/appointments",
            new AppointmentRequest(spa.Location.Id, spa.MassageTreatment.Id, other.Id, TestSpa.At(12), spa.Ben.Id, null, null, null), TestSpa.Json, Ct), Ct);
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        using (ChangeActor.Use(ChangeChannel.Online))
        {
            scope.ServiceProvider.GetRequiredService<Tenancy.TenantContext>().Use(spa.TenantId);
            var db = scope.ServiceProvider.GetRequiredService<Data.AispaDbContext>();
            (await db.Appointments.FindAsync([byOwner.Id], Ct))!.ConfirmedAt = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync(Ct);
        }

        var today = ViennaToday;
        Assert.NotEmpty((await spa.GetAsync<ActivityPage>(Path(spa, $"?from={today:yyyy-MM-dd}&until={today:yyyy-MM-dd}"), Ct)).Items);
        Assert.Empty((await spa.GetAsync<ActivityPage>(Path(spa, $"?from={today.AddDays(1):yyyy-MM-dd}"), Ct)).Items);
        Assert.Empty((await spa.GetAsync<ActivityPage>(Path(spa, $"?until={today.AddDays(-1):yyyy-MM-dd}"), Ct)).Items);

        var booked = await spa.GetAsync<ActivityPage>(Path(spa, "?kinds=Booked"), Ct);
        Assert.Equal([byLena.Id, byOwner.Id], booked.Items.Select(i => i.AppointmentId));

        var lenas = await spa.GetAsync<ActivityPage>(Path(spa, $"?actor={lenaId}"), Ct);
        Assert.Equal([ActivityKind.Booked], lenas.Items.Select(i => i.Kind));
        Assert.All(lenas.Items, i => Assert.Equal("Lena", i.Actor));
        // Die Personen für den Filter kommen mit, unabhängig vom gewählten Filter „Person“; auch die Rezeption bekommt sie.
        Assert.Equal(["Lena", "Test Person"], lenas.Actors!.Select(a => a.Name));
        Assert.Equal(lenaId, lenas.Actors![0].Id);
        var asReception = (await lena.GetFromJsonAsync<ActivityPage>(Path(spa), TestSpa.Json, Ct))!;
        Assert.Equal(["Lena", "Test Person"], asReception.Actors!.Select(a => a.Name));

        var online = await spa.GetAsync<ActivityPage>(Path(spa, "?channel=Online"), Ct);
        Assert.Equal(["Vom Gast bestätigt (online)"], online.Items.Select(i => i.Text));
        Assert.Null(online.Items[0].Actor);

        var guest = await spa.GetAsync<ActivityPage>(Path(spa, $"?customerId={other.Id}"), Ct);
        Assert.Equal([ActivityKind.Booked, ActivityKind.CustomerCreated], guest.Items.Select(i => i.Kind));
    }

    [Fact]
    public async Task Suche_trifft_Gast_Behandlung_Person_Storno_Grund_und_Belegnummer_ohne_Gross_und_Kleinschreibung()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await CreateRegisterAsync(spa);
        var guest = await spa.PostAsync<CustomerDto>("/api/customers", new CustomerInput("Zita", "Suchwort", null, null, null, null), Ct);
        var appointment = await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id, customer: guest.Id);
        await spa.SetStatusAsync(appointment.Id, AppointmentStatus.CheckedIn, Ct);
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, [appointment.Id]), Ct);
        var receipt = await CheckoutAsync(spa, bill.Id, new PaymentInput(PaymentMethod.Cash, 79m, null, null));
        var cancelled = await spa.BookOkAsync(TestSpa.At(14), Ct, spa.Ben.Id);
        _ = await spa.PostAsync<AppointmentDto>($"/api/appointments/{cancelled.Id}/cancel", new CancelAppointmentRequest("Schneechaos"), Ct);

        var byGuest = await spa.GetAsync<ActivityPage>(Path(spa, "?search=suchWORT"), Ct);
        Assert.NotEmpty(byGuest.Items);
        Assert.All(byGuest.Items, i => Assert.Equal(guest.Id, i.CustomerId));
        Assert.Contains(byGuest.Items, i => i.Kind == ActivityKind.Paid);

        var byTreatment = await spa.GetAsync<ActivityPage>(Path(spa, "?search=massage&kinds=Booked"), Ct);
        Assert.Equal(2, byTreatment.Items.Count);

        var byReason = await spa.GetAsync<ActivityPage>(Path(spa, "?search=schnee"), Ct);
        Assert.Equal([cancelled.Id], byReason.Items.Select(i => i.AppointmentId));

        var byPerson = await spa.GetAsync<ActivityPage>(Path(spa, "?search=test%20person&kinds=Cancelled"), Ct);
        Assert.Equal([ActivityKind.Cancelled], byPerson.Items.Select(i => i.Kind));

        var byNumber = await spa.GetAsync<ActivityPage>(Path(spa, $"?search=Nr.%20{receipt.Number}"), Ct);
        Assert.Equal([ActivityKind.Paid], byNumber.Items.Select(i => i.Kind));
        Assert.Empty((await spa.GetAsync<ActivityPage>(Path(spa, "?search=gibtesnicht"), Ct)).Items);
    }

    [Fact]
    public async Task Seiten_mit_take_2_ueber_drei_Seiten_haben_weder_Luecke_noch_Doppelte()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await CreateRegisterAsync(spa);
        foreach (var hour in new[] { 10, 12, 14 })
        {
            var appointment = await spa.BookOkAsync(TestSpa.At(hour), Ct, spa.Anna.Id);
            await spa.SetStatusAsync(appointment.Id, AppointmentStatus.CheckedIn, Ct);
            var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, [appointment.Id]), Ct);
            _ = await CheckoutAsync(spa, bill.Id, new PaymentInput(PaymentMethod.Cash, 79m, null, null));
        }

        var all = (await spa.GetAsync<ActivityPage>(Path(spa), Ct)).Items;
        Assert.True(all.Count >= 6, $"{all.Count} Einträge");
        var paged = new List<ActivityEntry>();
        long? before = null;
        var pages = 0;
        do
        {
            var page = await spa.GetAsync<ActivityPage>(Path(spa, $"?take=2{(before is { } b ? $"&before={b}" : "")}"), Ct);
            Assert.True(page.Items.Count <= 2);
            paged.AddRange(page.Items);
            before = page.NextBefore;
            pages++;
        }
        while (before is not null && pages < 20);

        Assert.Equal(all.Select(i => i.Seq), paged.Select(i => i.Seq));
        Assert.Equal(paged.Count, paged.Select(i => i.Seq).Distinct().Count());
        Assert.True(pages >= 3);
    }

    [Fact]
    public async Task Rezeption_sieht_keinen_Dienstplan_bekommt_bei_gemischter_Anfrage_200_und_bei_nur_verbotenen_Arten_403()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        _ = await spa.PutAsync<RosterDayResult>($"/api/locations/{spa.Location.Id}/roster/{spa.Ben.Id}/{TestSpa.Monday:yyyy-MM-dd}",
            new RosterDayInput([new RosterEntry(RosterKind.Vacation, null, null, null)], null), Ct);
        _ = await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id);
        var (lena, _) = await StaffAsync(spa, "Lena", StaffRole.Reception);
        using var client = lena;

        Assert.Contains((await spa.GetAsync<ActivityPage>(Path(spa), Ct)).Items, i => i.Kind == ActivityKind.RosterChanged);
        var asReception = (await lena.GetFromJsonAsync<ActivityPage>(Path(spa), TestSpa.Json, Ct))!;
        Assert.DoesNotContain(asReception.Items, i => i.Kind is ActivityKind.RosterChanged or ActivityKind.AccessChanged or ActivityKind.CompanyChanged);
        Assert.Contains(asReception.Items, i => i.Kind == ActivityKind.Booked);

        var mixed = (await lena.GetFromJsonAsync<ActivityPage>(Path(spa, "?kinds=Booked&kinds=RosterChanged"), TestSpa.Json, Ct))!;
        Assert.Equal([ActivityKind.Booked], mixed.Items.Select(i => i.Kind).Distinct());

        var forbidden = await lena.GetAsync(Path(spa, "?kinds=RosterChanged&kinds=AccessChanged"), Ct);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.Contains("nur Inhaber und Manager", await forbidden.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);

        var (tom, _) = await StaffAsync(spa, "Tom", StaffRole.Therapist);
        using var therapist = tom;
        Assert.Equal(HttpStatusCode.Forbidden, (await tom.GetAsync(Path(spa, "?kinds=Paid"), Ct)).StatusCode);
    }

    [Fact]
    public async Task Fremder_Standort_zeigt_keine_Termine_und_ein_fremder_Mandant_findet_den_Standort_nicht()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        _ = await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id);
        var graz = await spa.CreateLocationAsync("Graz", [DayOfWeek.Monday], Ct);

        var there = await spa.GetAsync<ActivityPage>($"/api/locations/{graz.Id}/history", Ct);
        Assert.DoesNotContain(there.Items, i => i.Kind is ActivityKind.Booked or ActivityKind.RosterChanged);
        // Kunden sind mandantenweit und erscheinen an jedem Standort.
        Assert.Contains(there.Items, i => i.Kind == ActivityKind.CustomerCreated && i.CustomerId == spa.Customer.Id);

        var other = await TestSpa.CreateAsync(fixture, Ct);
        Assert.Equal(HttpStatusCode.NotFound, (await other.Client.GetAsync(Path(spa), Ct)).StatusCode);
    }

    [Fact]
    public async Task Gesundheitsdaten_stehen_nur_als_geaendert_von_ohne_Werte()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (lena, lenaId) = await StaffAsync(spa, "Lena", StaffRole.Reception);
        using var client = lena;
        await using (var db = await OpenAsync())
        {
            await ExecuteAsync(db, $"SELECT set_config('{ChangeHistory.UserSetting}', '{lenaId}', false), set_config('{ChangeHistory.ChannelSetting}', 'Team', false)");
            await ExecuteAsync(db, $"""
                INSERT INTO health."AnamnesisRecords" ("Id", "CustomerId", "FormVersion", "Channel", "SubmittedAt", "ConsentGivenAt", "Payload")
                VALUES ('{Guid.NewGuid()}', '{spa.Customer.Id}', 'v1', 'Tablet', now(), now(), '\x01'::bytea)
                """);
        }

        var page = await spa.GetAsync<ActivityPage>(Path(spa, "?kinds=CustomerChanged"), Ct);

        var entry = Assert.Single(page.Items, i => i.Text.StartsWith("Anamnese", StringComparison.Ordinal));
        Assert.Equal(("Anamnese angelegt von Lena", spa.Customer.Id), (entry.Text, entry.CustomerId));
        Assert.Empty(entry.Values);
    }

    [Fact]
    public async Task Termintag_zeigt_die_Stornos_der_Termine_dieses_Tages_egal_wann_storniert_wurde()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var nextWeek = TestSpa.Monday.AddDays(7);
        var onDay = await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id);
        var otherDay = await spa.BookOkAsync(TestSpa.At(10, 0, nextWeek), Ct, spa.Anna.Id);
        _ = await spa.PostAsync<AppointmentDto>($"/api/appointments/{onDay.Id}/cancel", new CancelAppointmentRequest("Krank"), Ct);
        _ = await spa.PostAsync<AppointmentDto>($"/api/appointments/{otherDay.Id}/cancel", new CancelAppointmentRequest("Verhindert"), Ct);

        var byDay = await spa.GetAsync<ActivityPage>(Path(spa, $"?kinds=Cancelled&appointmentDay={TestSpa.Monday:yyyy-MM-dd}"), Ct);
        var byChangeTime = await spa.GetAsync<ActivityPage>(Path(spa, $"?kinds=Cancelled&from={TestSpa.Monday:yyyy-MM-dd}&until={TestSpa.Monday:yyyy-MM-dd}"), Ct);
        var emptyDay = await spa.GetAsync<ActivityPage>(Path(spa, $"?kinds=Cancelled&appointmentDay={TestSpa.Monday.AddDays(1):yyyy-MM-dd}"), Ct);

        Assert.Equal([onDay.Id], byDay.Items.Select(i => i.AppointmentId));
        Assert.Empty(byChangeTime.Items);
        Assert.Empty(emptyDay.Items);
    }

    [Fact]
    public async Task Der_Export_mit_Termintag_braucht_keinen_Zeitraum_und_liefert_die_Zeilen_der_Liste()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var onDay = await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id);
        var otherDay = await spa.BookOkAsync(TestSpa.At(10, 0, TestSpa.Monday.AddDays(7)), Ct, spa.Anna.Id);
        _ = await spa.PostAsync<AppointmentDto>($"/api/appointments/{onDay.Id}/cancel", new CancelAppointmentRequest("Krank"), Ct);
        _ = await spa.PostAsync<AppointmentDto>($"/api/appointments/{otherDay.Id}/cancel", new CancelAppointmentRequest("Verhindert"), Ct);

        var response = await spa.Client.GetAsync($"/api/locations/{spa.Location.Id}/history/export?format=csv&kinds=Cancelled&appointmentDay={TestSpa.Monday:yyyy-MM-dd}", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var csv = await response.Content.ReadAsStringAsync(Ct);
        Assert.Contains("Krank", csv, StringComparison.Ordinal);
        Assert.DoesNotContain("Verhindert", csv, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Kurzfristig_ist_eine_Minute_vor_der_Frist_wahr_und_eine_Minute_danach_falsch()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var late = await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id);
        var early = await spa.BookOkAsync(TestSpa.At(14), Ct, spa.Ben.Id);
        _ = await spa.PostAsync<AppointmentDto>($"/api/appointments/{late.Id}/cancel", new CancelAppointmentRequest("Krank"), Ct);
        _ = await spa.PostAsync<AppointmentDto>($"/api/appointments/{early.Id}/cancel", new CancelAppointmentRequest("Verhindert"), Ct);
        await using (var db = await OpenAsync())
        {
            // Die Stornofrist des Standorts ist die Vorgabe (24 Stunden); die Absage wird auf den Zeitpunkt knapp davor bzw. danach gesetzt.
            await ExecuteAsync(db, CancelledAt(late.Id, TestSpa.At(10).AddHours(-24).AddMinutes(1)));
            await ExecuteAsync(db, CancelledAt(early.Id, TestSpa.At(14).AddHours(-24).AddMinutes(-1)));
        }

        var page = await spa.GetAsync<ActivityPage>(Path(spa, "?kinds=Cancelled"), Ct);

        Assert.Equal(true, page.Items.Single(i => i.AppointmentId == late.Id).LateCancellation);
        Assert.Equal(false, page.Items.Single(i => i.AppointmentId == early.Id).LateCancellation);
        Assert.Null((await spa.GetAsync<ActivityPage>(Path(spa, "?kinds=Booked"), Ct)).Items[0].LateCancellation);
    }

    [Fact]
    public async Task Anfragen_stehen_mit_Eingang_und_Entscheidung_im_Verlauf_ohne_Inhalte_der_Mail()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var graz = await spa.CreateLocationAsync("Graz", [DayOfWeek.Monday], Ct);
        var here = await AddMailAsync(spa, spa.Location.Id, BookingChannel.Email, InboundMailKind.BookingRequest, "Massage am Freitag", spa.Customer.Id);
        var open = await AddMailAsync(spa, null, BookingChannel.Sms, InboundMailKind.Question, "Parkplatz?", null);
        _ = await AddMailAsync(spa, graz.Id, BookingChannel.Email, InboundMailKind.BookingRequest, "Graz bitte", null);
        _ = await spa.PostAsync<InboundMailDto>($"/api/inbox/{here}/dismiss", new { }, Ct);

        var page = await spa.GetAsync<ActivityPage>(Path(spa, "?kinds=Request"), Ct);

        Assert.Equal([
            (ActivityKind.Request, "Anfrage als erledigt markiert von Test Person", here),
            (ActivityKind.Request, "Frage eingegangen (SMS)", open),
            (ActivityKind.Request, "Buchungsanfrage eingegangen (Mail)", here),
        ], page.Items.Select(i => (i.Kind, i.Text, i.RequestId!.Value)));
        Assert.Equal(spa.Customer.Id, page.Items[0].CustomerId);
        Assert.All(page.Items, i => Assert.Empty(i.Values));
        Assert.Equal([here, here], (await spa.GetAsync<ActivityPage>(Path(spa, "?kinds=Request&search=freitag"), Ct)).Items.Select(i => i.RequestId!.Value));

        await using (var db = await OpenAsync())
        await using (var command = new NpgsqlCommand("""
            SELECT count(*) FROM sync.history WHERE table_name = 'InboundMails' AND changes IS NOT NULL AND changes - 'Status' - 'ReplyStatus' - 'AppointmentId' - 'CustomerId' <> '{}'::jsonb
            """, db))
        {
            // Notiz, Antworttext und Gastdaten der Mail stehen nie als Vorher/Nachher im Verlauf.
            Assert.Equal(0L, (long)(await command.ExecuteScalarAsync(Ct))!);
        }

        var (tom, _) = await StaffAsync(spa, "Tom", StaffRole.Therapist);
        using var therapist = tom;
        var forbidden = await tom.GetAsync(Path(spa, "?kinds=Request"), Ct);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.Contains("Anfragen im Verlauf", await forbidden.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
    }

    private static async Task<Guid> AddMailAsync(TestSpa spa, Guid? locationId, BookingChannel channel, InboundMailKind kind, string subject, Guid? customerId)
    {
        await using var scope = spa.Fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
        var mail = new InboundMail
        {
            MessageId = $"m-{Guid.NewGuid():N}",
            Channel = channel,
            From = "gast@example.at",
            To = "spa@example.at",
            Subject = subject,
            Body = "Bitte melden",
            ReceivedAt = DateTimeOffset.UtcNow,
            Kind = kind,
            LocationId = locationId,
            CustomerId = customerId,
        };
        db.InboundMails.Add(mail);
        await db.SaveChangesAsync(Ct);
        mail.Status = InboundMailStatus.NeedsReview;
        mail.Note = "Bitte prüfen";
        mail.ReplyStatus = ReplyStatus.Draft;
        mail.ReplyBody = "Gerne!";
        await db.SaveChangesAsync(Ct);
        return mail.Id;
    }

    private static string CancelledAt(Guid appointmentId, DateTimeOffset at) =>
        $$"""UPDATE sync.history SET changed_at = '{{at:O}}' WHERE table_name = 'Appointments' AND row_key = '{"Id": "{{appointmentId}}"}'::jsonb AND changes ? 'Status'""";

    [Fact]
    public async Task Alle_Standorte_zeigt_nur_Standorte_mit_Zugriff_mit_Standortnamen_und_mandantenweites_einmal()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var graz = await spa.CreateLocationAsync("Graz", [DayOfWeek.Monday], Ct);
        _ = await SellTeaAsync(spa, await CreateRegisterAsync(spa), PaymentMethod.Cash);
        _ = await SellTeaAsync(spa, await CreateRegisterAsync(spa, graz.Id), PaymentMethod.Card);
        var (lena, _) = await StaffAsync(spa, "Lena", StaffRole.Reception);
        using var client = lena;

        var all = await spa.GetAsync<ActivityPage>("/api/history", Ct);
        var paid = all.Items.Where(i => i.Kind == ActivityKind.Paid).Select(i => (i.LocationName, i.PaymentMethod)).ToList();
        Assert.Equal(2, paid.Count);
        Assert.Contains((spa.Location.Name, "bar"), paid);
        Assert.Contains(("Graz", "Karte"), paid);
        var created = Assert.Single(all.Items, i => i.Kind == ActivityKind.CustomerCreated && i.CustomerId == spa.Customer.Id);
        Assert.Null(created.LocationName);

        var inGraz = await spa.GetAsync<ActivityPage>($"/api/locations/{graz.Id}/history?kinds=Paid", Ct);
        Assert.Equal(["Graz"], inGraz.Items.Select(i => i.LocationName));

        var receptionOnly = (await lena.GetFromJsonAsync<ActivityPage>("/api/history?kinds=Paid", TestSpa.Json, Ct))!;
        Assert.Equal([spa.Location.Name], receptionOnly.Items.Select(i => i.LocationName));
    }

    [Fact]
    public async Task Export_gibt_nur_die_Leitung_mit_Spalten_Standort_Zahlart_und_Beleg_und_steht_im_Protokoll()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await CreateRegisterAsync(spa);
        var receipt = await SellTeaAsync(spa, register, PaymentMethod.Cash);
        var (lena, _) = await StaffAsync(spa, "Lena", StaffRole.Reception);
        using var client = lena;
        var range = $"format=csv&from={ViennaToday:yyyy-MM-dd}&until={ViennaToday:yyyy-MM-dd}";

        Assert.Equal(HttpStatusCode.Forbidden, (await lena.GetAsync($"/api/history/export?{range}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await lena.GetAsync($"/api/locations/{spa.Location.Id}/history/export?{range}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await spa.Client.GetAsync("/api/history/export?format=csv", Ct)).StatusCode);

        foreach (var url in new[] { $"/api/history/export?{range}", $"/api/locations/{spa.Location.Id}/history/export?{range}" })
        {
            var lines = (await spa.Client.GetStringAsync(url, Ct)).TrimStart('﻿').Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
            Assert.Equal("Datum;Uhrzeit;Standort;Art;Text;Gast;Person;Kanal;Feld;Alt;Neu;Betrag;Zahlart;Beleg;Originalbeleg", lines[0]);
            var cells = lines.Skip(1).Select(l => l.Split(';')).Single(c => c[3] == "Zahlung");
            Assert.Equal((spa.Location.Name, "Rezeption", "Bar", $"{register.Code} Nr. {receipt.Number}"), (cells[2], cells[7], cells[12], cells[13]));
        }
    }

    [Fact]
    public async Task Export_laesst_Zeilen_zu_Gesundheitsdaten_weg_die_Liste_zeigt_sie()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (lena, lenaId) = await StaffAsync(spa, "Lena", StaffRole.Reception);
        using var client = lena;
        await using (var db = await OpenAsync())
        {
            await ExecuteAsync(db, $"SELECT set_config('{ChangeHistory.UserSetting}', '{lenaId}', false), set_config('{ChangeHistory.ChannelSetting}', 'Team', false)");
            await ExecuteAsync(db, $"""
                INSERT INTO health."AnamnesisRecords" ("Id", "CustomerId", "FormVersion", "Channel", "SubmittedAt", "ConsentGivenAt", "Payload")
                VALUES ('{Guid.NewGuid()}', '{spa.Customer.Id}', 'v1', 'Tablet', now(), now(), '\x01'::bytea)
                """);
        }

        var page = await spa.GetAsync<ActivityPage>(Path(spa, "?kinds=CustomerChanged"), Ct);
        Assert.Contains(page.Items, i => i.Text.StartsWith("Anamnese", StringComparison.Ordinal));

        var csv = await spa.Client.GetStringAsync($"/api/history/export?format=csv&from={ViennaToday:yyyy-MM-dd}&until={ViennaToday:yyyy-MM-dd}", Ct);
        Assert.Contains("Neuer Kunde", csv, StringComparison.Ordinal);
        Assert.DoesNotContain("Anamnese", csv, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Suche_findet_die_Zahlart_wie_der_Nutzer_sie_liest()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await CreateRegisterAsync(spa);
        var cash = await SellTeaAsync(spa, register, PaymentMethod.Cash);
        var card = await SellTeaAsync(spa, register, PaymentMethod.Card);

        var byCash = await spa.GetAsync<ActivityPage>(Path(spa, "?kinds=Paid&search=bar"), Ct);
        Assert.Equal([cash.Id], byCash.Items.Select(i => i.ReceiptId));
        var byCard = await spa.GetAsync<ActivityPage>(Path(spa, "?kinds=Paid&search=KARTE"), Ct);
        Assert.Equal([card.Id], byCard.Items.Select(i => i.ReceiptId));
    }

    [Fact]
    public async Task Zahlung_mit_zwei_Terminen_nennt_den_fruehesten_und_zaehlt_die_weiteren_Warenverkauf_bleibt_leer()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await CreateRegisterAsync(spa);
        var later = await spa.BookOkAsync(TestSpa.At(12), Ct, spa.Ben.Id);
        var earlier = await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id);
        foreach (var id in new[] { later.Id, earlier.Id })
        {
            await spa.SetStatusAsync(id, AppointmentStatus.CheckedIn, Ct);
        }

        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, [later.Id, earlier.Id]), Ct);
        var receipt = await CheckoutAsync(spa, bill.Id, new PaymentInput(PaymentMethod.Cash, 158m, null, null));
        var tea = await SellTeaAsync(spa, register, PaymentMethod.Cash);

        var page = await spa.GetAsync<ActivityPage>(Path(spa, "?kinds=Paid"), Ct);

        var treatments = page.Items.Single(i => i.ReceiptId == receipt.Id);
        Assert.Equal((spa.MassageTreatment.Name, spa.Anna.DisplayName, (DateTimeOffset?)TestSpa.At(10), (int?)1),
            (treatments.TreatmentName, treatments.EmployeeName, treatments.AppointmentStart, treatments.MoreTreatments));
        // Alle Behandlungen des Belegs für das Panel, die früheste zuerst (T-410).
        Assert.Equal([new ActivityTreatment(spa.MassageTreatment.Name, spa.Anna.DisplayName, TestSpa.At(10)), new ActivityTreatment(spa.MassageTreatment.Name, spa.Ben.DisplayName, TestSpa.At(12))],
            treatments.Treatments);
        var goods = page.Items.Single(i => i.ReceiptId == tea.Id);
        Assert.Equal((null, null, null, null), (goods.TreatmentName, goods.EmployeeName, goods.AppointmentStart, goods.MoreTreatments));
        Assert.Null(goods.Treatments);
    }

    [Fact]
    public async Task Ein_geloeschter_Benutzer_steht_allein_als_Geloeschte_Person_und_im_Satz_gebeugt()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var appointment = await spa.BookOkAsync(TestSpa.At(14), Ct, spa.Anna.Id);
        await using (var scope = spa.Fixture.Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
            _ = await db.Database.ExecuteSqlAsync($"UPDATE sync.history SET user_id = 'weg' WHERE table_name = 'Appointments' AND row_key ->> 'Id' = {appointment.Id.ToString()}", Ct);
        }

        var booked = (await spa.GetAsync<ActivityPage>(Path(spa, "?kinds=Booked"), Ct)).Items.Single(i => i.AppointmentId == appointment.Id);

        Assert.Equal(("Gelöschte Person", "einer gelöschten Person", "Angelegt von einer gelöschten Person"), (booked.Actor, booked.ActorInText, booked.Text));
    }

    [Fact]
    public async Task Storno_Beleg_traegt_die_eigene_Nummer_und_nennt_den_Original_beleg_im_Eintrag_und_im_Export()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await CreateRegisterAsync(spa);
        var receipt = await SellTeaAsync(spa, register, PaymentMethod.Cash);
        var voided = await spa.PostAsync<ReceiptDto>($"/api/pos/receipts/{receipt.Id}/void", new VoidRequest("Doppelt gebucht"), Ct);

        var page = await spa.GetAsync<ActivityPage>(Path(spa, "?kinds=Paid&kinds=ReceiptVoided"), Ct);

        var entry = page.Items.Single(i => i.Kind == ActivityKind.ReceiptVoided);
        Assert.Equal($"Beleg {register.Code} Nr. {receipt.Number} storniert von Test Person: Doppelt gebucht", entry.Text);
        Assert.Equal(($"{register.Code} Nr. {voided.Number}", $"{register.Code} Nr. {receipt.Number}"), (entry.ReceiptNumber, entry.OriginalReceiptNumber));
        Assert.Equal((receipt.Id, receipt.IssuedAt), (entry.OriginalReceiptId, entry.OriginalReceiptIssuedAt));
        Assert.Equal((null, null), (page.Items.Single(i => i.Kind == ActivityKind.Paid).OriginalReceiptId, page.Items.Single(i => i.Kind == ActivityKind.Paid).OriginalReceiptIssuedAt));
        Assert.Null(page.Items.Single(i => i.Kind == ActivityKind.Paid).OriginalReceiptNumber);
        var csv = await spa.Client.GetStringAsync($"/api/history/export?format=csv&from={ViennaToday:yyyy-MM-dd}&until={ViennaToday:yyyy-MM-dd}", Ct);
        var cells = csv.TrimStart('﻿').Split("\r\n", StringSplitOptions.RemoveEmptyEntries).Skip(1).Select(l => l.Split(';')).Single(c => c[3] == "Beleg storniert");
        Assert.Equal(($"{register.Code} Nr. {voided.Number}", $"{register.Code} Nr. {receipt.Number}"), (cells[13], cells[14]));
    }

    [Fact]
    public async Task Belastete_Ausfallgebuehr_steht_an_Storno_und_nicht_erschienen_und_am_Gebuehrenbeleg_ohne_Garantie_bleibt_alles_leer()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await CreateRegisterAsync(spa);
        var cancelled = await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id);
        var noShow = await spa.BookOkAsync(TestSpa.At(12), Ct, spa.Ben.Id);
        var plain = await spa.BookOkAsync(TestSpa.At(14), Ct, spa.Anna.Id);
        _ = await spa.PostAsync<AppointmentDto>($"/api/appointments/{cancelled.Id}/cancel", new CancelAppointmentRequest("Krank"), Ct);
        _ = await spa.PostAsync<AppointmentDto>($"/api/appointments/{plain.Id}/cancel", new CancelAppointmentRequest("Verhindert"), Ct);
        await spa.SetStatusAsync(noShow.Id, AppointmentStatus.NoShow, Ct);
        var feeReceipts = new Dictionary<Guid, ReceiptDto>();
        foreach (var id in new[] { cancelled.Id, noShow.Id })
        {
            var receipt = await SellTeaAsync(spa, register, PaymentMethod.Card);
            feeReceipts[id] = receipt;
            await using var scope = spa.Fixture.Factory.Services.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
            var online = scope.ServiceProvider.GetRequiredService<OnlineDbContext>();
            online.CardGuarantees.Add(new CardGuarantee
            {
                AppointmentId = id,
                LocationId = spa.Location.Id,
                CustomerId = spa.Customer.Id,
                Email = "gast@example.at",
                Language = "de",
                Currency = "EUR",
                Provider = "Test",
                FeeAmount = 23.70m,
                Status = CardGuaranteeStatus.Charged,
                ReceiptId = receipt.Id,
                ChargedAt = DateTimeOffset.UtcNow,
            });
            await online.SaveChangesAsync(Ct);
        }

        var page = await spa.GetAsync<ActivityPage>(Path(spa, "?kinds=Cancelled&kinds=StatusChanged&kinds=Paid"), Ct);

        foreach (var id in new[] { cancelled.Id, noShow.Id })
        {
            var entry = page.Items.Single(i => i.AppointmentId == id && i.Kind is ActivityKind.Cancelled or ActivityKind.StatusChanged);
            Assert.Equal((23.70m, $"{register.Code} Nr. {feeReceipts[id].Number}"), (entry.FeeAmount, entry.FeeReceiptNumber));
            var fee = page.Items.Single(i => i.ReceiptId == feeReceipts[id].Id);
            Assert.Equal((true, spa.MassageTreatment.Name, (DateTimeOffset?)(id == cancelled.Id ? TestSpa.At(10) : TestSpa.At(12))), (fee.IsNoShowFee, fee.TreatmentName, fee.AppointmentStart));
        }

        var without = page.Items.Single(i => i.AppointmentId == plain.Id && i.Kind == ActivityKind.Cancelled);
        Assert.Equal((null, null, null), (without.FeeAmount, without.FeeReceiptNumber, without.UnrefundedDeposit));
    }

    [Fact]
    public async Task Nicht_erstattete_Anzahlung_steht_am_Storno_und_faellt_nach_dem_Storno_des_Anzahlungsbelegs_weg()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await CreateRegisterAsync(spa);
        var appointment = await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id);
        var receipt = await SellTeaAsync(spa, register, PaymentMethod.Card);
        await using (var scope = spa.Fixture.Factory.Services.CreateAsyncScope())
        {
            scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
            var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
            var line = await db.Receipts.Where(r => r.Id == receipt.Id).SelectMany(r => r.Lines).FirstAsync(Ct);
            db.AppointmentDeposits.Add(new AppointmentDeposit
            {
                AppointmentId = appointment.Id,
                Amount = 23.70m,
                TaxCategory = TaxCategory.Normal,
                TaxPercent = 20m,
                RevenueAccountId = line.RevenueAccountId,
                ReceiptId = receipt.Id,
                CreatedAt = DateTimeOffset.UtcNow,
            });
            await db.SaveChangesAsync(Ct);
        }

        _ = await spa.PostAsync<AppointmentDto>($"/api/appointments/{appointment.Id}/cancel", new CancelAppointmentRequest("Krank"), Ct);
        var before = (await spa.GetAsync<ActivityPage>(Path(spa, "?kinds=Cancelled"), Ct)).Items.Single();
        await using (var db = await OpenAsync())
        {
            await ExecuteAsync(db, $"""UPDATE aispa."AppointmentDeposits" SET "VoidedAt" = now() WHERE "AppointmentId" = '{appointment.Id}'""");
        }

        var after = (await spa.GetAsync<ActivityPage>(Path(spa, "?kinds=Cancelled"), Ct)).Items.Single();

        Assert.Equal((23.70m, (decimal?)null), (before.UnrefundedDeposit, after.UnrefundedDeposit));
    }

    [Fact]
    public async Task Uhrzeit_gilt_an_jedem_Tag_des_Zeitraums_und_eine_Spanne_von_spaet_bis_frueh_geht_ueber_Mitternacht()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var morning1 = await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id);
        var morning2 = await spa.BookOkAsync(TestSpa.At(12), Ct, spa.Ben.Id);
        var night1 = await spa.BookOkAsync(TestSpa.At(14), Ct, spa.Anna.Id);
        var night2 = await spa.BookOkAsync(TestSpa.At(16), Ct, spa.Ben.Id);
        await using (var db = await OpenAsync())
        {
            foreach (var (id, at) in new[] { (morning1.Id, "2027-01-10T09:00:00+01:00"), (morning2.Id, "2027-01-11T09:30:00+01:00"), (night1.Id, "2027-01-11T23:30:00+01:00"), (night2.Id, "2027-01-12T01:00:00+01:00") })
            {
                await ExecuteAsync(db, $$"""UPDATE sync.history SET changed_at = '{{at}}' WHERE table_name = 'Appointments' AND row_key = '{"Id": "{{id}}"}'::jsonb AND operation = 'I'""");
            }
        }

        async Task<List<Guid?>> BookedAsync(string times) =>
            [.. (await spa.GetAsync<ActivityPage>(Path(spa, $"?kinds=Booked&from=2027-01-10&until=2027-01-12&{times}"), Ct)).Items.Select(i => i.AppointmentId).Order()];

        Assert.Equal([.. new Guid?[] { morning1.Id, morning2.Id }.Order()], await BookedAsync("timeFrom=09:00&timeUntil=10:00"));
        Assert.Equal([.. new Guid?[] { night1.Id, night2.Id }.Order()], await BookedAsync("timeFrom=22:00&timeUntil=02:00"));
        Assert.Equal([night1.Id], await BookedAsync("timeFrom=23:00"));
        Assert.Equal([.. new Guid?[] { morning1.Id, night2.Id }.Order()], await BookedAsync("timeUntil=09:15"));
        Assert.Equal(4, (await BookedAsync("timeFrom=00:00")).Count);
    }

    [Fact]
    public async Task Termin_Filter_liefert_Buchung_Verschiebung_Zahlung_und_Gebuehrenbeleg_des_Termins_und_nichts_von_anderen()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await CreateRegisterAsync(spa);
        var wanted = await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id);
        var other = await spa.BookOkAsync(TestSpa.At(12), Ct, spa.Ben.Id);
        _ = await spa.PostAsync<AppointmentDto>($"/api/appointments/{wanted.Id}/move", new MoveAppointmentRequest(TestSpa.At(11), spa.Anna.Id, null, null), Ct);
        await spa.SetStatusAsync(wanted.Id, AppointmentStatus.CheckedIn, Ct);
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, [wanted.Id]), Ct);
        var payment = await CheckoutAsync(spa, bill.Id, new PaymentInput(PaymentMethod.Cash, 100m, null, null));
        var fee = await SellTeaAsync(spa, register, PaymentMethod.Card);
        var unrelated = await SellTeaAsync(spa, register, PaymentMethod.Cash);
        await using (var scope = spa.Fixture.Factory.Services.CreateAsyncScope())
        {
            scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
            var online = scope.ServiceProvider.GetRequiredService<OnlineDbContext>();
            online.CardGuarantees.Add(new CardGuarantee
            {
                AppointmentId = wanted.Id,
                LocationId = spa.Location.Id,
                CustomerId = spa.Customer.Id,
                Email = "gast@example.at",
                Language = "de",
                Currency = "EUR",
                Provider = "Test",
                FeeAmount = 24m,
                Status = CardGuaranteeStatus.Charged,
                ReceiptId = fee.Id,
                ChargedAt = DateTimeOffset.UtcNow,
            });
            await online.SaveChangesAsync(Ct);
        }

        var page = await spa.GetAsync<ActivityPage>(Path(spa, $"?appointmentId={wanted.Id}"), Ct);

        Assert.Contains(ActivityKind.Booked, page.Items.Select(i => i.Kind));
        Assert.Contains(ActivityKind.Moved, page.Items.Select(i => i.Kind));
        Assert.Equal(new[] { payment.Id, fee.Id }.Order(), page.Items.Where(i => i.ReceiptId is not null).Select(i => i.ReceiptId!.Value).Order());
        Assert.DoesNotContain(page.Items, i => i.ReceiptId == unrelated.Id || i.AppointmentId == other.Id);
        Assert.All(page.Items, i => Assert.Equal(wanted.Id, i.AppointmentId));
    }

    [Fact]
    public async Task Trefferzahlen_je_Art_sind_die_Zeilenzahl_der_Liste_mit_genau_dieser_Art_und_nur_auf_der_ersten_Seite()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await CreateRegisterAsync(spa);
        var (lena, lenaId) = await StaffAsync(spa, "Lena", StaffRole.Reception);
        using var client = lena;
        var first = await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id);
        _ = await spa.BookOkAsync(TestSpa.At(12), Ct, spa.Ben.Id);
        _ = await spa.PostAsync<AppointmentDto>($"/api/appointments/{first.Id}/cancel", new CancelAppointmentRequest("Krank"), Ct);
        var receipt = await SellTeaAsync(spa, register, PaymentMethod.Cash);
        _ = await spa.PostAsync<ReceiptDto>($"/api/pos/receipts/{receipt.Id}/void", new VoidRequest("Doppelt"), Ct);
        _ = await TestSpa.ReadAsync<AppointmentDto>(await lena.PostAsJsonAsync("/api/appointments",
            new AppointmentRequest(spa.Location.Id, spa.MassageTreatment.Id, spa.Customer.Id, TestSpa.At(14), spa.Anna.Id, null, null, null), TestSpa.Json, Ct), Ct);

        foreach (var filter in new[] { "", "&search=Eva", $"&actor={lenaId}", "&search=Tee" })
        {
            var page = await spa.GetAsync<ActivityPage>(Path(spa, $"?take=200{filter}"), Ct);
            Assert.NotEmpty(page.KindCounts!);
            foreach (var (kind, count) in page.KindCounts!)
            {
                var byKind = await spa.GetAsync<ActivityPage>(Path(spa, $"?take=200{filter}&kinds={kind}"), Ct);
                Assert.Equal(count, byKind.Items.Count);
            }
        }

        var unfiltered = await spa.GetAsync<ActivityPage>(Path(spa, "?take=200"), Ct);
        Assert.Equal(unfiltered.KindCounts, (await spa.GetAsync<ActivityPage>(Path(spa, "?take=200&kinds=Booked"), Ct)).KindCounts);
        Assert.Equal((3, 1), (unfiltered.KindCounts![ActivityKind.Booked], unfiltered.KindCounts[ActivityKind.ReceiptVoided]));
        var firstOfMany = await spa.GetAsync<ActivityPage>(Path(spa, "?take=1"), Ct);
        Assert.Null((await spa.GetAsync<ActivityPage>(Path(spa, $"?take=1&before={firstOfMany.NextBefore}"), Ct)).KindCounts);

        var (tom, _) = await StaffAsync(spa, "Tom", StaffRole.Therapist);
        using var therapist = tom;
        var asTherapist = (await tom.GetFromJsonAsync<ActivityPage>(Path(spa), TestSpa.Json, Ct))!;
        Assert.DoesNotContain(asTherapist.KindCounts!.Keys, k => k is ActivityKind.Paid or ActivityKind.Deposit or ActivityKind.ReceiptVoided or ActivityKind.Request or ActivityKind.RosterChanged);
        Assert.Null(asTherapist.DaySums);
    }

    [Fact]
    public async Task Tagessummen_sind_die_Betraege_der_Eintraege_je_Tag_mit_Filter_und_stimmen_ohne_Filter_mit_den_Belegen_des_Tages_ueberein()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await CreateRegisterAsync(spa);
        var cash = await SellTeaAsync(spa, register, PaymentMethod.Cash);
        var card = await SellTeaAsync(spa, register, PaymentMethod.Card);
        var voided = await spa.PostAsync<ReceiptDto>($"/api/pos/receipts/{card.Id}/void", new VoidRequest("Doppelt"), Ct);
        var depositReceipt = await SellTeaAsync(spa, register, PaymentMethod.Card);
        var appointment = await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id);
        await using (var scope = spa.Fixture.Factory.Services.CreateAsyncScope())
        {
            scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
            var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
            var line = await db.Receipts.Where(r => r.Id == depositReceipt.Id).SelectMany(r => r.Lines).FirstAsync(Ct);
            db.AppointmentDeposits.Add(new AppointmentDeposit
            {
                AppointmentId = appointment.Id,
                Amount = depositReceipt.Total,
                TaxCategory = TaxCategory.Normal,
                TaxPercent = 20m,
                RevenueAccountId = line.RevenueAccountId,
                ReceiptId = depositReceipt.Id,
                CreatedAt = DateTimeOffset.UtcNow,
            });
            await db.SaveChangesAsync(Ct);
        }

        var page = await spa.GetAsync<ActivityPage>(Path(spa, "?take=200"), Ct);

        var day = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(cash.IssuedAt, Vienna).DateTime);
        var amounts = page.Items.Where(i => i.Amount is not null).ToList();
        var sums = Assert.Single(page.DaySums!);
        Assert.Equal((day, amounts.Where(i => i.Kind != ActivityKind.ReceiptVoided).Sum(i => i.Amount!.Value), amounts.Where(i => i.Kind == ActivityKind.ReceiptVoided).Sum(i => i.Amount!.Value)),
            (sums.Day, sums.Payments, sums.Voids));
        Assert.Equal((72m, -24m), (sums.Payments, sums.Voids));

        // Abstimmprobe: Zahlungen plus Stornos eines Tages sind die Summe der Belege des Tages an den Kassen des Standorts (Stornobelege negativ).
        await using (var db = await OpenAsync())
        {
            await using var command = new NpgsqlCommand($"""
                SELECT COALESCE(SUM(r."Total"), 0) FROM aispa."Receipts" r JOIN aispa."CashRegisters" g ON g."Id" = r."RegisterId"
                 WHERE g."LocationId" = '{spa.Location.Id}' AND (r."IssuedAt" AT TIME ZONE 'Europe/Vienna')::date = '{day:yyyy-MM-dd}'
                """, db);
            Assert.Equal(sums.Payments + sums.Voids, (decimal)(await command.ExecuteScalarAsync(Ct))!);
        }

        var onlyVoids = await spa.GetAsync<ActivityPage>(Path(spa, "?kinds=ReceiptVoided"), Ct);
        Assert.Equal((0m, -24m), (onlyVoids.DaySums!.Single().Payments, onlyVoids.DaySums!.Single().Voids));
        var viaSearch = await spa.GetAsync<ActivityPage>(Path(spa, $"?search={Uri.EscapeDataString($"{register.Code} Nr. {cash.Number}")}"), Ct);
        Assert.Equal((24m, 0m), (viaSearch.DaySums!.Single().Payments, viaSearch.DaySums!.Single().Voids));
        Assert.Empty((await spa.GetAsync<ActivityPage>(Path(spa, "?kinds=Booked"), Ct)).DaySums!);
        Assert.Equal(-card.Total, voided.Total);
    }

    [Fact]
    public async Task Ein_Beleg_mit_zwei_Anzahlungen_nennt_in_Zeile_und_Tagessumme_deren_Summe()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await CreateRegisterAsync(spa);
        var receipt = await SellTeaAsync(spa, register, PaymentMethod.Card);
        var first = await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id);
        var second = await spa.BookOkAsync(TestSpa.At(12), Ct, spa.Anna.Id);
        await using (var scope = spa.Fixture.Factory.Services.CreateAsyncScope())
        {
            scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
            var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
            var line = await db.Receipts.Where(r => r.Id == receipt.Id).SelectMany(r => r.Lines).FirstAsync(Ct);
            foreach (var (appointment, amount) in new[] { (first.Id, 10m), (second.Id, 14m) })
            {
                db.AppointmentDeposits.Add(new AppointmentDeposit
                {
                    AppointmentId = appointment,
                    Amount = amount,
                    TaxCategory = TaxCategory.Normal,
                    TaxPercent = 20m,
                    RevenueAccountId = line.RevenueAccountId,
                    ReceiptId = receipt.Id,
                    CreatedAt = DateTimeOffset.UtcNow,
                });
            }

            await db.SaveChangesAsync(Ct);
        }

        var page = await spa.GetAsync<ActivityPage>(Path(spa, "?take=200"), Ct);

        var entry = Assert.Single(page.Items, i => i.Kind == ActivityKind.Deposit);
        Assert.Equal(24m, entry.Amount);
        Assert.Equal($"Anzahlung 24,00 € Karte kassiert von Test Person (Beleg {register.Code} Nr. {receipt.Number})", entry.Text);
        Assert.Equal(24m, Assert.Single(page.DaySums!).Payments);
    }

    [Fact]
    public async Task Tagessummen_liefert_der_Verlauf_nur_mit_dem_Recht_Berichte_mit_Betraegen_die_Zahlungszeilen_bleiben_fuer_die_Rezeption_sichtbar()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await CreateRegisterAsync(spa);
        await SellTeaAsync(spa, register, PaymentMethod.Cash);
        var (lena, _) = await StaffAsync(spa, "Lena", StaffRole.Reception);
        using var reception = lena;

        var asReception = (await lena.GetFromJsonAsync<ActivityPage>(Path(spa, "?take=200"), TestSpa.Json, Ct))!;
        var asOwner = await spa.GetAsync<ActivityPage>(Path(spa, "?take=200"), Ct);

        Assert.Contains(asReception.Items, i => i.Kind == ActivityKind.Paid);
        Assert.Null(asReception.DaySums);
        Assert.Equal(24m, Assert.Single(asOwner.DaySums!).Payments);
    }

    private static async Task<ReceiptDto> SellTeaAsync(TestSpa spa, CashRegisterDto register, PaymentMethod method)
    {
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, []), Ct);
        await spa.PostAsync<BillDto>($"/api/pos/bills/{bill.Id}/lines",
            new BillLineInput(BillLineKind.Custom, null, null, 1, 24m, 0, "Tee", TaxCategory.Normal, null, null, null), Ct);
        return await CheckoutAsync(spa, bill.Id, new PaymentInput(method, 24m, null, null));
    }

    private static async Task<CashRegisterDto> CreateRegisterAsync(TestSpa spa, Guid? locationId = null) =>
        await spa.PostAsync<CashRegisterDto>("/api/pos/registers", new CashRegisterInput(
            locationId ?? spa.Location.Id, $"V-{Guid.NewGuid():N}"[..14], FiscalCountry.AT, "Test-Spa GmbH\nTeststraße 1, 1010 Wien\nATU12345678",
            "Test-Spa GmbH", "AT61 1904 3002 3457 3201", null), Ct);

    private static Task<ReceiptDto> CheckoutAsync(TestSpa spa, Guid billId, params PaymentInput[] payments) =>
        spa.PostAsync<ReceiptDto>($"/api/pos/bills/{billId}/checkout", new CheckoutRequest(null, payments), Ct);

    /// <summary>Weiteres Konto im Spa mit eigenem Anzeigenamen; liefert den Client und die Benutzer-Id.</summary>
    private async Task<(HttpClient Client, string UserId)> StaffAsync(TestSpa spa, string name, StaffRole role)
    {
        var email = $"{name.ToLowerInvariant()}-{Guid.NewGuid():N}@aispa.test";
        using var client = fixture.CreateClient(spa.Cookie);
        var response = await client.PostAsJsonAsync("/api/auth/dev/register", new DevRegistration(email, name, role, [spa.Location.Id]), TestSpa.Json, Ct);
        response.EnsureSuccessStatusCode();
        await using var db = await OpenAsync();
        await using var command = new NpgsqlCommand($"""SELECT "Id" FROM aispa."AspNetUsers" WHERE "Email" = '{email}'""", db);
        var userId = (string)(await command.ExecuteScalarAsync(Ct))!;
        return (fixture.CreateClient(string.Join("; ", response.Headers.GetValues("Set-Cookie").Select(c => c.Split(';')[0]))), userId);
    }

    private async Task<NpgsqlConnection> OpenAsync()
    {
        var db = new NpgsqlConnection(fixture.ConnectionString);
        await db.OpenAsync(Ct);
        return db;
    }

    private static async Task ExecuteAsync(NpgsqlConnection db, string sql)
    {
        await using var command = new NpgsqlCommand(sql, db);
        await command.ExecuteNonQueryAsync(Ct);
    }

    [Fact]
    public async Task Die_erste_Seite_nennt_die_Treffer_und_alle_Eintraege_des_Zeitraums_ohne_die_uebrigen_Filter()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await CreateRegisterAsync(spa);
        var (_, lenaId) = await StaffAsync(spa, "Lena", StaffRole.Reception);
        var first = await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id);
        _ = await spa.BookOkAsync(TestSpa.At(12), Ct, spa.Ben.Id);
        _ = await spa.PostAsync<AppointmentDto>($"/api/appointments/{first.Id}/cancel", new CancelAppointmentRequest("Krank"), Ct);
        _ = await SellTeaAsync(spa, register, PaymentMethod.Cash);

        var unfiltered = await spa.GetAsync<ActivityPage>(Path(spa, "?take=200"), Ct);
        var everything = unfiltered.Items.Count;
        Assert.Equal((everything, everything), (unfiltered.Matching, unfiltered.All));

        string[] filters = ["kinds=Booked", "kinds=Booked&kinds=Cancelled", "search=Eva", "search=Eva&kinds=Booked", $"actor={lenaId}", "channel=Reception",
            $"customerId={spa.Customer.Id}", $"appointmentId={first.Id}", "timeFrom=00:00&timeUntil=00:01", "search=gibt-es-nicht"];
        foreach (var filter in filters)
        {
            var page = await spa.GetAsync<ActivityPage>(Path(spa, $"?take=200&{filter}"), Ct);
            Assert.True(page.Matching == page.Items.Count && page.All == everything, $"{filter}: {page.Matching} von {page.All}, Zeilen {page.Items.Count} von {everything}");
        }

        // Zeitraum und Termintag sind der Rahmen, kein Filter: „von y“ zählt nur darin.
        var yesterday = await spa.GetAsync<ActivityPage>(Path(spa, $"?search=Eva&until={ViennaToday.AddDays(-1):yyyy-MM-dd}"), Ct);
        Assert.Equal((0, 0), (yesterday.Matching, yesterday.All));
        var ofDay = await spa.GetAsync<ActivityPage>(Path(spa, "?take=200&appointmentDay=2027-03-01"), Ct);
        var ofDayCancelled = await spa.GetAsync<ActivityPage>(Path(spa, "?take=200&appointmentDay=2027-03-01&kinds=Cancelled"), Ct);
        Assert.Equal((1, ofDay.Items.Count), (ofDayCancelled.Matching, ofDayCancelled.All));

        var second = await spa.GetAsync<ActivityPage>(Path(spa, $"?take=1&before={unfiltered.Items[0].Seq}"), Ct);
        Assert.Equal((null, null), (second.Matching, second.All));
    }

    [Fact]
    public async Task Ohne_Zahlungsrecht_zaehlen_auch_alle_Eintraege_des_Zeitraums_keine_Zahlungen()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        _ = await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id);
        _ = await SellTeaAsync(spa, await CreateRegisterAsync(spa), PaymentMethod.Cash);
        var (tom, _) = await StaffAsync(spa, "Tom", StaffRole.Therapist);
        using var therapist = tom;

        var visible = (await tom.GetFromJsonAsync<ActivityPage>(Path(spa, "?take=200"), TestSpa.Json, Ct))!;
        var searched = (await tom.GetFromJsonAsync<ActivityPage>(Path(spa, "?take=200&search=gibt-es-nicht"), TestSpa.Json, Ct))!;

        Assert.Equal((0, visible.Items.Count), (searched.Matching, searched.All));
        Assert.True((await spa.GetAsync<ActivityPage>(Path(spa, "?take=200"), Ct)).All > visible.All);
    }
}
