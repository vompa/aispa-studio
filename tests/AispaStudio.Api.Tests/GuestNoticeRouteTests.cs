using System.Net;
using System.Reflection;
using System.Text.Json;
using AispaStudio.Api.Closures;
using AispaStudio.Api.Data;
using AispaStudio.Api.Mail;
using AispaStudio.Api.MailIntake;
using AispaStudio.Api.Online;
using AispaStudio.Api.Retention;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Wolverine;

namespace AispaStudio.Api.Tests;

/// <summary>
/// Absage bei Schließtag und Ausfall-Assistent ohne Versandweg (T-363): Ohne SMTP-Zugang und ohne selbst versendendes Postfach gilt kein Gast als per Mail informiert.
/// Dazu, was das Team sonst von Hand schickt (T-456): Einwilligungsanfrage, Kartenlink und Einladung sagen ohne Versandweg nie „gesendet“.
/// </summary>
public sealed partial class GuestNoticeRouteTests(ApiFixture fixture)
{
    private static readonly DateOnly Day = TestSpa.Monday.AddDays(7);

    private readonly List<object> _published = [];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Absage_ohne_Versandweg_geht_per_SMS_wenn_der_Gast_eine_Nummer_hat()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var guest = await GuestAsync(spa, $"+43 664 {Random.Shared.Next(1000000, 9999999)}");

        var result = await CancelAsync(spa, guest);

        var notice = Assert.Single(result.Notices);
        Assert.Equal((ClosureChannel.Sms, ClosureNoticeState.Queued), (notice.Channel, notice.State));
    }

    [Fact]
    public async Task Absage_ohne_Versandweg_und_ohne_SMS_wird_nicht_als_gesendet_gefuehrt()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var guest = await GuestAsync(spa, null);

        var result = await CancelAsync(spa, guest);

        var notice = Assert.Single(result.Notices);
        Assert.Equal((ClosureChannel.None, ClosureNoticeState.Skipped), (notice.Channel, notice.State));
        Assert.Equal("Kein Mailversand eingerichtet und keine SMS möglich. Die Rezeption erreicht den Gast selbst.", notice.Error);
        Assert.Empty(_published.OfType<SendClosureNotice>());

        // Eine Nachricht, die noch mit Versandweg in die Queue kam, wird bei der Zustellung ohne Versandweg nicht zu „gesendet“.
        await using var host = WithoutRoute();
        await using var scope = host.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
        var queued = await db.ClosureNotices.SingleAsync(n => n.Id == notice.Id, Ct);
        (queued.Channel, queued.State, queued.Error) = (ClosureChannel.Email, ClosureNoticeState.Queued, null);
        await db.SaveChangesAsync(Ct);

        await scope.ServiceProvider.GetRequiredService<ClosureNoticeSender>().SendAsync(notice.Id, Ct);

        Assert.Equal((ClosureNoticeState.Skipped, null), (queued.State, queued.SentAt));
        Assert.Equal("Der Mailversand ist nicht mehr eingerichtet. Die Rezeption erreicht den Gast selbst.", queued.Error);
    }

    [Fact]
    public async Task Ausfall_ohne_Versandweg_verschiebt_und_zaehlt_niemanden_als_informiert()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var appointment = await spa.BookOkAsync(TestSpa.At(10), Ct, employee: spa.Anna.Id);
        var proposal = await spa.PostAsync<AbsenceProposal>($"/api/locations/{spa.Location.Id}/absence/proposal", new AbsenceProposalRequest(spa.Anna.Id, TestSpa.Monday), Ct);
        var item = Assert.Single(proposal.Items);

        var result = await PostWithoutRouteAsync<AbsenceApplyResult>(spa, $"/api/locations/{spa.Location.Id}/absence/apply",
            new AbsenceApplyRequest([new AbsenceMove(appointment.Id, item.Start!.Value, item.EmployeeId!.Value, item.RoomId!.Value)], NotifyCustomers: true));

        Assert.Equal(spa.Ben.Id, Assert.Single(result.Moved).EmployeeId);
        Assert.Empty(result.Failed);
        Assert.Equal((0, 1), (result.Notified, result.ToCall));
        Assert.Empty(_published.OfType<SendSpaMail>());
    }

    [Fact]
    public async Task Benachrichtigen_ohne_Versandweg_nennt_den_Gast_unter_fehlgeschlagen()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var guest = await GuestAsync(spa, null);
        var appointment = await TestSpa.ReadAsync<AppointmentDto>(await spa.BookAsync(TestSpa.At(10), Ct, employee: spa.Anna.Id, customer: guest.Id), Ct);

        var result = await PostWithoutRouteAsync<AbsenceNotifyResult>(spa, $"/api/locations/{spa.Location.Id}/absence/notify", new AbsenceNotifyRequest([appointment.Id]));

        Assert.Empty(result.Notified);
        var failure = Assert.Single(result.Failed);
        Assert.Contains("Kein Mailversand eingerichtet", failure.Message, StringComparison.Ordinal);
        Assert.Contains("anrufen", failure.Message, StringComparison.Ordinal);
        Assert.Empty(_published.OfType<SendSpaMail>());
    }

    [Fact]
    public async Task Ein_uebersprungener_Wartelisten_Eintrag_bleibt_offen_und_laesst_sich_spaeter_benachrichtigen()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        using (var online = spa.OnlineClient())
        {
            var contact = new OnlineContact("Wanda", "Warte", $"warteliste-{Guid.NewGuid():N}@example.at", null);
            using var joined = await online.PostAsJsonAsync("/api/online/waitlist", new WaitlistRequest(spa.Location.Id, spa.MassageTreatment.Id, Day, Day, DayPart.Any, contact, true, "de"), TestSpa.Json, Ct);
            joined.EnsureSuccessStatusCode();
        }

        var closure = await ClosureTests.CreateAsync(spa, ClosureTests.Input(Day, Day.AddDays(2), ClosureKind.Vacation));
        var path = $"{ClosureTests.Path(spa)}/{closure.Id}/cancellation";
        var entry = Assert.Single((await spa.GetAsync<ClosureCancellationPreview>(path, Ct)).Waitlist!);
        var request = new CancelClosureAppointmentsRequest([], "", "", false, false, [entry.EntryId]);

        var skipped = await PostWithoutRouteAsync<CancelClosureAppointmentsResult>(spa, path, request);

        Assert.Equal(ClosureNoticeState.Skipped, Assert.Single(skipped.Notices).State);
        Assert.Equal(entry.EntryId, Assert.Single((await spa.GetAsync<ClosureCancellationPreview>(path, Ct)).Waitlist!).EntryId);

        // Mit Versandweg geht die Nachricht jetzt hinaus, und der Eintrag ist erledigt.
        var sent = await spa.PostAsync<CancelClosureAppointmentsResult>(path, request, Ct);

        Assert.Equal((1, 1, 0), (sent.WaitlistNotified, sent.Queued, sent.WithoutContact));
        Assert.Empty((await spa.GetAsync<ClosureCancellationPreview>(path, Ct)).Waitlist!);
    }

    [Fact]
    public async Task Einwilligungsanfrage_des_Teams_ohne_Versandweg_wird_abgelehnt_das_Haekchen_des_Gasts_gespeichert()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var guest = await GuestAsync(spa, null);

        var (status, body) = await SendWithoutRouteAsync(spa, $"/api/customers/{guest.Id}/marketing-consent", new MarketingConsentRequest("de"));

        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Contains("kein Mailversand eingerichtet", body, StringComparison.Ordinal);
        Assert.Empty(_published);
        await using var scope = ScopeOf(spa);
        Assert.False(await scope.ServiceProvider.GetRequiredService<AispaDbContext>().MarketingConsents.AnyAsync(c => c.CustomerId == guest.Id, Ct));
        Assert.False(await scope.ServiceProvider.GetRequiredService<OnlineDbContext>().AccessLinks.AnyAsync(l => l.CustomerId == guest.Id, Ct));

        // Das Häkchen beim Online-Buchen kommt vom Gast selbst: Der Wunsch bleibt gespeichert.
        await using var host = WithoutRoute();
        await using var online = host.Services.CreateAsyncScope();
        online.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        var wish = await online.ServiceProvider.GetRequiredService<MarketingConsents>().RequestAsync(guest.Id, "de", MarketingConsents.SourceOnline, Ct);
        Assert.Equal(MarketingConsentState.Pending, Assert.IsType<MarketingConsents.Outcome.Done>(wish).Consent.State);
    }

    [Fact]
    public async Task Kartenlink_ohne_Versandweg_und_ohne_SMS_wird_abgelehnt_und_nichts_angelegt()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var guest = await GuestAsync(spa, null);
        var appointment = await BookWithCardFeeAsync(spa, guest);

        var (status, body) = await SendWithoutRouteAsync(spa, $"/api/appointments/{appointment.Id}/card-guarantee/request", new { });

        Assert.True(await CardOfferPossibleWithoutRouteAsync(spa, appointment.Id));
        Assert.Equal(HttpStatusCode.Conflict, status);
        Assert.Contains("kein Mailversand eingerichtet", body, StringComparison.Ordinal);
        Assert.Empty(_published);
        await using var scope = ScopeOf(spa);
        var online = scope.ServiceProvider.GetRequiredService<OnlineDbContext>();
        Assert.False(await online.CardGuarantees.AnyAsync(g => g.AppointmentId == appointment.Id, Ct));
        Assert.False(await online.AccessLinks.AnyAsync(l => l.AppointmentId == appointment.Id, Ct));
    }

    [Fact]
    public async Task Kartenlink_ohne_Versandweg_geht_per_SMS_wenn_der_Gast_eine_Nummer_hat()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var number = $"+43 664 {Random.Shared.Next(1000000, 9999999)}";
        var guest = await GuestAsync(spa, number);
        var appointment = await BookWithCardFeeAsync(spa, guest);
        var path = $"/api/appointments/{appointment.Id}/card-guarantee/request";
        // Die erste Anforderung geht noch per Mail; danach gilt auch für die weiteren Nachrichten der Weg, der den Gast erreicht.
        await spa.PostAsync<CardGuaranteeStaffDto>(path, new { }, Ct);

        var (status, _) = await SendWithoutRouteAsync(spa, path, new { });

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.StartsWith("Bitte Karte hinterlegen: Massage: ", Assert.Single(fixture.Texts.To(PhoneNumbers.Normalize(number))).Text, StringComparison.Ordinal);
        Assert.Empty(_published);
        await using var scope = ScopeOf(spa);
        Assert.Equal("", (await scope.ServiceProvider.GetRequiredService<OnlineDbContext>().CardGuarantees.SingleAsync(g => g.AppointmentId == appointment.Id, Ct)).Email);
    }

    [Fact]
    public async Task Einladung_ohne_gemeinsamen_Versand_wird_angelegt_und_sagt_dass_keine_Mail_hinausging()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var email = $"neu-{Guid.NewGuid():N}@aispa.test";

        var created = await PostWithoutRouteAsync<InvitationCreated>(spa, "/api/staff/invitations",
            new InvitationInput(email, "Nina Neu", StaffRole.Reception, false, [spa.Location.Id], null));

        Assert.False(created.MailSent);
        Assert.Contains(Uri.EscapeDataString(created.Token), created.Link, StringComparison.Ordinal);
        Assert.Empty(_published);
        Assert.Contains(await spa.GetAsync<List<InvitationDto>>("/api/staff/invitations", Ct), i => i.Email == email);
    }

    /// <summary>Termin des Gasts an einem Standort mit 50 % Ausfallgebühr, damit sich eine Karte anfordern lässt.</summary>
    private static async Task<AppointmentDto> BookWithCardFeeAsync(TestSpa spa, CustomerDto guest)
    {
        await spa.PutAsync<LocationOnlineRules>($"/api/locations/{spa.Location.Id}/online-rules", new LocationOnlineRules(true, 60, 365, 24, 15, null, false, 50), Ct);
        return await TestSpa.ReadAsync<AppointmentDto>(await spa.BookAsync(TestSpa.At(14), Ct, customer: guest.Id), Ct);
    }

    private async Task<bool> CardOfferPossibleWithoutRouteAsync(TestSpa spa, Guid appointmentId)
    {
        await using var host = WithoutRoute();
        await using var scope = host.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        return (await scope.ServiceProvider.GetRequiredService<CardRequests>().OfferAsync(appointmentId, Ct))!.Possible;
    }

    private AsyncServiceScope ScopeOf(TestSpa spa)
    {
        var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        return scope;
    }

    private static Task<CustomerDto> GuestAsync(TestSpa spa, string? phone)
    {
        var suffix = Guid.NewGuid().ToString("N");
        return spa.PostAsync<CustomerDto>("/api/customers", new CustomerInput("Ida", $"Weg{suffix}", $"ida-{suffix}@example.at", phone, null, null), Ct);
    }

    private async Task<CancelClosureAppointmentsResult> CancelAsync(TestSpa spa, CustomerDto guest)
    {
        var appointment = await TestSpa.ReadAsync<AppointmentDto>(await spa.BookAsync(TestSpa.At(9, 30, Day), Ct, customer: guest.Id), Ct);
        var closure = await ClosureTests.CreateAsync(spa, ClosureTests.Input(Day, Day.AddDays(2), ClosureKind.Vacation, reason: "Inventur"));
        return await PostWithoutRouteAsync<CancelClosureAppointmentsResult>(spa, $"{ClosureTests.Path(spa)}/{closure.Id}/cancellation",
            new CancelClosureAppointmentsRequest([appointment.Id], "Absage: {Behandlung}", "Ihr Termin ({Behandlung}, {Zeit}) fällt aus.", false, false));
    }

    /// <summary>API ohne gemeinsamen Versand wie in <see cref="DocumentMailRouteTests"/>; die Queue ist durch eine Aufzeichnung ersetzt.</summary>
    private WebApplicationFactory<Program> WithoutRoute() => fixture.Factory.WithWebHostBuilder(b => b.ConfigureTestServices(services =>
    {
        var bus = DispatchProxy.Create<IMessageBus, DocumentMailRouteTests.RecordingBus>();
        ((DocumentMailRouteTests.RecordingBus)(object)bus).Published = _published;
        services.AddSingleton<IMailSender>(sp => ActivatorUtilities.CreateInstance<LoggingMailSender>(sp));
        services.AddScoped<IMessageBus>(_ => bus);
    }));

    private async Task<T> PostWithoutRouteAsync<T>(TestSpa spa, string path, object body)
    {
        var (status, json) = await SendWithoutRouteAsync(spa, path, body);
        Assert.True((int)status is >= 200 and < 300, $"{status}: {json}");
        return JsonSerializer.Deserialize<T>(json, TestSpa.Json)!;
    }

    private async Task<(HttpStatusCode Status, string Body)> SendWithoutRouteAsync(TestSpa spa, string path, object body)
    {
        await using var host = WithoutRoute();
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        client.DefaultRequestHeaders.Add("Cookie", spa.Cookie);
        using var response = await client.PostAsJsonAsync(path, body, TestSpa.Json, Ct);
        return (response.StatusCode, await response.Content.ReadAsStringAsync(Ct));
    }
}
