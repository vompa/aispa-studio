using System.Net;
using AispaStudio.Api.Data;
using AispaStudio.Api.Mail;
using AispaStudio.Api.MailIntake;
using AispaStudio.Api.Online;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AispaStudio.Api.Tests;

/// <summary>Online-Buchung des Gasts ohne Versandweg (T-467): Sie kündigt keine Mail an, die nie kommt, und storniert nichts, wovon der Gast nichts wusste.</summary>
public sealed partial class GuestNoticeRouteTests
{
    [Fact]
    public async Task Online_Buchung_ohne_Versandweg_verspricht_keine_Mail_und_das_Verschieben_liefert_den_neuen_Link()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await using var host = WithoutRoute();
        using var client = OnlineClient(host, spa);

        var location = Assert.Single((await client.GetFromJsonAsync<List<OnlineLocation>>("/api/online/locations", TestSpa.Json, Ct))!);
        var booked = await BookOnlineAsync(client, spa);
        using var moveResponse = await client.PostAsJsonAsync($"/api/online/bookings/{booked.ManageToken}/move", new OnlineMoveRequest(TestSpa.At(15)), TestSpa.Json, Ct);
        var moved = await TestSpa.ReadAsync<OnlineAppointment>(moveResponse, Ct);
        var byNewLink = await client.GetFromJsonAsync<OnlineAppointment>($"/api/online/bookings/{moved.ManageToken}", TestSpa.Json, Ct);
        using var cancelResponse = await client.PostAsync($"/api/online/bookings/{moved.ManageToken}/cancel", null, Ct);
        var cancelled = await TestSpa.ReadAsync<OnlineAppointment>(cancelResponse, Ct);

        Assert.False(location.MailAvailable);
        Assert.Equal((false, false, false), (booked.MailSent, moved.MailSent, cancelled.MailSent));
        Assert.NotEqual(booked.ManageToken, moved.ManageToken);
        Assert.Equal(TestSpa.At(15), byNewLink!.Start);
        Assert.Equal(OnlineAppointmentState.Cancelled, cancelled.State);
        AssertNoMailQueued();
    }

    [Fact]
    public async Task Anmeldecode_wird_ohne_Versandweg_abgelehnt_und_geht_beim_einzigen_Spa_ueber_dessen_Postfach()
    {
        // Eigene Datenbank, damit es auf dem Server nur dieses Spa gibt.
        var connection = await fixture.CreateDatabaseAsync(Ct);
        await using var withoutRoute = WithoutRoute();
        await using var host = withoutRoute.WithWebHostBuilder(b => b.UseSetting("ConnectionStrings:aispadb", connection));
        var tenant = new Tenant { Name = "Einziges Spa", Country = "AT", CreatedAt = DateTimeOffset.UtcNow };
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
        db.Tenants.Add(tenant);
        await db.SaveChangesAsync(Ct);
        var email = $"code-{Guid.NewGuid():N}@example.at";
        using var client = host.CreateClient();

        using var refused = await client.PostAsJsonAsync("/api/online/auth/code", new SignInCodeRequest(email, "de"), TestSpa.Json, Ct);

        await AssertCodeRefusedAsync(refused, host, email);

        await AddSendingMailboxAsync(host.Services, tenant.Id);
        using var accepted = await client.PostAsJsonAsync("/api/online/auth/code", new SignInCodeRequest(email, "de"), TestSpa.Json, Ct);

        Assert.Equal(HttpStatusCode.Accepted, accepted.StatusCode);
        var sent = Assert.Single(_published.OfType<SendSpaMail>());
        Assert.Equal((tenant.Id, email), (sent.TenantId, sent.Mail.To));
    }

    [Fact]
    public async Task Anmeldecode_geht_bei_mehreren_Spas_nie_ueber_das_Postfach_eines_Spas()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await TestUsers.RegisterAsync(fixture, Ct);
        await AddSendingMailboxAsync(spa);
        var email = $"code-{Guid.NewGuid():N}@example.at";
        await using var host = WithoutRoute();
        using var client = OnlineClient(host, spa);

        using var refused = await client.PostAsJsonAsync("/api/online/auth/code", new SignInCodeRequest(email, "de"), TestSpa.Json, Ct);

        await AssertCodeRefusedAsync(refused, host, email);
    }

    [Fact]
    public async Task Warteliste_und_Gutscheinkauf_lehnen_ohne_Versandweg_ab_und_ein_bestehender_Eintrag_bekommt_kein_Angebot_gezaehlt()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        // Das Postfach eines anderen Spas ist kein Versandweg für dieses.
        await AddSendingMailboxAsync(await TestSpa.CreateAsync(fixture, Ct));
        await CreateRegisterAsync(spa);
        var contact = new OnlineContact("Wanda", "Warte", $"warteliste-{Guid.NewGuid():N}@example.at", null);
        var wish = new WaitlistRequest(spa.Location.Id, spa.MassageTreatment.Id, TestSpa.Monday, TestSpa.Monday, DayPart.Any, contact, true, "de");
        using (var online = spa.OnlineClient())
        {
            using var joined = await online.PostAsJsonAsync("/api/online/waitlist", wish, TestSpa.Json, Ct);
            Assert.Equal(HttpStatusCode.Created, joined.StatusCode);
        }

        await using var host = WithoutRoute();
        using var client = OnlineClient(host, spa);
        var late = wish with { Contact = contact with { Email = $"spaet-{Guid.NewGuid():N}@example.at" } };
        using var refused = await client.PostAsJsonAsync("/api/online/waitlist", late, TestSpa.Json, Ct);
        var offer = await client.GetFromJsonAsync<OnlineVoucherOffer>($"/api/online/locations/{spa.Location.Id}/vouchers", TestSpa.Json, Ct);
        await CheckWaitlistHandler.Handle(new CheckWaitlist(spa.Location.Id, spa.MassageTreatment.Id, Guid.NewGuid(), Guid.NewGuid(), TestSpa.At(10), AppointmentStatus.Cancelled),
            host.Services.GetRequiredService<IServiceScopeFactory>(), Ct);

        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Contains(OnlineBookingProblems.MailUnavailable, await refused.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
        Assert.False(offer!.Available);
        Assert.Contains("keine E-Mails", offer.Reason, StringComparison.Ordinal);
        var entry = Assert.Single(await spa.GetAsync<List<WaitlistStaffEntry>>($"/api/locations/{spa.Location.Id}/waitlist", Ct));
        Assert.Equal((0, null), (entry.OfferCount, entry.LastOfferedAt));
        AssertNoMailQueued();
    }

    [Fact]
    public async Task Faellt_der_Versandweg_nach_der_Bestellung_weg_wird_der_Gutschein_ausgestellt_aber_nicht_als_verschickt_vermerkt()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await CreateRegisterAsync(spa);
        using var online = spa.OnlineClient();
        using var ordered = await online.PostAsJsonAsync("/api/online/vouchers/orders", new VoucherOrderRequest(spa.Location.Id, VoucherKind.MultiPurpose, 50m, null,
            new OnlineContact("Gerda", "Schenk", $"gutschein-{Guid.NewGuid():N}@example.at", null), null, null, true, "de"), TestSpa.Json, Ct);
        var order = await TestSpa.ReadAsync<VoucherOrderStarted>(ordered, Ct);

        await using var host = WithoutRoute();
        using var client = OnlineClient(host, spa);
        using var paid = await client.PostAsJsonAsync($"/api/online/vouchers/orders/{order.Token}/test-payment", new TestPaymentResult(true), TestSpa.Json, Ct);
        await IssueOnlineVoucherHandler.Handle(Assert.Single(_published.OfType<IssueOnlineVoucher>()), host.Services.GetRequiredService<IServiceScopeFactory>(), Ct);

        var issued = await client.GetFromJsonAsync<VoucherOrderDto>($"/api/online/vouchers/orders/{order.Token}", TestSpa.Json, Ct);
        Assert.Equal(VoucherOrderStatus.Issued, issued!.Status);
        Assert.NotNull(issued.Code);
        AssertNoMailQueued();
        await using var scope = ScopeOf(spa);
        Assert.False(await scope.ServiceProvider.GetRequiredService<AispaDbContext>().SentDocuments.AnyAsync(Ct));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Ohne_Versandweg_bleibt_ein_ungesicherter_Termin_nach_der_Frist_gebucht_und_der_Kalender_meldet_ihn(bool deposit)
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        // Das Postfach eines anderen Spas ist kein Versandweg für dieses.
        await AddSendingMailboxAsync(await TestSpa.CreateAsync(fixture, Ct));
        await CreateRegisterAsync(spa);
        await spa.PutAsync<LocationOnlineRules>($"/api/locations/{spa.Location.Id}/online-rules",
            new LocationOnlineRules(true, 60, 365, 24, 15, null, false, deposit ? 0 : 50, 2, false, deposit ? 30 : 0), Ct);
        await using var host = WithoutRoute();
        using var client = OnlineClient(host, spa);
        var appointment = (await BookOnlineAsync(client, spa)).Appointment;
        var until = (deposit ? appointment.Deposit!.PayUntil : appointment.CardGuarantee!.HoldUntil)!.Value;
        var release = host.Services.GetRequiredService<UnsecuredBookingRelease>();
        var scopes = host.Services.GetRequiredService<IServiceScopeFactory>();
        await using var scope = ScopeOf(spa);
        var online = scope.ServiceProvider.GetRequiredService<OnlineDbContext>();

        Assert.Equal(0, await release.RemindOnceAsync(until.AddMinutes(-25), spa.Location.Id, Ct));
        Assert.Equal(0, await release.RunOnceAsync(until.AddMinutes(5), spa.Location.Id, Ct));
        // Auch eine schon eingereihte Freigabe storniert nichts mehr, wenn der Versandweg inzwischen fehlt.
        DateTimeOffset? remindedAt;
        if (deposit)
        {
            var order = await online.Deposits.AsNoTracking().SingleAsync(d => d.AppointmentId == appointment.Id, Ct);
            remindedAt = order.ReminderSentAt;
            await ReleaseUnpaidDepositHandler.Handle(new ReleaseUnpaidDeposit(order.Id, until.AddMinutes(5)), scopes, Ct);
        }
        else
        {
            var guarantee = await online.CardGuarantees.AsNoTracking().SingleAsync(g => g.AppointmentId == appointment.Id, Ct);
            remindedAt = guarantee.ReminderSentAt;
            await ReleaseUnsecuredBookingHandler.Handle(new ReleaseUnsecuredBooking(guarantee.Id, until.AddMinutes(5)), scopes, Ct);
        }

        Assert.Null(remindedAt);
        Assert.Equal(AppointmentStatus.Booked, (await spa.GetAsync<AppointmentDto>($"/api/appointments/{appointment.Id}", Ct)).Status);
        AssertNoMailQueued();

        // Die Frist ist jetzt wirklich vorbei: Der Kalender nennt den Termin an jedem Tag, mit Versandweg nicht.
        var over = DateTimeOffset.UtcNow.AddMinutes(-5);
        await online.CardGuarantees.Where(g => g.AppointmentId == appointment.Id).ExecuteUpdateAsync(u => u.SetProperty(g => g.ReleaseAt, over), Ct);
        await online.Deposits.Where(d => d.AppointmentId == appointment.Id).ExecuteUpdateAsync(u => u.SetProperty(d => d.ReleaseAt, over), Ct);
        using var staff = host.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        staff.DefaultRequestHeaders.Add("Cookie", spa.Cookie);
        var path = $"/api/locations/{spa.Location.Id}/calendar?date={Day:yyyy-MM-dd}";

        var due = Assert.Single((await staff.GetFromJsonAsync<CalendarDay>(path, TestSpa.Json, Ct))!.UnsecuredDue!);
        Assert.Equal((appointment.Id, "Lena Gast", deposit), (due.AppointmentId, due.CustomerName, due.Deposit));
        Assert.False((await staff.GetFromJsonAsync<OnlineMailStatus>("/api/online/mail-status", TestSpa.Json, Ct))!.CanSend);
        Assert.Empty((await spa.GetAsync<CalendarDay>(path, Ct)).UnsecuredDue!);
    }

    private static async Task<OnlineBookingConfirmation> BookOnlineAsync(HttpClient client, TestSpa spa)
    {
        using var response = await client.PostAsJsonAsync("/api/online/bookings", new OnlineBookingRequest(spa.Location.Id, spa.MassageTreatment.Id, TestSpa.At(11),
            new OnlineContact("Lena", "Gast", $"online-{Guid.NewGuid():N}@example.at", null), null, true, "de", true), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await TestSpa.ReadAsync<OnlineBookingConfirmation>(response, Ct);
    }

    private static Task<CashRegisterDto> CreateRegisterAsync(TestSpa spa) => spa.PostAsync<CashRegisterDto>("/api/pos/registers", new CashRegisterInput(
        spa.Location.Id, $"M-{Guid.NewGuid():N}"[..14], FiscalCountry.AT, "Test-Spa GmbH\nTeststraße 1, 1010 Wien\nATU12345678",
        "Test-Spa GmbH", "AT61 1904 3002 3457 3201", null), Ct);

    private static HttpClient OnlineClient(WebApplicationFactory<Program> host, TestSpa spa)
    {
        var client = host.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        client.DefaultRequestHeaders.Add("X-Aispa-Spa", spa.TenantId.ToString());
        return client;
    }

    /// <summary>Ein Postfach des Spas, das selbst sendet; das Geheimnis wird nie gelesen, weil die Queue nur aufzeichnet.</summary>
    private static async Task AddSendingMailboxAsync(IServiceProvider services, Guid tenantId)
    {
        await using var scope = services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(tenantId);
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
        db.SpaMailboxes.Add(new SpaMailbox { Name = $"Postfach {Guid.NewGuid():N}", Kind = MailboxKind.Graph, Address = $"spa-{Guid.NewGuid():N}@example.test", SendReplies = true, ProtectedSecret = "test" });
        await db.SaveChangesAsync(Ct);
    }

    private Task AddSendingMailboxAsync(TestSpa spa) => AddSendingMailboxAsync(fixture.Factory.Services, spa.TenantId);

    private async Task AssertCodeRefusedAsync(HttpResponseMessage response, WebApplicationFactory<Program> host, string email)
    {
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains(OnlineBookingProblems.MailUnavailable, await response.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
        AssertNoMailQueued();
        await using var scope = host.Services.CreateAsyncScope();
        Assert.False(await scope.ServiceProvider.GetRequiredService<OnlineDbContext>().SignInCodes.AnyAsync(c => EF.Functions.ILike(c.NormalizedEmail, email), Ct));
    }

    private void AssertNoMailQueued()
    {
        Assert.Empty(_published.OfType<SendSpaMail>());
        Assert.Empty(_published.OfType<SendMail>());
    }
}
