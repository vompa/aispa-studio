using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using AispaStudio.Api.Online;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AispaStudio.Api.Tests;

/// <summary>Nach einer Anzahlung an der Kassa (T-266, T-267, T-270) und die Kurzfrist-Angabe beim Buchen (T-272).</summary>
public sealed class DepositClosingTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string NewEmail() => $"schluss-{Guid.NewGuid():N}@example.at";

    /// <summary>Der nächste Montag in frühestens zwei Tagen: Bei 336 Stunden Stornofrist ist sie dafür schon abgelaufen.</summary>
    private static DateTimeOffset Soon(int hour)
    {
        var date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(2);
        while (date.DayOfWeek != DayOfWeek.Monday)
        {
            date = date.AddDays(1);
        }

        return TestSpa.At(hour, date: date);
    }

    private static Task<LocationOnlineRules> RulesAsync(TestSpa spa, int deadlineHours, int noShowFee, int depositPercent) =>
        spa.PutAsync<LocationOnlineRules>($"/api/locations/{spa.Location.Id}/online-rules",
            new LocationOnlineRules(true, 60, 365, deadlineHours, 15, null, false, noShowFee, 0, false, depositPercent), Ct);

    private static Task<CashRegisterDto> CreateRegisterAsync(TestSpa spa) =>
        spa.PostAsync<CashRegisterDto>("/api/pos/registers", new CashRegisterInput(
            spa.Location.Id, $"S-{Guid.NewGuid():N}"[..14], FiscalCountry.AT, "Test-Spa GmbH\nTeststraße 1, 1010 Wien\nATU12345678",
            "Test-Spa GmbH", "AT61 1904 3002 3457 3201", null), Ct);

    private static OnlineBookingRequest Request(TestSpa spa, DateTimeOffset start, string email, bool? shownDeadlinePassed = null) =>
        new(spa.Location.Id, spa.MassageTreatment.Id, start, new OnlineContact("Kira", "Kassa", email, null), null, true, "de", true,
            ShownDeadlinePassed: shownDeadlinePassed);

    private static async Task<OnlineBookingConfirmation> BookAsync(TestSpa spa, DateTimeOffset start, string email)
    {
        using var client = spa.OnlineClient();
        var response = await client.PostAsJsonAsync("/api/online/bookings", Request(spa, start, email), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await TestSpa.ReadAsync<OnlineBookingConfirmation>(response, Ct);
    }

    private static async Task<(BillDto Bill, ReceiptDto Receipt)> PayDepositCashAsync(TestSpa spa, CashRegisterDto register, Guid appointmentId)
    {
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, []), Ct);
        await spa.PostAsync<BillDto>($"/api/pos/bills/{bill.Id}/lines",
            new BillLineInput(BillLineKind.Deposit, appointmentId, null, 1, 20m, 0, null, null, null, null, null), Ct);
        var receipt = await spa.PostAsync<ReceiptDto>($"/api/pos/bills/{bill.Id}/checkout",
            new CheckoutRequest(null, [new PaymentInput(PaymentMethod.Cash, 20m, null, null)]), Ct);
        return (bill, receipt);
    }

    private async Task<DepositOrder> OrderAsync(TestSpa spa, Guid appointmentId, Func<DepositOrder, bool> done)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        while (true)
        {
            await using var scope = fixture.Factory.Services.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
            var order = await scope.ServiceProvider.GetRequiredService<OnlineDbContext>().Deposits.AsNoTracking()
                .SingleAsync(d => d.AppointmentId == appointmentId, Ct);
            if (done(order))
            {
                return order;
            }

            await Task.Delay(50, timeout.Token);
        }
    }

    [Fact]
    public async Task Nach_Barzahlung_sieht_der_Gast_keine_Zahlungsseite_und_eine_spaete_Zahlung_bleibt_sichtbar()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await RulesAsync(spa, 24, 0, 30);
        var register = await CreateRegisterAsync(spa);
        var booked = await BookAsync(spa, TestSpa.At(13), NewEmail());
        var id = booked.Appointment.Id;
        await InSpaAsync(spa, s => s.GetRequiredService<OnlineDbContext>().Deposits.Where(d => d.AppointmentId == id)
            .ExecuteUpdateAsync(u => u.SetProperty(d => d.PaymentUrl, "https://pay.example/alt"), Ct));
        var open = await OrderAsync(spa, id, _ => true);

        await PayDepositCashAsync(spa, register, id);
        var closed = await OrderAsync(spa, id, d => d.PaymentUrl is null);

        Assert.Equal(open.ProviderReference, closed.ProviderReference);
        using var client = spa.OnlineClient();
        Assert.Null((await client.GetFromJsonAsync<OnlineAppointment>($"/api/online/bookings/{booked.ManageToken}", TestSpa.Json, Ct))!.Deposit);
        Assert.Equal(HttpStatusCode.NoContent, (await spa.Client.GetAsync($"/api/appointments/{id}/deposit", Ct)).StatusCode);

        // Wettlauf: Die Zahlung kommt trotzdem an.
        await ConfirmAsync(spa, closed);
        await OrderAsync(spa, id, d => d.Error is not null);
        var staff = await spa.GetAsync<DepositStaffDto>($"/api/appointments/{id}/deposit", Ct);
        Assert.Equal((OnlineDepositStatus.Paid, null), (staff.Status, staff.ReceiptId));
        Assert.Contains("schon eine Anzahlung", staff.Error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task War_die_Frist_waehrend_der_Barzahlung_faellig_gibt_nach_dem_Storno_kein_Lauf_den_Termin_frei()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await spa.PutAsync<LocationOnlineRules>($"/api/locations/{spa.Location.Id}/online-rules",
            new LocationOnlineRules(true, 60, 365, 24, 15, null, false, 0, 2, false, 30), Ct);
        var register = await CreateRegisterAsync(spa);
        var id = (await BookAsync(spa, TestSpa.At(13), NewEmail())).Appointment.Id;
        var due = (await OrderAsync(spa, id, _ => true)).ReleaseAt!.Value.AddMinutes(1);
        var (_, receipt) = await PayDepositCashAsync(spa, register, id);
        var release = fixture.Factory.Services.GetRequiredService<UnsecuredBookingRelease>();
        await release.RunOnceAsync(due, spa.Location.Id, Ct);
        await OrderAsync(spa, id, d => d.ReleaseAt is null);

        await spa.PostAsync<ReceiptDto>($"/api/pos/receipts/{receipt.Id}/void", new VoidRequest("Fehler"), Ct);
        // Läuft das Beenden der Sitzung erst nach dem Storno, ändert es nichts mehr.
        await CloseOnlineDepositHandler.Handle(new CloseOnlineDeposit(receipt.Id),
            fixture.Factory.Services.GetRequiredService<IServiceScopeFactory>(), Ct);

        Assert.Equal(0, await release.RunOnceAsync(due.AddHours(3), spa.Location.Id, Ct));
        Assert.Equal(OnlineDepositStatus.Pending, (await OrderAsync(spa, id, _ => true)).Status);
    }

    [Theory]
    [InlineData(PaymentSessionState.Closed)]
    [InlineData(PaymentSessionState.Paid)]
    public async Task Nach_dem_Storno_entsteht_eine_neue_Zahlungsseite_ausser_die_alte_ist_bezahlt(PaymentSessionState oldSession)
    {
        var provider = new SessionProvider { OldSession = PaymentSessionState.Closed };
        await using var host = fixture.Factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<IOnlinePaymentProvider>(provider)));
        var scopes = host.Services.GetRequiredService<IServiceScopeFactory>();
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        // Mit Zahlungsfrist: Sie gilt nach dem Storno unverändert weiter.
        await spa.PutAsync<LocationOnlineRules>($"/api/locations/{spa.Location.Id}/online-rules",
            new LocationOnlineRules(true, 60, 365, 24, 15, null, false, 0, 2, false, 30), Ct);
        var register = await CreateRegisterAsync(spa);
        var id = (await BookAsync(spa, TestSpa.At(13), NewEmail())).Appointment.Id;
        await InSpaAsync(spa, s => s.GetRequiredService<OnlineDbContext>().Deposits.Where(d => d.AppointmentId == id)
            .ExecuteUpdateAsync(u => u.SetProperty(d => d.Provider, SessionProvider.ProviderName).SetProperty(d => d.PaymentUrl, "https://pay.example/alt"), Ct));
        var open = await OrderAsync(spa, id, _ => true);
        var (_, receipt) = await PayDepositCashAsync(spa, register, id);
        await OrderAsync(spa, id, d => d.PaymentUrl is null);
        // Der Host mit diesem Anbieter beendet die Sitzung der Barzahlung.
        await CloseOnlineDepositHandler.Handle(new CloseOnlineDeposit(receipt.Id), scopes, Ct);
        Assert.Contains(open.ProviderReference!, provider.Expired);
        provider.OldSession = oldSession;
        await spa.PostAsync<ReceiptDto>($"/api/pos/receipts/{receipt.Id}/void", new VoidRequest("Fehler"), Ct);
        var voided = await OrderAsync(spa, id, _ => true);
        Assert.Equal((OnlineDepositStatus.Pending, open.ReleaseAt, open.ProviderReference), (voided.Status, voided.ReleaseAt, voided.ProviderReference));

        await RenewOnlineDepositHandler.Handle(new RenewOnlineDeposit(voided.Id), scopes, Ct);

        if (oldSession == PaymentSessionState.Paid)
        {
            // Erst wenn der Beleg-Handler fertig ist, setzt der Wettlauf unten den Auftrag zurück.
            var paid = await OrderAsync(spa, id, d => d.PaidAt is not null && (d.ReceiptId is not null || d.Error is not null));
            Assert.Equal((open.ProviderReference, open.Attempts), (paid.ProviderReference, paid.Attempts));
        }
        else
        {
            // Die Queue legt die neue Seite an; der Host ohne diesen Anbieter meldet dabei „abgebrochen“.
            var renewed = await OrderAsync(spa, id, d => d.PaymentUrl is not null || d.Error is not null);
            Assert.Equal(open.Attempts + 1, renewed.Attempts);
            Assert.NotEqual(open.ProviderReference, renewed.ProviderReference);
        }

        // Meldet der Anbieter die Zahlung, während die Sitzung beendet wird, wird der bezahlte Auftrag nie wieder offen.
        await InSpaAsync(spa, s => s.GetRequiredService<OnlineDbContext>().Deposits.Where(d => d.Id == voided.Id)
            .ExecuteUpdateAsync(u => u.SetProperty(d => d.Status, OnlineDepositStatus.Pending).SetProperty(d => d.PaidAt, (DateTimeOffset?)null)
                .SetProperty(d => d.PaymentUrl, (string?)null).SetProperty(d => d.ProviderReference, "wettlauf"), Ct));
        var racing = await OrderAsync(spa, id, _ => true);
        provider.OldSession = PaymentSessionState.Closed;
        provider.OnExpire = () => ConfirmAsync(spa, racing);
        await RenewOnlineDepositHandler.Handle(new RenewOnlineDeposit(voided.Id), scopes, Ct);
        var after = await OrderAsync(spa, id, _ => true);
        Assert.True(after is { PaidAt: not null, Status: OnlineDepositStatus.Paid or OnlineDepositStatus.Receipted });
        Assert.Equal(("wettlauf", racing.Attempts), (after.ProviderReference, after.Attempts));
    }

    [Fact]
    public async Task Nach_Kassa_Anzahlung_kein_Kartenlink_und_keine_spaete_Absage_gegen_Gebuehr()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await RulesAsync(spa, 336, 50, 0);
        var register = await CreateRegisterAsync(spa);
        var email = NewEmail();
        var customer = await spa.PostAsync<CustomerDto>("/api/customers", new CustomerInput("Nora", "Karte", email, null, null, null), Ct);
        var desk = await TestSpa.ReadAsync<AppointmentDto>(await spa.BookAsync(Soon(10), Ct, customer: customer.Id), Ct);

        await spa.PostAsync<CardGuaranteeStaffDto>($"/api/appointments/{desk.Id}/card-guarantee/request", new { }, Ct);
        var mail = await fixture.Mailbox.WaitForAsync(email, m => m.Subject.StartsWith("Bitte Karte hinterlegen", StringComparison.Ordinal), Ct);
        Assert.Contains("Die Frist für eine kostenlose Absage ist für diesen Termin schon abgelaufen.", mail.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("Stunden vorher", mail.Text, StringComparison.Ordinal);

        var booked = await BookAsync(spa, Soon(13), NewEmail());
        using var client = spa.OnlineClient();
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync($"/api/online/bookings/{booked.ManageToken}/card/test", new TestCardResult(true), TestSpa.Json, Ct)).StatusCode);
        Assert.True((await client.GetFromJsonAsync<OnlineAppointment>($"/api/online/bookings/{booked.ManageToken}", TestSpa.Json, Ct))!.CanCancelLate);

        await PayDepositCashAsync(spa, register, booked.Appointment.Id);
        await PayDepositCashAsync(spa, register, desk.Id);

        var guest = await client.GetFromJsonAsync<OnlineAppointment>($"/api/online/bookings/{booked.ManageToken}", TestSpa.Json, Ct);
        Assert.Equal((false, true), (guest!.CanCancelLate, guest.DepositPaidAtSpa));
        var cancel = await client.PostAsync($"/api/online/bookings/{booked.ManageToken}/cancel?acceptFee=true", null, Ct);
        Assert.Equal(HttpStatusCode.Conflict, cancel.StatusCode);
        var again = await spa.Client.PostAsJsonAsync($"/api/appointments/{desk.Id}/card-guarantee/request", new { }, TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }

    private async Task InSpaAsync(TestSpa spa, Func<IServiceProvider, Task> work)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        await work(scope.ServiceProvider);
    }

    private Task ConfirmAsync(TestSpa spa, DepositOrder order) =>
        InSpaAsync(spa, s => s.GetRequiredService<Deposits>().ConfirmPaymentAsync(order.Id, order.ProviderReference!, Ct));

    /// <summary>Ein Anbieter außerhalb des Testbetriebs, dessen alte Sitzung den vorgegebenen Stand meldet.</summary>
    private sealed class SessionProvider : IOnlinePaymentProvider
    {
        public const string ProviderName = "Sitzung";

        public PaymentSessionState OldSession { get; set; }

        public Func<Task>? OnExpire { get; set; }

        public ConcurrentQueue<string> Expired { get; } = new();

        public string Name => ProviderName;

        public bool IsTest => false;

        public Task<PaymentSession> StartAsync(PaymentStart payment, CancellationToken ct) =>
            Task.FromResult(new PaymentSession($"neu-{payment.OrderId:N}-{payment.Attempt}", "https://pay.example/neu"));

        public async Task<PaymentSessionState> ExpireAsync(PaymentExpiry expiry, CancellationToken ct)
        {
            Expired.Enqueue(expiry.SessionReference);
            if (OnExpire is { } during)
            {
                await during();
            }

            return OldSession;
        }

        public Task<PaymentSession> StartCardSetupAsync(CardSetupStart setup, CancellationToken ct) => throw new NotSupportedException();

        public Task<CardChargeResult> ChargeSavedCardAsync(SavedCardCharge charge, CancellationToken ct) => throw new NotSupportedException();

        public Task RemoveSavedCardAsync(SavedCardRemoval removal, CancellationToken ct) => Task.CompletedTask;

        public Task<RefundResult> RefundAsync(PaymentRefund refund, CancellationToken ct) => throw new NotSupportedException();

        public WebhookOutcome ReadWebhook(ReadOnlySpan<byte> body, Microsoft.AspNetCore.Http.IHeaderDictionary headers) => new WebhookOutcome.Invalid("Test");
    }

    /// <summary>Spielt Stripe: merkt sich die Aufrufe und antwortet je Sitzung mit dem vorgegebenen Status.</summary>
    private sealed class ExpiringStripe : HttpMessageHandler
    {
        public ConcurrentQueue<string> Calls { get; } = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath;
            Calls.Enqueue($"{request.Method} {path}");
            if (request.Method == HttpMethod.Get)
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(new { status = "complete", payment_status = "paid" }),
                });
            }

            return Task.FromResult(new HttpResponseMessage(path.Contains("cs_done", StringComparison.Ordinal) ? HttpStatusCode.BadRequest
                : path.Contains("cs_down", StringComparison.Ordinal) ? HttpStatusCode.InternalServerError : HttpStatusCode.OK));
        }
    }

    [Fact]
    public async Task Stripe_beendet_die_Sitzung_und_eine_abgeschlossene_ist_kein_Fehler()
    {
        var stripe = new ExpiringStripe();
        await using var host = fixture.Factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("OnlineVouchers:PaymentProvider", "Stripe");
            b.UseSetting("OnlineVouchers:Stripe:SecretKey", "sk_test_aispa");
            b.UseSetting("OnlineVouchers:Stripe:WebhookSecret", "whsec_test_aispa");
            b.ConfigureTestServices(s => s.AddHttpClient(StripePaymentProvider.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => stripe));
        });
        var provider = host.Services.GetServices<IOnlinePaymentProvider>().Single(p => p.Name == StripePaymentProvider.ProviderName);

        Assert.Equal(PaymentSessionState.Closed, await provider.ExpireAsync(new PaymentExpiry(Guid.NewGuid(), "cs_open"), Ct));
        Assert.Equal(PaymentSessionState.Paid, await provider.ExpireAsync(new PaymentExpiry(Guid.NewGuid(), "cs_done"), Ct));
        await Assert.ThrowsAsync<HttpRequestException>(() => provider.ExpireAsync(new PaymentExpiry(Guid.NewGuid(), "cs_down"), Ct));

        Assert.Contains("POST /v1/checkout/sessions/cs_open/expire", stripe.Calls);
    }

    [Fact]
    public async Task Im_Einzelplatz_gibt_es_die_Anzahlung_an_der_Kassa()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var desk = await spa.BookOkAsync(TestSpa.At(10), Ct);
        await using var host = fixture.Factory.WithWebHostBuilder(b => b.UseSetting("Hosting:Standalone", "true"));
        using var client = host.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { HandleCookies = false });
        client.DefaultRequestHeaders.Add("Cookie", spa.Cookie);
        client.DefaultRequestHeaders.Add("X-Aispa-Spa", spa.TenantId.ToString());

        var response = await client.GetAsync($"/api/appointments/{desk.Id}/deposit/register", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Veraltete_Kurzfrist_Angabe_beim_Buchen_verlangt_neue_Zustimmung()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await RulesAsync(spa, 336, 0, 30);
        await CreateRegisterAsync(spa);
        using var client = spa.OnlineClient();

        var stale = await client.PostAsJsonAsync("/api/online/bookings", Request(spa, Soon(10), NewEmail(), shownDeadlinePassed: false), TestSpa.Json, Ct);
        var current = await client.PostAsJsonAsync("/api/online/bookings", Request(spa, Soon(10), NewEmail(), shownDeadlinePassed: true), TestSpa.Json, Ct);

        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Contains(OnlineBookingProblems.DeadlineChanged, await stale.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Created, current.StatusCode);
    }
}
