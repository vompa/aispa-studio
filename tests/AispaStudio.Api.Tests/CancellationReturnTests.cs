using System.Net;
using System.Text.RegularExpressions;
using AispaStudio.Api.Data;
using AispaStudio.Api.Online;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AispaStudio.Api.Tests;

/// <summary>Die Wahl „Anzahlung zurückgeben“ der Storno-Rückfrage (T-274): was angeboten wird und was der Server dabei selbst prüft.</summary>
public sealed class CancellationReturnTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static DateOnly Week(int weeks) => TestSpa.Monday.AddDays(7 * weeks);

    private async Task<(TestSpa Spa, CashRegisterDto Register)> SpaAsync()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await spa.PostAsync<CashRegisterDto>("/api/pos/registers", new CashRegisterInput(
            spa.Location.Id, $"R-{Guid.NewGuid():N}"[..14], FiscalCountry.AT, "Test-Spa GmbH\nTeststraße 1, 1010 Wien\nATU12345678",
            "Test-Spa GmbH", "AT61 1904 3002 3457 3201", null), Ct);
        return (spa, register);
    }

    // Jeder Termin eine Zeile; mehrere auf einer Rechnung ergeben einen gemischten Anzahlungsbeleg.
    private static async Task<ReceiptDto> PayCashAsync(TestSpa spa, CashRegisterDto register, decimal amount, params AppointmentDto[] appointments)
    {
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, appointments[0].CustomerId, []), Ct);
        foreach (var appointment in appointments)
        {
            await spa.PostAsync<BillDto>($"/api/pos/bills/{bill.Id}/lines",
                new BillLineInput(BillLineKind.Deposit, appointment.Id, null, 1, amount, 0, null, null, null, null, null), Ct);
        }

        return await spa.PostAsync<ReceiptDto>($"/api/pos/bills/{bill.Id}/checkout",
            new CheckoutRequest(null, [new PaymentInput(PaymentMethod.Cash, amount * appointments.Length, null, null)]), Ct);
    }

    private static Task<HttpResponseMessage> ReturnAsync(HttpClient client, Guid appointmentId) =>
        client.PostAsJsonAsync($"/api/appointments/{appointmentId}/deposit-return",
            new DepositReturnRequest("Rechtzeitig abgesagt", AfterTimelyCancellation: true), TestSpa.Json, Ct);

    private static Task<AppointmentDto> CancelAsync(TestSpa spa, Guid appointmentId) =>
        spa.PostAsync<AppointmentDto>($"/api/appointments/{appointmentId}/cancel", new CancelAppointmentRequest("Gast verhindert"), Ct);

    private async Task<T> InSpaAsync<T>(TestSpa spa, Func<AispaDbContext, Task<T>> work)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        return await work(scope.ServiceProvider.GetRequiredService<AispaDbContext>());
    }

    private Task<int> VoidCountAsync(TestSpa spa, Guid receiptId) => InSpaAsync(spa, db => db.Receipts.CountAsync(r => r.VoidsReceiptId == receiptId, Ct));

    [Fact]
    public async Task Rechtzeitig_abgesagt_geht_die_bar_bezahlte_Anzahlung_ueber_den_Storno_Beleg_zurueck()
    {
        var (spa, register) = await SpaAsync();
        var appointment = await spa.BookOkAsync(TestSpa.At(10), Ct, employee: spa.Anna.Id);
        var paid = await PayCashAsync(spa, register, 20m, appointment);

        var offer = await spa.GetAsync<DepositReturnInfo>($"/api/appointments/{appointment.Id}/deposit-return", Ct);
        // Vor der Absage lehnt der Server die Rückgabe aus der Rückfrage ab.
        var early = await ReturnAsync(spa.Client, appointment.Id);
        await CancelAsync(spa, appointment.Id);
        var response = await ReturnAsync(spa.Client, appointment.Id);

        Assert.True(offer is { InTime: true, CanReturn: true, Amount: 20m });
        Assert.Equal(HttpStatusCode.Conflict, early.StatusCode);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var voided = await TestSpa.ReadAsync<ReceiptDto>(response, Ct);
        Assert.Equal(PaymentMethod.Cash, Assert.Single(voided.Payments).Method);
        Assert.Equal(1, await VoidCountAsync(spa, paid.Id));
    }

    [Fact]
    public async Task Verspaetet_abgesagt_gibt_die_Rueckfrage_nichts_zurueck()
    {
        var (spa, register) = await SpaAsync();
        var appointment = await spa.BookOkAsync(TestSpa.At(10), Ct, employee: spa.Anna.Id);
        var paid = await PayCashAsync(spa, register, 20m, appointment);
        await CancelAsync(spa, appointment.Id);
        // Abgesagt erst zum Beginn des Termins.
        await InSpaAsync(spa, db => db.Appointments.Where(a => a.Id == appointment.Id)
            .ExecuteUpdateAsync(a => a.SetProperty(x => x.CancelledAt, x => x.Start), Ct));

        var offer = await spa.GetAsync<DepositReturnInfo>($"/api/appointments/{appointment.Id}/deposit-return", Ct);
        var response = await ReturnAsync(spa.Client, appointment.Id);

        Assert.False(offer.InTime);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(0, await VoidCountAsync(spa, paid.Id));
    }

    [Fact]
    public async Task Ohne_Recht_wird_nichts_angeboten_und_nichts_zurueckgegeben()
    {
        var (spa, register) = await SpaAsync();
        var appointment = await spa.BookOkAsync(TestSpa.At(10), Ct, employee: spa.Anna.Id);
        await spa.PostAsync<SeriesResult>($"/api/appointments/{appointment.Id}/series",
            new SeriesCreate(new SeriesInput(1, Until: Week(1)), [new SeriesPick(TestSpa.At(10, date: Week(1)), spa.Anna.Id)]), Ct);
        var paid = await PayCashAsync(spa, register, 20m, appointment);
        var reception = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Reception, [spa.Location.Id]);

        var summary = await reception.GetFromJsonAsync<PaidDepositSummary>($"/api/appointments/{appointment.Id}/series/following-deposits", TestSpa.Json, Ct);
        await CancelAsync(spa, appointment.Id);
        var response = await ReturnAsync(reception, appointment.Id);

        Assert.Equal((1, 20m), (summary!.Count, summary.Amount));
        Assert.Null(summary.Returnable);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(0, await VoidCountAsync(spa, paid.Id));
    }

    [Fact]
    public async Task Serie_bietet_nur_an_was_einzeln_zurueckgehen_kann()
    {
        var (spa, register) = await SpaAsync();
        var first = await spa.BookOkAsync(TestSpa.At(10), Ct, employee: spa.Anna.Id);
        var series = (await spa.PostAsync<SeriesResult>($"/api/appointments/{first.Id}/series", new SeriesCreate(new SeriesInput(1, Until: Week(3)),
            [.. Enumerable.Range(1, 3).Select(w => new SeriesPick(TestSpa.At(10, date: Week(w)), spa.Anna.Id))]), Ct)).Changed;
        // Der erste allein bezahlt, zwei auf einem Beleg (gemischt), der letzte ohne Anzahlung.
        await PayCashAsync(spa, register, 20m, series[0]);
        await PayCashAsync(spa, register, 15m, series[1], series[2]);

        var summary = await spa.GetAsync<PaidDepositSummary>($"/api/appointments/{series[0].Id}/series/following-deposits", Ct);

        Assert.Equal((3, 50m), (summary.Count, summary.Amount));
        var offered = Assert.Single(summary.Returnable!);
        Assert.Equal((series[0].Id, series[0].Start, 20m, false), (offered.AppointmentId, offered.Start, offered.Amount, offered.Online));
    }

    [Fact]
    public async Task Zwei_gleichzeitige_Rueckgaben_ergeben_einen_Storno_Beleg()
    {
        var (spa, register) = await SpaAsync();
        var appointment = await spa.BookOkAsync(TestSpa.At(10), Ct, employee: spa.Anna.Id);
        var paid = await PayCashAsync(spa, register, 20m, appointment);
        await CancelAsync(spa, appointment.Id);

        var responses = await Task.WhenAll(ReturnAsync(spa.Client, appointment.Id), ReturnAsync(spa.Client, appointment.Id));
        var third = await ReturnAsync(spa.Client, appointment.Id);

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.False(third.IsSuccessStatusCode);
        Assert.Equal(1, await VoidCountAsync(spa, paid.Id));
    }

    private static HttpClient StandaloneClient(TestSpa spa, Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> host)
    {
        var client = host.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { HandleCookies = false });
        client.DefaultRequestHeaders.Add("Cookie", spa.Cookie);
        client.DefaultRequestHeaders.Add("X-Aispa-Spa", spa.TenantId.ToString());
        return client;
    }

    [Fact]
    public async Task Im_Einzelplatz_geht_die_Anzahlung_nach_der_Serienabsage_zurueck()
    {
        var (spa, register) = await SpaAsync();
        var appointment = await spa.BookOkAsync(TestSpa.At(10), Ct, employee: spa.Anna.Id);
        await spa.PostAsync<SeriesResult>($"/api/appointments/{appointment.Id}/series",
            new SeriesCreate(new SeriesInput(1, Until: Week(1)), [new SeriesPick(TestSpa.At(10, date: Week(1)), spa.Anna.Id)]), Ct);
        var paid = await PayCashAsync(spa, register, 20m, appointment);
        await using var host = fixture.Factory.WithWebHostBuilder(b => b.UseSetting("Hosting:Standalone", "true"));
        using var client = StandaloneClient(spa, host);

        var cancelled = await client.PostAsJsonAsync($"/api/appointments/{appointment.Id}/series/cancel-following",
            new CancelAppointmentRequest("Gast verhindert"), TestSpa.Json, Ct);
        var response = await ReturnAsync(client, appointment.Id);
        var restoration = await client.GetFromJsonAsync<AppointmentRestoration>($"/api/appointments/{appointment.Id}/restoration", TestSpa.Json, Ct);

        Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, await VoidCountAsync(spa, paid.Id));
        // „Stornierung zurücknehmen“ weist auf die zurückgegebene Anzahlung hin.
        Assert.True(restoration!.DepositReturned);
    }

    [Fact]
    public async Task Zwei_Anzahlungen_auf_einem_Beleg_werden_nicht_angeboten()
    {
        var (spa, register) = await SpaAsync();
        var first = await spa.BookOkAsync(TestSpa.At(10), Ct, employee: spa.Anna.Id);
        var second = await spa.BookOkAsync(TestSpa.At(14), Ct, employee: spa.Anna.Id);
        await PayCashAsync(spa, register, 20m, first, second);

        var offer = await spa.GetAsync<DepositReturnInfo>($"/api/appointments/{first.Id}/deposit-return", Ct);

        Assert.True(offer.Mixed);
    }

    [Fact]
    public async Task Zurueck_geht_nur_die_angebotene_Anzahlung_und_eine_schon_erledigte_meldet_410()
    {
        var (spa, register) = await SpaAsync();
        var appointment = await spa.BookOkAsync(TestSpa.At(10), Ct, employee: spa.Anna.Id);
        var paid = await PayCashAsync(spa, register, 20m, appointment);
        Task<HttpResponseMessage> Return(Guid receiptId) => spa.Client.PostAsJsonAsync($"/api/appointments/{appointment.Id}/deposit-return",
            new DepositReturnRequest("Kulanz", ReceiptId: receiptId), TestSpa.Json, Ct);

        var other = await Return(Guid.NewGuid());
        var first = await Return(paid.Id);
        var again = await Return(paid.Id);

        Assert.Equal((HttpStatusCode.NotFound, HttpStatusCode.OK, HttpStatusCode.Gone), (other.StatusCode, first.StatusCode, again.StatusCode));
        Assert.Equal(1, await VoidCountAsync(spa, paid.Id));
    }

    [Fact]
    public async Task Es_gilt_die_beim_Buchen_zugesagte_Frist_auch_wenn_der_Standort_sie_danach_verlaengert()
    {
        var (spa, _) = await SpaAsync();
        var rules = new LocationOnlineRules(true, 60, 365, 24, 15, null, false, 0, 0, false, 30);
        await spa.PutAsync<LocationOnlineRules>($"/api/locations/{spa.Location.Id}/online-rules", rules, Ct);
        using var guest = spa.OnlineClient();
        var booking = await guest.PostAsJsonAsync("/api/online/bookings", new OnlineBookingRequest(spa.Location.Id, spa.MassageTreatment.Id, TestSpa.At(10),
            new OnlineContact("Ida", "Anzahl", $"absage-{Guid.NewGuid():N}@example.at", null), null, true, "de", true), TestSpa.Json, Ct);
        var booked = await TestSpa.ReadAsync<OnlineBookingConfirmation>(booking, Ct);
        await guest.PostAsJsonAsync($"/api/online/bookings/{booked.ManageToken}/deposit/test", new TestPaymentResult(true), TestSpa.Json, Ct);
        var id = booked.Appointment.Id;
        for (var i = 0; i < 200 && (await spa.GetAsync<DepositStaffDto>($"/api/appointments/{id}/deposit", Ct)).Status != OnlineDepositStatus.Receipted; i++)
        {
            await Task.Delay(50, Ct);
        }

        // 36 Stunden vor dem Termin: nach den zugesagten 24 Stunden rechtzeitig, nach den heutigen 48 nicht.
        await InSpaAsync(spa, db => db.Appointments.Where(x => x.Id == id).ExecuteUpdateAsync(x => x
            .SetProperty(y => y.Start, DateTimeOffset.UtcNow.AddHours(36)).SetProperty(y => y.End, DateTimeOffset.UtcNow.AddHours(37)), Ct));
        await spa.PutAsync<LocationOnlineRules>($"/api/locations/{spa.Location.Id}/online-rules", rules with { CancellationDeadlineHours = 48 }, Ct);

        var card = await spa.GetAsync<CardRequestOffer>($"/api/appointments/{id}/card-guarantee/offer", Ct);
        var offer = await spa.GetAsync<DepositReturnInfo>($"/api/appointments/{id}/deposit-return", Ct);
        await CancelAsync(spa, id);
        var response = await ReturnAsync(spa.Client, id);

        Assert.True(card.CancellationDeadlineAt > DateTimeOffset.UtcNow);
        Assert.True(offer is { InTime: true, Online: true });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData(24, 72, true)]
    [InlineData(72, 24, false)]
    public async Task Der_Gast_sagt_online_nach_der_beim_Buchen_zugesagten_Frist_ab(int promised, int today, bool inTime)
    {
        var (spa, _) = await SpaAsync();
        var rules = new LocationOnlineRules(true, 60, 365, promised, 15, null, false, 50, 0, false, 30);
        await spa.PutAsync<LocationOnlineRules>($"/api/locations/{spa.Location.Id}/online-rules", rules, Ct);
        using var guest = spa.OnlineClient();
        var booking = await guest.PostAsJsonAsync("/api/online/bookings", new OnlineBookingRequest(spa.Location.Id, spa.MassageTreatment.Id, TestSpa.At(10),
            new OnlineContact("Ida", "Anzahl", $"frist-{Guid.NewGuid():N}@example.at", null), null, true, "de", true), TestSpa.Json, Ct);
        var booked = await TestSpa.ReadAsync<OnlineBookingConfirmation>(booking, Ct);
        await guest.PostAsJsonAsync($"/api/online/bookings/{booked.ManageToken}/deposit/test", new TestPaymentResult(true), TestSpa.Json, Ct);
        var id = booked.Appointment.Id;
        async Task<DepositStaffDto> DepositAsync(OnlineDepositStatus status)
        {
            var deposit = await spa.GetAsync<DepositStaffDto>($"/api/appointments/{id}/deposit", Ct);
            for (var i = 0; i < 200 && deposit.Status != status; i++)
            {
                await Task.Delay(50, Ct);
                deposit = await spa.GetAsync<DepositStaffDto>($"/api/appointments/{id}/deposit", Ct);
            }

            return deposit;
        }

        await DepositAsync(OnlineDepositStatus.Receipted);
        // Der Termin beginnt in 48 Stunden; die Regel des Standorts ist seit der Buchung eine andere.
        await InSpaAsync(spa, db => db.Appointments.Where(x => x.Id == id).ExecuteUpdateAsync(x => x
            .SetProperty(y => y.Start, DateTimeOffset.UtcNow.AddHours(48)).SetProperty(y => y.End, DateTimeOffset.UtcNow.AddHours(49)), Ct));
        await spa.PutAsync<LocationOnlineRules>($"/api/locations/{spa.Location.Id}/online-rules", rules with { CancellationDeadlineHours = today }, Ct);
        // Verlangt das Team nachträglich noch eine Karte, gilt für sie dieselbe zugesagte Frist.
        await spa.PostAsync<CardGuaranteeStaffDto>($"/api/appointments/{id}/card-guarantee/request", new { }, Ct);
        var page = await guest.GetFromJsonAsync<OnlineAppointment>($"/api/online/bookings/{booked.ManageToken}", TestSpa.Json, Ct);
        Assert.Equal(promised, page!.CardGuarantee!.DeadlineHours);

        var cancel = await guest.PostAsync($"/api/online/bookings/{booked.ManageToken}/cancel", null, Ct);

        Assert.Equal(inTime, cancel.IsSuccessStatusCode);
        var expected = inTime ? OnlineDepositStatus.Refunded : OnlineDepositStatus.Receipted;
        Assert.Equal(expected, (await DepositAsync(expected)).Status);
    }

    // Online gebucht mit 30 % Anzahlung, also mit zugesagter Frist; danach gilt am Standort eine andere.
    private static async Task<Guid> BookWithDepositThenChangeDeadlineAsync(TestSpa spa, int promised, int today)
    {
        var rules = new LocationOnlineRules(true, 60, 365, promised, 15, null, false, 50, 0, false, 30);
        await spa.PutAsync<LocationOnlineRules>($"/api/locations/{spa.Location.Id}/online-rules", rules, Ct);
        using var guest = spa.OnlineClient();
        var booking = await guest.PostAsJsonAsync("/api/online/bookings", new OnlineBookingRequest(spa.Location.Id, spa.MassageTreatment.Id, TestSpa.At(10),
            new OnlineContact("Ida", "Anzahl", $"frist-{Guid.NewGuid():N}@example.at", null), null, true, "de", true), TestSpa.Json, Ct);
        var booked = await TestSpa.ReadAsync<OnlineBookingConfirmation>(booking, Ct);
        await spa.PutAsync<LocationOnlineRules>($"/api/locations/{spa.Location.Id}/online-rules", rules with { CancellationDeadlineHours = today }, Ct);
        return booked.Appointment.Id;
    }

    private Task<int> StartsInHoursAsync(TestSpa spa, Guid appointmentId, int hours) => InSpaAsync(spa, db => db.Appointments.Where(a => a.Id == appointmentId)
        .ExecuteUpdateAsync(a => a.SetProperty(x => x.Start, DateTimeOffset.UtcNow.AddHours(hours)).SetProperty(x => x.End, DateTimeOffset.UtcNow.AddHours(hours + 1)), Ct));

    [Fact]
    public async Task Die_Terminbestaetigung_nennt_die_beim_Buchen_zugesagte_Frist()
    {
        var (spa, _) = await SpaAsync();
        var id = await BookWithDepositThenChangeDeadlineAsync(spa, promised: 24, today: 72);

        var pdf = await spa.Client.GetByteArrayAsync($"/api/appointments/{id}/confirmation/pdf", Ct);

        var text = PdfText.Text(pdf).ReplaceLineEndings(" ");
        Assert.Contains("24 Stunden vor dem Termin", text, StringComparison.Ordinal);
        Assert.Contains("28.02.2027 10:00", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Die_Gebuehrenauskunft_zum_Termin_rechnet_mit_der_zugesagten_Frist()
    {
        var (spa, _) = await SpaAsync();
        var id = await BookWithDepositThenChangeDeadlineAsync(spa, promised: 24, today: 72);
        await StartsInHoursAsync(spa, id, 48);

        var answer = await new AnswerKit(fixture).StaffAsync(spa,
            new AssistantQuestion("fällt eine gebühr an", null, Reference: new AssistantReference(id, null, null)), role: StaffRole.Reception, now: DateTimeOffset.UtcNow);

        Assert.StartsWith("Bis 24 Std. vorher kostenlos", answer.Block!.Text, StringComparison.Ordinal);
        Assert.StartsWith("Beim Buchen zugesagte Stornofrist", answer.Block.Source, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Verlauf_und_heutige_Absagen_messen_spaet_an_der_zugesagten_Frist()
    {
        var (spa, _) = await SpaAsync();
        var id = await BookWithDepositThenChangeDeadlineAsync(spa, promised: 24, today: 72);
        await StartsInHoursAsync(spa, id, 48);
        await CancelAsync(spa, id);

        var feed = await spa.GetAsync<ActivityPage>($"/api/locations/{spa.Location.Id}/history?kinds=Cancelled", Ct);
        var today = await new AnswerKit(fixture).AnswerAsync(spa, "wer hat heute abgesagt", now: DateTimeOffset.UtcNow);

        Assert.False(Assert.Single(feed.Items).LateCancellation);
        Assert.DoesNotContain("spät", Assert.Single(today.Items!).Detail, StringComparison.Ordinal);
    }

    private static async Task<OnlineBookingConfirmation> BookOnlineAsync(HttpClient guest, TestSpa spa)
    {
        var booking = await guest.PostAsJsonAsync("/api/online/bookings", new OnlineBookingRequest(spa.Location.Id, spa.MassageTreatment.Id, TestSpa.At(10),
            new OnlineContact("Ida", "Anzahl", $"frist-{Guid.NewGuid():N}@example.at", null), null, true, "de", true), TestSpa.Json, Ct);
        return await TestSpa.ReadAsync<OnlineBookingConfirmation>(booking, Ct);
    }

    private static Task<LocationOnlineRules> RulesAsync(TestSpa spa, int hours, int fee, int deposit) => spa.PutAsync<LocationOnlineRules>(
        $"/api/locations/{spa.Location.Id}/online-rules", new LocationOnlineRules(true, 60, 365, hours, 15, null, false, fee, 0, false, deposit), Ct);

    [Fact]
    public async Task Eine_Notiz_nach_der_Frist_macht_aus_der_rechtzeitigen_Absage_keine_spaete()
    {
        var (spa, _) = await SpaAsync();
        await RulesAsync(spa, 24, fee: 50, deposit: 0);
        using var guest = spa.OnlineClient();
        var booked = await BookOnlineAsync(guest, spa);
        var id = booked.Appointment.Id;
        await guest.PostAsJsonAsync($"/api/online/bookings/{booked.ManageToken}/card/test", new TestCardResult(true), TestSpa.Json, Ct);
        await guest.PostAsync($"/api/online/bookings/{booked.ManageToken}/cancel", null, Ct);
        // Abgesagt vor fünf Tagen, der Termin beginnt in zehn Stunden: damals rechtzeitig, die Frist ist inzwischen vorbei.
        var cancelledAt = DateTimeOffset.UtcNow.AddDays(-5);
        await StartsInHoursAsync(spa, id, 10);
        await InSpaAsync(spa, db => db.Appointments.Where(a => a.Id == id)
            .ExecuteUpdateAsync(a => a.SetProperty(x => x.CancelledAt, cancelledAt).SetProperty(x => x.UpdatedAt, cancelledAt), Ct));

        await spa.PutAsync<AppointmentDto>($"/api/appointments/{id}/note", new AppointmentNoteRequest("Gast hat sich entschuldigt"), Ct);

        var card = await spa.GetAsync<CardGuaranteeStaffDto>($"/api/appointments/{id}/card-guarantee", Ct);
        var thatDay = await new AnswerKit(fixture).AnswerAsync(spa, "wer hat heute abgesagt", now: cancelledAt);
        Assert.False(card.CanCharge);
        Assert.DoesNotContain("spät", Assert.Single(thatDay.Items!).Detail, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(72, 24)]
    [InlineData(24, 72)]
    public async Task Eine_nach_der_Karte_angeforderte_Anzahlung_uebernimmt_die_zugesagte_Frist(int promised, int today)
    {
        var (spa, _) = await SpaAsync();
        await RulesAsync(spa, promised, fee: 50, deposit: 0);
        using var guest = spa.OnlineClient();
        var booked = await BookOnlineAsync(guest, spa);
        var id = booked.Appointment.Id;
        // Hinterlegen abgebrochen, dann ändert der Standort die Frist und das Team verlangt eine Anzahlung.
        await guest.PostAsJsonAsync($"/api/online/bookings/{booked.ManageToken}/card/test", new TestCardResult(false), TestSpa.Json, Ct);
        await RulesAsync(spa, today, fee: 50, deposit: 30);

        await spa.PostAsync<DepositStaffDto>($"/api/appointments/{id}/deposit/request", new { }, Ct);

        var page = await guest.GetFromJsonAsync<OnlineAppointment>($"/api/online/bookings/{booked.ManageToken}", TestSpa.Json, Ct);
        Assert.Equal(promised, (page!.Start - page.CancellableUntil).TotalHours);
    }

    [Fact]
    public async Task Vor_dem_Beleg_online_abgesagt_wird_nach_dem_Beleg_genau_einmal_erstattet()
    {
        var (spa, _) = await SpaAsync();
        await RulesAsync(spa, 24, fee: 0, deposit: 30);
        var email = $"beleg-{Guid.NewGuid():N}@example.at";
        var customer = await spa.PostAsync<CustomerDto>("/api/customers", new CustomerInput("Lea", "Telefon", email, null, null, null), Ct);
        var booked = await TestSpa.ReadAsync<AppointmentDto>(await spa.BookAsync(TestSpa.At(14), Ct, customer: customer.Id), Ct);
        await spa.PostAsync<DepositStaffDto>($"/api/appointments/{booked.Id}/deposit/request", new { }, Ct);
        using var guest = spa.OnlineClient();
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        var online = scope.ServiceProvider.GetRequiredService<OnlineDbContext>();
        var scopes = fixture.Factory.Services.GetRequiredService<IServiceScopeFactory>();
        // Bezahlt, aber der Beleg ist noch nicht da.
        var deposit = await online.Deposits.AsNoTracking().SingleAsync(d => d.AppointmentId == booked.Id, Ct);
        await online.Deposits.Where(d => d.Id == deposit.Id).ExecuteUpdateAsync(u => u.SetProperty(d => d.Status, OnlineDepositStatus.Paid), Ct);
        var mail = await fixture.Mailbox.WaitForAsync(email, m => m.Subject.StartsWith("Anzahlung für Massage", StringComparison.Ordinal), Ct);
        var token = Regex.Match(mail.Text, "#/termin/([A-Za-z0-9_-]+)").Groups[1].Value;
        (await guest.PostAsync($"/api/online/bookings/{token}/cancel", null, Ct)).EnsureSuccessStatusCode();

        await ReceiptOnlineDepositHandler.Handle(new ReceiptOnlineDeposit(deposit.Id), scopes, Ct);
        await ReceiptOnlineDepositHandler.Handle(new ReceiptOnlineDeposit(deposit.Id), scopes, Ct);

        var status = OnlineDepositStatus.Receipted;
        for (var i = 0; i < 200 && status != OnlineDepositStatus.Refunded; i++)
        {
            await Task.Delay(50, Ct);
            status = (await online.Deposits.AsNoTracking().SingleAsync(d => d.Id == deposit.Id, Ct)).Status;
        }

        Assert.Equal(OnlineDepositStatus.Refunded, status);
        var receiptId = (await online.Deposits.AsNoTracking().SingleAsync(d => d.Id == deposit.Id, Ct)).ReceiptId!.Value;
        Assert.Equal(1, await VoidCountAsync(spa, receiptId));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Eine_zurueckgenommene_Absage_nimmt_den_Erstattungswunsch_mit(bool receiptBeforeLateCancel)
    {
        var (spa, _) = await SpaAsync();
        await RulesAsync(spa, 24, fee: 0, deposit: 30);
        using var guest = spa.OnlineClient();
        var booked = await BookOnlineAsync(guest, spa);
        var id = booked.Appointment.Id;
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        var online = scope.ServiceProvider.GetRequiredService<OnlineDbContext>();
        var scopes = fixture.Factory.Services.GetRequiredService<IServiceScopeFactory>();
        // Bezahlt, der Beleg fehlt noch; der Gast sagt rechtzeitig ab, dann nimmt das Team die Absage zurück.
        var deposit = await online.Deposits.AsNoTracking().SingleAsync(d => d.AppointmentId == id, Ct);
        await online.Deposits.Where(d => d.Id == deposit.Id).ExecuteUpdateAsync(u => u.SetProperty(d => d.Status, OnlineDepositStatus.Paid), Ct);
        (await guest.PostAsync($"/api/online/bookings/{booked.ManageToken}/cancel", null, Ct)).EnsureSuccessStatusCode();
        await spa.PostAsync<AppointmentDto>($"/api/appointments/{id}/restore", new RestoreAppointmentRequest(), Ct);
        Task ReceiptAsync() => ReceiptOnlineDepositHandler.Handle(new ReceiptOnlineDeposit(deposit.Id), scopes, Ct);
        if (receiptBeforeLateCancel)
        {
            await ReceiptAsync();
        }

        await StartsInHoursAsync(spa, id, 10);
        await CancelAsync(spa, id);
        await ReceiptAsync();

        // Die Erstattung liefe über die Queue; sie darf gar nicht erst angestoßen werden.
        var current = await online.Deposits.AsNoTracking().SingleAsync(d => d.Id == deposit.Id, Ct);
        for (var i = 0; i < 60 && current.Status == OnlineDepositStatus.Receipted; i++)
        {
            await Task.Delay(50, Ct);
            current = await online.Deposits.AsNoTracking().SingleAsync(d => d.Id == deposit.Id, Ct);
        }

        Assert.Equal(OnlineDepositStatus.Receipted, current.Status);
        Assert.Equal(0, await VoidCountAsync(spa, current.ReceiptId!.Value));
    }

    [Theory]
    [InlineData(OnlineDepositStatus.Paid, OnlineDepositStatus.Receipted, OnlineDepositStatus.Refunded)]
    [InlineData(OnlineDepositStatus.Pending, OnlineDepositStatus.Paid, OnlineDepositStatus.Paid)]
    public async Task Die_Erstattung_nach_der_Absage_liest_den_Stand_der_Anzahlung_frisch(
        OnlineDepositStatus loaded, OnlineDepositStatus actual, OnlineDepositStatus expected)
    {
        var (spa, _) = await SpaAsync();
        await RulesAsync(spa, 24, fee: 0, deposit: 30);
        using var guest = spa.OnlineClient();
        var booked = await BookOnlineAsync(guest, spa);
        await guest.PostAsJsonAsync($"/api/online/bookings/{booked.ManageToken}/deposit/test", new TestPaymentResult(true), TestSpa.Json, Ct);
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        var online = scope.ServiceProvider.GetRequiredService<OnlineDbContext>();
        var mine = online.Deposits.Where(d => d.AppointmentId == booked.Appointment.Id);
        async Task<OnlineDepositStatus> StatusAsync(OnlineDepositStatus wanted)
        {
            var status = await mine.Select(d => d.Status).SingleAsync(Ct);
            for (var i = 0; i < 200 && status != wanted; i++)
            {
                await Task.Delay(50, Ct);
                status = await mine.Select(d => d.Status).SingleAsync(Ct);
            }

            return status;
        }

        await StatusAsync(OnlineDepositStatus.Receipted);
        // Im selben Kontext schon geladen, danach hat eine andere Stelle den Stand geändert.
        await mine.ExecuteUpdateAsync(u => u.SetProperty(d => d.Status, loaded), Ct);
        _ = await mine.SingleAsync(Ct);
        await mine.ExecuteUpdateAsync(u => u.SetProperty(d => d.Status, actual), Ct);

        await scope.ServiceProvider.GetRequiredService<Deposits>().RefundAfterCancellationAsync(booked.Appointment.Id, Ct);

        Assert.Equal(expected, await StatusAsync(expected));
    }
}
