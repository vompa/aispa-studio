using System.Net.Http.Json;
using AispaStudio.Api.Reporting;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace AispaStudio.Api.Tests;

/// <summary>Tagesstart (T-262, T-264): Erinnerung beim Gast ohne Namen, und der freie Sperrgrund geht nicht an die KI.</summary>
public sealed class GuestNoticeTests(ApiFixture fixture)
{
    private const string Reason = "Aufguss-Ofen Wartung";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<BriefingDto> BriefingAsync(TestSpa spa)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        return (await scope.ServiceProvider.GetRequiredService<DailyReports>().BriefingAsync(spa.Location.Id, TestSpa.Monday, Ct))!;
    }

    [Fact]
    public async Task Sperrgrund_steht_im_Tagesstart_fuer_Menschen_aber_nicht_in_den_KI_Fakten()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await spa.PostAsync<BlockDto>("/api/blocks", new BlockInput(ResourceKind.Room, spa.RoomA.Id, TestSpa.At(15), TestSpa.At(16), Reason), Ct);

        var briefing = await BriefingAsync(spa);
        var facts = BriefingSummaries.FactsText(briefing);

        Assert.Contains(Reason, Assert.Single(briefing.Rooms).Text, StringComparison.Ordinal);
        Assert.DoesNotContain(Reason, facts, StringComparison.Ordinal);
        Assert.Contains("Raum A gesperrt 15:00–16:00", facts, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Bereichs_Eintritt_erscheint_nicht_als_gesperrter_Raum()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var sauna = await spa.PostAsync<RoomDto>($"/api/locations/{spa.Location.Id}/rooms", new RoomInput("Sauna", 0, 3, IsArea: true), Ct);
        var visit = await spa.Client.PostAsJsonAsync("/api/area-visits",
            new AreaVisitRequest(spa.Location.Id, sauna.Id, spa.Customer.Id, TestSpa.At(10), TestSpa.At(12), 1), TestSpa.Json, Ct);
        Assert.Equal(global::System.Net.HttpStatusCode.Created, visit.StatusCode);

        var briefing = await BriefingAsync(spa);

        Assert.Empty(briefing.Rooms);
        Assert.DoesNotContain("gesperrt", BriefingSummaries.FactsText(briefing), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Gast_ohne_Namen_wird_an_den_fehlenden_Namen_erinnert_nicht_an_den_Fragebogen_der_buchenden_Person()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var massage = spa.MassageTreatment.Id;
        var response = await spa.Client.PostAsJsonAsync("/api/appointment-groups", new GroupBookingRequest(spa.Location.Id, TestSpa.At(10),
            [new GroupBookingItem(massage, spa.Customer.Id, 0, PlaceholderGuest: 1), new GroupBookingItem(massage, spa.Customer.Id, 1, PlaceholderGuest: 2)], 30),
            TestSpa.Json, Ct);
        Assert.Equal(global::System.Net.HttpStatusCode.Created, response.StatusCode);

        var briefing = await BriefingAsync(spa);
        var facts = BriefingSummaries.FactsText(briefing);

        var reminders = briefing.ActionNeeded.Where(i => i.Text.Contains("Name fehlt, Bogen erst danach", StringComparison.Ordinal)).ToList();
        Assert.Equal(2, reminders.Count);
        Assert.Contains(reminders, r => r.Text.Contains("Gast 1", StringComparison.Ordinal));
        Assert.Contains(reminders, r => r.Text.Contains("Gast 2", StringComparison.Ordinal));
        Assert.DoesNotContain(briefing.ActionNeeded, i => i.Text.Contains("Gesundheitsfragebogen", StringComparison.Ordinal));
        Assert.DoesNotContain(spa.Customer.LastName, facts, StringComparison.Ordinal);
    }
}
