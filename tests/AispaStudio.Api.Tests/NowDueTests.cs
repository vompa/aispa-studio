using System.Net;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace AispaStudio.Api.Tests;

/// <summary>„Jetzt zu tun“ der Rezeption: fälliges und versäumtes Bereitstellen und Raumpflege eines Standorts zur Uhrzeit der API.</summary>
public sealed class NowDueTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    [Fact]
    public async Task Versaeumtes_Bereitstellen_kommt_als_Missed_bis_eine_Stunde_nach_Terminende_Jetzt_zu_tun()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await ExtrasAsync(spa, new TreatmentExtraInput("Wasser", ExtraTiming.OnArrival), new TreatmentExtraInput("Tee", ExtraTiming.AfterTreatment));
        var appointment = await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id, spa.RoomA.Id);

        var during = await NowDueAsync(spa, TestSpa.At(10, 20));
        // Der Tee nach der Behandlung wird gerade nach dem Abschließen vergessen: er bleibt versäumt bis eine Stunde nach Terminende.
        await spa.SetStatusAsync(appointment.Id, AppointmentStatus.Completed, Ct);
        var afterCompleted = await NowDueAsync(spa, appointment.End.AddMinutes(30));
        var lateAfterEnd = await NowDueAsync(spa, appointment.End.AddMinutes(61));

        var water = during.Items.Single(i => i.Kind == NowDueKind.Serving && i.AppointmentId == appointment.Id);
        Assert.Equal((NowDueState.Missed, "Wasser", TestSpa.At(10), spa.RoomA.Name), (water.State, water.Text, water.DueAt, water.RoomName));
        var tea = afterCompleted.Items.Single(i => i.Kind == NowDueKind.Serving && i.Text == "Tee");
        Assert.Equal((NowDueState.Missed, appointment.End), (tea.State, tea.DueAt));
        Assert.DoesNotContain(lateAfterEnd.Items, i => i.Kind == NowDueKind.Serving);
    }

    [Fact]
    public async Task Faellig_in_10_Minuten_kommt_als_Due_in_30_Minuten_nicht_Jetzt_zu_tun()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await ExtrasAsync(spa,
            new TreatmentExtraInput("Wasser", ExtraTiming.OnArrival),
            new TreatmentExtraInput("Früchteteller", ExtraTiming.BeforeEnd, 20),
            new TreatmentExtraInput("Tee", ExtraTiming.AfterTreatment));
        var appointment = await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id, spa.RoomA.Id);
        var now = appointment.End.AddMinutes(-30);

        var result = await NowDueAsync(spa, now);
        await using var host = Clock(now);
        using var client = await ClientAsync(host, spa);
        var tooShort = await client.GetAsync($"/api/locations/{spa.Location.Id}/now-due?horizonMinutes=0", Ct);
        var tooLong = await client.GetAsync($"/api/locations/{spa.Location.Id}/now-due?horizonMinutes=61", Ct);

        // Wasser bei der Ankunft ist versäumt, der Früchteteller in 10 Minuten fällig, der Tee erst in 30 Minuten.
        var servings = result.Items.Where(i => i.Kind == NowDueKind.Serving).ToList();
        Assert.Equal([("Wasser", NowDueState.Missed), ("Früchteteller", NowDueState.Due)], servings.Select(i => (i.Text, i.State)));
        Assert.Equal((HttpStatusCode.BadRequest, HttpStatusCode.BadRequest), (tooShort.StatusCode, tooLong.StatusCode));
    }

    [Fact]
    public async Task Erledigtes_und_abgesagter_Termin_fallen_weg_Jetzt_zu_tun()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var extras = await ExtrasAsync(spa, new TreatmentExtraInput("Wasser", ExtraTiming.OnArrival));
        var done = await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id, spa.RoomA.Id);
        var cancelled = await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Ben.Id, spa.RoomB.Id);
        var check = await spa.Client.PutAsJsonAsync($"/api/appointments/{done.Id}/extras/{extras[0].Id}/check", new ServingCheck(true), TestSpa.Json, Ct);
        await spa.PostAsync<AppointmentDto>($"/api/appointments/{cancelled.Id}/cancel", new CancelAppointmentRequest("Test"), Ct);

        var result = await NowDueAsync(spa, TestSpa.At(10, 5));

        Assert.Equal(HttpStatusCode.NoContent, check.StatusCode);
        Assert.DoesNotContain(result.Items, i => i.AppointmentId == done.Id && i.Kind == NowDueKind.Serving);
        Assert.DoesNotContain(result.Items, i => i.AppointmentId == cancelled.Id);
    }

    [Fact]
    public async Task Raumpflege_nicht_abgehakt_kommt_als_Missed_abgehakt_nicht_Jetzt_zu_tun()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var appointment = await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id, spa.RoomA.Id);
        var careUntil = appointment.BlockedUntil.AddMinutes(spa.RoomA.CleaningMinutes);

        var open = await NowDueAsync(spa, careUntil.AddMinutes(5));
        (await spa.Client.PutAsJsonAsync($"/api/appointments/{appointment.Id}/room-care", new RoomCareCheckInput(true), TestSpa.Json, Ct)).EnsureSuccessStatusCode();
        var afterCheck = await NowDueAsync(spa, careUntil.AddMinutes(5));

        var care = open.Items.Single(i => i.Kind == NowDueKind.RoomCare && i.AppointmentId == appointment.Id);
        Assert.Equal((NowDueState.Missed, careUntil, spa.RoomA.Id, (Guid?)null), (care.State, care.DueAt, care.RoomId, care.CustomerId));
        Assert.DoesNotContain(afterCheck.Items, i => i.Kind == NowDueKind.RoomCare);
    }

    [Fact]
    public async Task Ohne_Kalenderrecht_verweigert_die_API_Jetzt_zu_tun()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        using var backoffice = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Backoffice, [spa.Location.Id]);

        var response = await backoffice.GetAsync($"/api/locations/{spa.Location.Id}/now-due", Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private static Task<List<TreatmentExtraDto>> ExtrasAsync(TestSpa spa, params TreatmentExtraInput[] extras) =>
        spa.PutAsync<List<TreatmentExtraDto>>($"/api/treatments/{spa.MassageTreatment.Id}/extras", extras, Ct);

    /// <summary>„Jetzt zu tun“ von einer API, deren Uhr auf <paramref name="now"/> steht; die Daten legt der Test vorher mit der echten Uhr an.</summary>
    private async Task<NowDueDto> NowDueAsync(TestSpa spa, DateTimeOffset now)
    {
        await using var host = Clock(now);
        using var client = await ClientAsync(host, spa);
        var response = await client.GetAsync($"/api/locations/{spa.Location.Id}/now-due", Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await TestSpa.ReadAsync<NowDueDto>(response, Ct);
    }

    private WebApplicationFactory<Program> Clock(DateTimeOffset now) =>
        fixture.Factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<TimeProvider>(new FixedTime(now))));

    /// <summary>Inhaberin des Spas, angemeldet bei der API mit fester Uhr (ein Cookie von heute wäre zu diesem Zeitpunkt abgelaufen).</summary>
    private static async Task<HttpClient> ClientAsync(WebApplicationFactory<Program> host, TestSpa spa)
    {
        var client = host.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var response = await client.PostAsJsonAsync("/api/auth/dev/register",
            new DevRegistration($"test-{Guid.NewGuid():N}@aispa.test", "Test Person", StaffRole.Owner, [spa.Location.Id], null, NewTenant: false), TestSpa.Json, Ct);
        response.EnsureSuccessStatusCode();
        client.DefaultRequestHeaders.Add("Cookie", string.Join("; ", response.Headers.GetValues("Set-Cookie").Select(c => c.Split(';')[0])));
        return client;
    }
}
