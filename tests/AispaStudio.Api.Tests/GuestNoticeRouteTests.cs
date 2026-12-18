using System.Reflection;
using AispaStudio.Api.Closures;
using AispaStudio.Api.Data;
using AispaStudio.Api.Mail;
using AispaStudio.Api.MailIntake;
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
/// </summary>
public sealed class GuestNoticeRouteTests(ApiFixture fixture)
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
        await using var host = WithoutRoute();
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        client.DefaultRequestHeaders.Add("Cookie", spa.Cookie);
        using var response = await client.PostAsJsonAsync(path, body, TestSpa.Json, Ct);
        response.EnsureSuccessStatusCode();
        return await TestSpa.ReadAsync<T>(response, Ct);
    }
}
