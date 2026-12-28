using System.Net;
using AispaStudio.Api.Online;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AispaStudio.Api.Tests;

public sealed class DepositTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string NewEmail() => $"anzahlung-{Guid.NewGuid():N}@example.at";

    /// <summary>Standort mit 30 % Anzahlung, Buchungshorizont ein Jahr (die Testtermine liegen im März 2027).</summary>
    private static Task<LocationOnlineRules> RequireDepositAsync(TestSpa spa, int percent = 30, int noShowFee = 0, int holdHours = 0) =>
        spa.PutAsync<LocationOnlineRules>($"/api/locations/{spa.Location.Id}/online-rules",
            new LocationOnlineRules(true, 60, 365, 24, 15, null, false, noShowFee, holdHours, false, percent), Ct);

    private static OnlineBookingRequest Request(TestSpa spa, DateTimeOffset start, string email, bool accept) =>
        new(spa.Location.Id, spa.MassageTreatment.Id, start, new OnlineContact("Ida", "Anzahl", email, null), null, true, "de", accept);

    private static async Task<CashRegisterDto> CreateRegisterAsync(TestSpa spa) =>
        await spa.PostAsync<CashRegisterDto>("/api/pos/registers", new CashRegisterInput(
            spa.Location.Id, $"A-{Guid.NewGuid():N}"[..14], FiscalCountry.AT, "Test-Spa GmbH\nTeststraße 1, 1010 Wien\nATU12345678",
            "Test-Spa GmbH", "AT61 1904 3002 3457 3201", null), Ct);

    private static async Task<OnlineBookingConfirmation> BookAsync(TestSpa spa, DateTimeOffset start, string email)
    {
        using var client = spa.OnlineClient();
        var response = await client.PostAsJsonAsync("/api/online/bookings", Request(spa, start, email, true), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await TestSpa.ReadAsync<OnlineBookingConfirmation>(response, Ct);
    }

    private static async Task<DepositStaffDto> WaitForAsync(TestSpa spa, Guid appointmentId, Func<DepositStaffDto, bool> done)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        while (true)
        {
            var deposit = await spa.GetAsync<DepositStaffDto>($"/api/appointments/{appointmentId}/deposit", Ct);
            if (done(deposit))
            {
                return deposit;
            }

            await Task.Delay(50, timeout.Token);
        }
    }

    private static async Task<DepositStaffDto> PayAsync(TestSpa spa, OnlineBookingConfirmation booked)
    {
        using var client = spa.OnlineClient();
        var paid = await client.PostAsJsonAsync($"/api/online/bookings/{booked.ManageToken}/deposit/test", new TestPaymentResult(true), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.OK, paid.StatusCode);
        return await WaitForAsync(spa, booked.Appointment.Id, d => d.Status == OnlineDepositStatus.Receipted);
    }

    /// <summary>Rechnung an der Kassa mit der Anzahlungszeile auf den Termin, noch unbezahlt.</summary>
    private static async Task<BillDto> OpenDepositBillAsync(TestSpa spa, CashRegisterDto register, Guid appointmentId)
    {
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, []), Ct);
        return await spa.PostAsync<BillDto>($"/api/pos/bills/{bill.Id}/lines",
            new BillLineInput(BillLineKind.Deposit, appointmentId, null, 1, 23.70m, 0, null, null, null, null, null), Ct);
    }

    private static Task<ReceiptDto> PayCashAsync(TestSpa spa, Guid billId, decimal amount) =>
        spa.PostAsync<ReceiptDto>($"/api/pos/bills/{billId}/checkout", new CheckoutRequest(null, [new PaymentInput(PaymentMethod.Cash, amount, null, null)]), Ct);

    private async Task<int> AccessLinkCountAsync(TestSpa spa, Guid appointmentId)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        return await scope.ServiceProvider.GetRequiredService<OnlineDbContext>().AccessLinks.CountAsync(l => l.AppointmentId == appointmentId, Ct);
    }

    [Fact]
    public async Task Anzahlung_bekommt_einen_Anzahlungsbeleg_und_wird_beim_Kassieren_verrechnet()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await RequireDepositAsync(spa, noShowFee: 50);
        var register = await CreateRegisterAsync(spa);
        var email = NewEmail();
        using var client = spa.OnlineClient();

        var treatments = await client.GetFromJsonAsync<List<OnlineTreatment>>($"/api/online/locations/{spa.Location.Id}/treatments", TestSpa.Json, Ct);
        Assert.Equal(30, Assert.Single(treatments!, t => t.Id == spa.MassageTreatment.Id).DepositPercent);
        var refused = await client.PostAsJsonAsync("/api/online/bookings", Request(spa, TestSpa.At(10), email, false), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Contains("Bedingungen der Anzahlung", await refused.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);

        var booked = await BookAsync(spa, TestSpa.At(10), email);
        // Die Anzahlung ersetzt die Kartenhinterlegung.
        Assert.Null(booked.Appointment.CardGuarantee);
        var deposit = booked.Appointment.Deposit!;
        Assert.Equal((23.70m, 30, OnlineDepositStatus.Pending, true), (deposit.Amount, deposit.Percent, deposit.Status, deposit.TestMode));
        var confirmation = await fixture.Mailbox.WaitForAsync(email, m => m.Subject.StartsWith("Termin bestätigt", StringComparison.Ordinal), Ct);
        Assert.Contains("Anzahlung: 23,70 EUR (30 % des Preises)", confirmation.Text, StringComparison.Ordinal);

        var receipted = await PayAsync(spa, booked);
        var depositReceipt = await spa.GetAsync<ReceiptDto>($"/api/pos/receipts/{receipted.ReceiptId}", Ct);
        Assert.Equal(23.70m, depositReceipt.Total);
        var depositLine = Assert.Single(depositReceipt.Lines);
        Assert.StartsWith("Anzahlung Massage", depositLine.Description, StringComparison.Ordinal);
        Assert.Equal(20m, depositLine.TaxPercent);
        Assert.Equal(PaymentMethod.Card, Assert.Single(depositReceipt.Payments).Method);
        var mail = await fixture.Mailbox.WaitForAsync(email, m => m.Subject.StartsWith("Anzahlung erhalten", StringComparison.Ordinal), Ct);
        Assert.Contains($"Beleg: {register.Code} Nr. {depositReceipt.Number}", mail.Text, StringComparison.Ordinal);
        var guest = await client.GetFromJsonAsync<OnlineAppointment>($"/api/online/bookings/{booked.ManageToken}", TestSpa.Json, Ct);
        Assert.Equal(OnlineDepositStatus.Receipted, guest!.Deposit!.Status);
        Assert.StartsWith($"{register.Code} Nr. {depositReceipt.Number}", guest.Deposit.Receipt, StringComparison.Ordinal);

        // Kassieren der Behandlung: nur der Rest ist offen, die Anzahlung steht als Abzug mit gleichem Steuersatz auf dem Beleg.
        await spa.SetStatusAsync(booked.Appointment.Id, AppointmentStatus.CheckedIn, Ct);
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, [booked.Appointment.Id]), Ct);
        Assert.Equal((79m, 23.70m, 55.30m), (bill.Total, bill.DepositCredit, bill.Open));
        Assert.Equal(23.70m, Assert.Single(bill.Lines).DepositCredit);
        var sale = await spa.PostAsync<ReceiptDto>($"/api/pos/bills/{bill.Id}/checkout",
            new CheckoutRequest(null, [new PaymentInput(PaymentMethod.Card, 55.30m, null, null)]), Ct);
        Assert.Equal(55.30m, sale.Total);
        var credit = Assert.Single(sale.Lines, l => l.Amount < 0);
        Assert.Equal((-23.70m, 20m), (credit.Amount, credit.TaxPercent));
        Assert.Contains($"Beleg {RegisterCodes.DocumentPrefix(register.Code, register.FiscalId)} Nr. {depositReceipt.Number}", credit.Description, StringComparison.Ordinal);
        Assert.Equal(55.30m, Assert.Single(sale.Taxes).Gross);
        var settled = await spa.GetAsync<DepositStaffDto>($"/api/appointments/{booked.Appointment.Id}/deposit", Ct);
        Assert.True(settled.Settled);
        Assert.Equal(sale.Id, settled.SettledReceiptId);

        // Der Anzahlungsbeleg ist jetzt verrechnet und lässt sich nicht mehr allein stornieren.
        var voidDeposit = await spa.Client.PostAsJsonAsync($"/api/pos/receipts/{depositReceipt.Id}/void", new VoidRequest("Fehler"), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.BadRequest, voidDeposit.StatusCode);

        // Storno des Behandlungsbelegs: die Anzahlung steht wieder zur Verrechnung bereit.
        await spa.PostAsync<ReceiptDto>($"/api/pos/receipts/{sale.Id}/void", new VoidRequest("Falsch kassiert"), Ct);
        var reopened = await spa.GetAsync<BillDto>($"/api/pos/bills/{bill.Id}", Ct);
        Assert.Equal((23.70m, 55.30m), (reopened.DepositCredit, reopened.Open));
        Assert.False((await spa.GetAsync<DepositStaffDto>($"/api/appointments/{booked.Appointment.Id}/deposit", Ct)).Settled);
    }

    [Fact]
    public async Task Rezeption_fordert_die_Anzahlung_per_Link_an_und_der_Gast_bezahlt()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        // Mit Zahlungsfrist: Sie gilt für Online-Buchungen, nicht für die Anforderung der Rezeption.
        await RequireDepositAsync(spa, holdHours: 2);
        var register = await CreateRegisterAsync(spa);
        var email = NewEmail();
        var customer = await spa.PostAsync<CustomerDto>("/api/customers", new CustomerInput("Lea", "Telefon", email, null, null, null), Ct);
        var booked = await TestSpa.ReadAsync<AppointmentDto>(await spa.BookAsync(TestSpa.At(14), Ct, customer: customer.Id), Ct);

        var offer = await spa.GetAsync<DepositRequestOffer>($"/api/appointments/{booked.Id}/deposit/offer", Ct);
        Assert.Equal((true, 23.70m, 30, "EUR"), (offer.Possible, offer.Amount, offer.Percent, offer.Currency));
        var requested = await spa.PostAsync<DepositStaffDto>($"/api/appointments/{booked.Id}/deposit/request", new { }, Ct);
        Assert.Equal((OnlineDepositStatus.Pending, 23.70m), (requested.Status, requested.Amount));

        var mail = await fixture.Mailbox.WaitForAsync(email, m => m.Subject.StartsWith("Anzahlung für Massage", StringComparison.Ordinal), Ct);
        Assert.Contains("Anzahlung von 23,70 EUR (30 % des Preises)", mail.Text, StringComparison.Ordinal);
        var token = global::System.Text.RegularExpressions.Regex.Match(mail.Text, "#/termin/([A-Za-z0-9_-]+)").Groups[1].Value;
        using var client = spa.OnlineClient();
        var page = await client.GetFromJsonAsync<OnlineAppointment>($"/api/online/bookings/{token}", TestSpa.Json, Ct);
        Assert.Equal((OnlineDepositStatus.Pending, 23.70m), (page!.Deposit!.Status, page.Deposit.Amount));
        // Keine Frist: Der Termin der Rezeption bleibt auch ohne Zahlung stehen.
        Assert.Null(page.Deposit.PayUntil);

        // Solange nicht bezahlt ist, schickt ein zweiter Aufruf einen neuen Link.
        var again = await spa.PostAsync<DepositStaffDto>($"/api/appointments/{booked.Id}/deposit/request", new { }, Ct);
        Assert.Equal(OnlineDepositStatus.Pending, again.Status);

        var paid = await client.PostAsJsonAsync($"/api/online/bookings/{token}/deposit/test", new TestPaymentResult(true), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.OK, paid.StatusCode);
        var receipted = await WaitForAsync(spa, booked.Id, d => d.Status == OnlineDepositStatus.Receipted);
        var receipt = await spa.GetAsync<ReceiptDto>($"/api/pos/receipts/{receipted.ReceiptId}", Ct);
        Assert.Equal(23.70m, receipt.Total);

        // Beim Kassieren wird sie verrechnet wie eine Anzahlung aus dem Online-Buchen.
        await spa.SetStatusAsync(booked.Id, AppointmentStatus.CheckedIn, Ct);
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, [booked.Id]), Ct);
        Assert.Equal((79m, 23.70m, 55.30m), (bill.Total, bill.DepositCredit, bill.Open));

        var paidAlready = await spa.Client.PostAsJsonAsync($"/api/appointments/{booked.Id}/deposit/request", new { }, TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.Conflict, paidAlready.StatusCode);
        Assert.Contains("schon eine Anzahlung", await paidAlready.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Ohne_Mailadresse_gehen_Anzahlungslink_und_Beleg_per_SMS()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await RequireDepositAsync(spa);
        await CreateRegisterAsync(spa);
        var number = $"+43 664 {Random.Shared.Next(1000000, 9999999)}";
        var phone = PhoneNumbers.Normalize(number);
        var customer = await spa.PostAsync<CustomerDto>("/api/customers", new CustomerInput("Sam", "Telefon", null, number, null, null), Ct);
        var booked = await TestSpa.ReadAsync<AppointmentDto>(await spa.BookAsync(TestSpa.At(14), Ct, customer: customer.Id), Ct);

        await spa.PostAsync<DepositStaffDto>($"/api/appointments/{booked.Id}/deposit/request", new { }, Ct);
        var link = Assert.Single(fixture.Texts.To(phone));
        Assert.StartsWith("Anzahlung für Massage: ", link.Text, StringComparison.Ordinal);
        var token = global::System.Text.RegularExpressions.Regex.Match(link.Text, "#/termin/([A-Za-z0-9_-]+)").Groups[1].Value;

        using var client = spa.OnlineClient();
        var paid = await client.PostAsJsonAsync($"/api/online/bookings/{token}/deposit/test", new TestPaymentResult(true), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.OK, paid.StatusCode);
        await WaitForAsync(spa, booked.Id, d => d.Status == OnlineDepositStatus.Receipted);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        while (fixture.Texts.To(phone).Count < 2)
        {
            await Task.Delay(50, timeout.Token);
        }

        Assert.Equal("Anzahlung erhalten: Massage", fixture.Texts.To(phone)[1].Text);
    }

    [Fact]
    public async Task Ohne_Regel_oder_ohne_Mail_laesst_sich_keine_Anzahlung_anfordern()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        // Weder Mailadresse noch Handynummer: kein Weg für den Link.
        var noMail = await spa.PostAsync<CustomerDto>("/api/customers", new CustomerInput("Ohne", "Mail", null, null, null, null), Ct);
        var booked = await TestSpa.ReadAsync<AppointmentDto>(await spa.BookAsync(TestSpa.At(15), Ct, customer: noMail.Id), Ct);

        var withoutRule = await spa.GetAsync<DepositRequestOffer>($"/api/appointments/{booked.Id}/deposit/offer", Ct);
        await RequireDepositAsync(spa);
        await CreateRegisterAsync(spa);
        var withoutMail = await spa.GetAsync<DepositRequestOffer>($"/api/appointments/{booked.Id}/deposit/offer", Ct);
        var request = await spa.Client.PostAsJsonAsync($"/api/appointments/{booked.Id}/deposit/request", new { }, TestSpa.Json, Ct);
        var unknown = await spa.Client.GetAsync($"/api/appointments/{Guid.NewGuid()}/deposit/offer", Ct);

        Assert.False(withoutRule.Possible);
        Assert.Contains("keine Anzahlung eingestellt", withoutRule.Reason, StringComparison.Ordinal);
        Assert.False(withoutMail.Possible);
        Assert.Contains("weder eine E-Mail-Adresse noch eine Handynummer", withoutMail.Reason, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Conflict, request.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
    }

    [Fact]
    public async Task Rechtzeitige_Absage_storniert_den_Anzahlungsbeleg_und_erstattet()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await RequireDepositAsync(spa, percent: 100);
        await CreateRegisterAsync(spa);
        var email = NewEmail();
        var booked = await BookAsync(spa, TestSpa.At(11), email);
        Assert.Equal(79m, booked.Appointment.Deposit!.Amount);
        var confirmation = await fixture.Mailbox.WaitForAsync(email, m => m.Subject.StartsWith("Termin bestätigt", StringComparison.Ordinal), Ct);
        Assert.Contains("Vorauszahlung: 79,00 EUR", confirmation.Text, StringComparison.Ordinal);
        var receipted = await PayAsync(spa, booked);

        using var client = spa.OnlineClient();
        var cancel = await client.PostAsync($"/api/online/bookings/{booked.ManageToken}/cancel", null, Ct);
        Assert.Equal(HttpStatusCode.OK, cancel.StatusCode);
        var refunded = await WaitForAsync(spa, booked.Appointment.Id, d => d.Status == OnlineDepositStatus.Refunded);
        var refund = await spa.GetAsync<OnlineRefundDto>($"/api/pos/receipts/{receipted.ReceiptId}/online-refund", Ct);
        var mail = await fixture.Mailbox.WaitForAsync(email, m => m.Subject.StartsWith("Rückerstattung", StringComparison.Ordinal), Ct);

        Assert.True(refunded.Voided);
        Assert.Equal((OnlinePaymentSource.Deposit, OnlineRefundStatus.Refunded, 79m), (refund.Source, refund.Status, refund.Amount));
        Assert.Contains("Ihre Anzahlung storniert", mail.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Bei_Nichterscheinen_bleibt_die_Anzahlung_und_ohne_Kasse_gilt_die_Karte()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await RequireDepositAsync(spa, noShowFee: 50);

        // Ohne Kasse kein Anzahlungsbeleg: dann wird wie bisher eine Karte hinterlegt.
        var withoutRegister = await BookAsync(spa, TestSpa.At(10), NewEmail());
        Assert.Null(withoutRegister.Appointment.Deposit);
        Assert.Equal(39.50m, withoutRegister.Appointment.CardGuarantee!.FeeAmount);

        await CreateRegisterAsync(spa);
        var booked = await BookAsync(spa, TestSpa.At(12), NewEmail());
        await PayAsync(spa, booked);
        await spa.SetStatusAsync(booked.Appointment.Id, AppointmentStatus.NoShow, Ct);
        var kept = await spa.GetAsync<DepositStaffDto>($"/api/appointments/{booked.Appointment.Id}/deposit", Ct);

        Assert.True(kept.Kept);
        Assert.Contains("Einbehalten", kept.Hint, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Besuch_eines_Gastes_ohne_Namen_erlaesst_der_buchenden_Person_die_Anzahlung_nicht()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await CreateRegisterAsync(spa);
        await spa.PutAsync<LocationOnlineRules>($"/api/locations/{spa.Location.Id}/online-rules",
            new LocationOnlineRules(true, 60, 365, 24, 15, null, false, 0, 0, true, 30), Ct);
        var email = NewEmail();
        var booker = await spa.PostAsync<CustomerDto>("/api/customers", new CustomerInput("Eva", "Bucht", email, null, null, null), Ct);
        var massage = spa.MassageTreatment.Id;
        var group = await spa.PostAsync<GroupBookingResult>("/api/appointment-groups", new GroupBookingRequest(spa.Location.Id, TestSpa.At(10),
            [new GroupBookingItem(massage, booker.Id, 0, PlaceholderGuest: 1), new GroupBookingItem(massage, booker.Id, 0, PlaceholderGuest: 2)], 0), Ct);
        await spa.SetStatusAsync(group.Appointments[0].Id, AppointmentStatus.Completed, Ct);

        var booked = await BookAsync(spa, TestSpa.At(14), email);

        Assert.Equal(23.70m, booked.Appointment.Deposit?.Amount);
    }

    [Fact]
    public async Task Vor_Ablauf_der_Zahlungsfrist_bekommt_der_Gast_einmal_eine_Erinnerung()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await RequireDepositAsync(spa, holdHours: 2);
        await CreateRegisterAsync(spa);
        var email = NewEmail();
        var open = await BookAsync(spa, TestSpa.At(13), email);
        var payUntil = open.Appointment.Deposit!.PayUntil!.Value;
        var release = fixture.Factory.Services.GetRequiredService<UnsecuredBookingRelease>();

        var tooEarly = await release.RemindOnceAsync(payUntil.AddMinutes(-45), spa.Location.Id, Ct);
        var due = await release.RemindOnceAsync(payUntil.AddMinutes(-25), spa.Location.Id, Ct);
        var again = await release.RemindOnceAsync(payUntil.AddMinutes(-20), spa.Location.Id, Ct);

        Assert.Equal((0, 1, 0), (tooEarly, due, again));
        var mail = await fixture.Mailbox.WaitForAsync(email, m => m.Subject.StartsWith("Bitte Buchung abschließen", StringComparison.Ordinal), Ct);
        Assert.Contains("fehlt noch die Anzahlung", mail.Text, StringComparison.Ordinal);
        Assert.Contains("Bitte bezahlen Sie die Anzahlung bis", mail.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Unbezahlte_Anzahlung_gibt_den_Termin_nach_der_Frist_frei()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await RequireDepositAsync(spa, holdHours: 2);
        await CreateRegisterAsync(spa);
        var email = NewEmail();
        var open = await BookAsync(spa, TestSpa.At(13), email);
        var payUntil = open.Appointment.Deposit!.PayUntil!.Value;
        var release = fixture.Factory.Services.GetRequiredService<UnsecuredBookingRelease>();

        var due = await release.RunOnceAsync(payUntil.AddMinutes(5), spa.Location.Id, Ct);
        var released = await WaitForAsync(spa, open.Appointment.Id, d => d.Status == OnlineDepositStatus.Released);
        var mail = await fixture.Mailbox.WaitForAsync(email, m => m.Subject.StartsWith("Termin automatisch storniert", StringComparison.Ordinal), Ct);
        using var client = spa.OnlineClient();
        var guest = await client.GetFromJsonAsync<OnlineAppointment>($"/api/online/bookings/{open.ManageToken}", TestSpa.Json, Ct);

        Assert.Equal(1, due);
        Assert.Contains("nicht bezahlt", released.Hint, StringComparison.Ordinal);
        Assert.Contains("Anzahlung", mail.Text, StringComparison.Ordinal);
        Assert.Equal(OnlineAppointmentState.Cancelled, guest!.State);
    }

    [Fact]
    public async Task Nach_Anzahlung_an_der_Kassa_laesst_sich_keine_per_Link_anfordern()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await RequireDepositAsync(spa);
        var register = await CreateRegisterAsync(spa);
        var customer = await spa.PostAsync<CustomerDto>("/api/customers", new CustomerInput("Bea", "Bar", NewEmail(), null, null, null), Ct);
        var booked = await TestSpa.ReadAsync<AppointmentDto>(await spa.BookAsync(TestSpa.At(14), Ct, customer: customer.Id), Ct);
        Task<DepositRequestOffer> OfferAsync() => spa.GetAsync<DepositRequestOffer>($"/api/appointments/{booked.Id}/deposit/offer", Ct);

        var bill = await OpenDepositBillAsync(spa, register, booked.Id);
        var onOpenBill = await OfferAsync();
        var receipt = await PayCashAsync(spa, bill.Id, 23.70m);
        var paid = await OfferAsync();
        var request = await spa.Client.PostAsJsonAsync($"/api/appointments/{booked.Id}/deposit/request", new { }, TestSpa.Json, Ct);

        Assert.Equal((false, "Für diesen Termin gibt es schon eine Anzahlung."), (onOpenBill.Possible, onOpenBill.Reason));
        Assert.Equal((false, "Für diesen Termin gibt es schon eine Anzahlung."), (paid.Possible, paid.Reason));
        Assert.Equal(HttpStatusCode.Conflict, request.StatusCode);

        // Nach dem Storno steht die Zeile wieder unbezahlt auf der Rechnung; erst ohne sie lässt sich wieder anfordern.
        await spa.PostAsync<ReceiptDto>($"/api/pos/receipts/{receipt.Id}/void", new VoidRequest("Fehler"), Ct);
        var reopened = await OfferAsync();
        var discarded = await spa.Client.DeleteAsync($"/api/pos/bills/{bill.Id}", Ct);
        var again = await OfferAsync();

        Assert.False(reopened.Possible);
        Assert.Equal(HttpStatusCode.NoContent, discarded.StatusCode);
        Assert.True(again.Possible);
    }

    [Fact]
    public async Task Nach_Barzahlung_gibt_es_keine_Erinnerung_und_keine_Freigabe()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await RequireDepositAsync(spa, holdHours: 2);
        var register = await CreateRegisterAsync(spa);
        var open = await BookAsync(spa, TestSpa.At(13), NewEmail());
        var appointmentId = open.Appointment.Id;
        var payUntil = open.Appointment.Deposit!.PayUntil!.Value;
        var depositId = (await spa.GetAsync<DepositStaffDto>($"/api/appointments/{appointmentId}/deposit", Ct)).Id;
        await PayCashAsync(spa, (await OpenDepositBillAsync(spa, register, appointmentId)).Id, 23.70m);
        var scopes = fixture.Factory.Services.GetRequiredService<IServiceScopeFactory>();
        var linksBefore = await AccessLinkCountAsync(spa, appointmentId);

        // Die Erinnerung legt vor der Mail einen neuen Link an; ohne neuen Link ging keine hinaus.
        await RemindUnsecuredBookingHandler.Handle(new RemindUnsecuredBooking(depositId, true, payUntil.AddMinutes(-25)), scopes, Ct);
        var linksAfter = await AccessLinkCountAsync(spa, appointmentId);
        await ReleaseUnpaidDepositHandler.Handle(new ReleaseUnpaidDeposit(depositId, payUntil.AddMinutes(5)), scopes, Ct);
        var queuedAgain = await fixture.Factory.Services.GetRequiredService<UnsecuredBookingRelease>()
            .RunOnceAsync(payUntil.AddMinutes(10), spa.Location.Id, Ct);
        using var client = spa.OnlineClient();
        var guest = await client.GetFromJsonAsync<OnlineAppointment>($"/api/online/bookings/{open.ManageToken}", TestSpa.Json, Ct);
        // Die Online-Anzahlung steht noch auf „ausstehend“; auch die Testzahlung nimmt sie nicht mehr an.
        var testPayment = await client.PostAsJsonAsync($"/api/online/bookings/{open.ManageToken}/deposit/test", new TestPaymentResult(true), TestSpa.Json, Ct);

        Assert.Equal(HttpStatusCode.NotFound, testPayment.StatusCode);
        Assert.Equal(linksBefore, linksAfter);
        Assert.Equal(OnlineAppointmentState.Booked, guest!.State);
        Assert.Equal(0, queuedAgain);
    }

    [Fact]
    public async Task Nach_Barzahlung_wird_keine_Online_Anzahlung_mehr_verlangt()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await RequireDepositAsync(spa);
        var register = await CreateRegisterAsync(spa);
        var open = await BookAsync(spa, TestSpa.At(13), NewEmail());
        var appointmentId = open.Appointment.Id;
        using var client = spa.OnlineClient();
        var aborted = await client.PostAsJsonAsync($"/api/online/bookings/{open.ManageToken}/deposit/test", new TestPaymentResult(false), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.OK, aborted.StatusCode);
        await PayCashAsync(spa, (await OpenDepositBillAsync(spa, register, appointmentId)).Id, 23.70m);

        var guest = await client.GetFromJsonAsync<OnlineAppointment>($"/api/online/bookings/{open.ManageToken}", TestSpa.Json, Ct);
        var retry = await client.PostAsync($"/api/online/bookings/{open.ManageToken}/deposit/retry", null, Ct);
        var staff = await spa.Client.GetAsync($"/api/appointments/{appointmentId}/deposit", Ct);

        Assert.Null(guest!.Deposit);
        Assert.Equal(HttpStatusCode.NotFound, retry.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, staff.StatusCode);

        // Auch die schon verrechnete Anzahlung zählt als bezahlt.
        await spa.SetStatusAsync(appointmentId, AppointmentStatus.CheckedIn, Ct);
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, [appointmentId]), Ct);
        await PayCashAsync(spa, bill.Id, 55.30m);
        var settled = await spa.Client.GetAsync($"/api/appointments/{appointmentId}/deposit", Ct);

        Assert.Equal(HttpStatusCode.NoContent, settled.StatusCode);
    }
}
