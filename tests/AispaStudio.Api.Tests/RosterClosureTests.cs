using AispaStudio.Contracts;

namespace AispaStudio.Api.Tests;

/// <summary>Dienst in einer Schließzeit: ein Hinweis am Tag, gespeichert wird trotzdem (T-427).</summary>
public sealed class RosterClosureTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static readonly DateOnly Monday = TestSpa.Monday;
    private static readonly DateOnly Tuesday = TestSpa.Monday.AddDays(1);

    private static RosterEntry Work(Guid location, int from, int to) => new(RosterKind.Work, location, new(from, 0), new(to, 0));

    private static Task<RosterDayResult> PlanAsync(TestSpa spa, DateOnly date, params RosterEntry[] entries) =>
        spa.PutAsync<RosterDayResult>($"/api/locations/{spa.Location.Id}/roster/{spa.Anna.Id}/{date:yyyy-MM-dd}", new RosterDayInput(entries, null), Ct);

    private static Task<ClosureDto> CloseAsync(TestSpa spa, DateOnly from, TimeOnly? at, DateOnly until, ClosureKind kind) =>
        spa.PostAsync<ClosureDto>($"/api/locations/{spa.Location.Id}/closures", new ClosureInput(from, at, until, null, kind, null, null), Ct);

    private static async Task<IReadOnlyList<RosterCell>> AnnaAsync(TestSpa spa, DateOnly from) =>
        (await spa.GetAsync<RosterWeek>($"/api/locations/{spa.Location.Id}/roster?from={from:yyyy-MM-dd}", Ct)).Employees.Single(e => e.EmployeeId == spa.Anna.Id).Days;

    [Fact]
    public async Task Given_Betriebsurlaub_When_Dienst_geplant_Then_gespeichert_mit_Hinweis_im_Tag_und_im_Wochenplan()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await CloseAsync(spa, Monday, null, Tuesday, ClosureKind.Vacation);

        var saved = await PlanAsync(spa, Tuesday, Work(spa.Location.Id, 9, 15));
        var days = await AnnaAsync(spa, Monday);

        Assert.Single(saved.Day.Entries);
        Assert.Equal([$"{spa.Location.Name} geschlossen: Betriebsurlaub."], saved.Day.Warnings);
        // Der Montag kommt aus der Wochenarbeitszeit, auch dort steht der Hinweis.
        Assert.Equal(RosterSource.Pattern, days[0].Source);
        Assert.Equal([$"{spa.Location.Name} geschlossen: Betriebsurlaub bis {Tuesday:d.M.}"], days[0].Warnings);
        Assert.Equal([$"{spa.Location.Name} geschlossen: Betriebsurlaub."], days[1].Warnings);
    }

    [Fact]
    public async Task Given_halber_Tag_geschlossen_When_Dienst_davor_endet_Then_kein_Hinweis_sonst_mit_Uhrzeit()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await CloseAsync(spa, Tuesday, new TimeOnly(13, 0), Tuesday, ClosureKind.Outage);

        var before = await PlanAsync(spa, Tuesday, Work(spa.Location.Id, 9, 13));
        var into = await PlanAsync(spa, Tuesday, Work(spa.Location.Id, 9, 14));

        Assert.Empty(before.Day.Warnings);
        Assert.Equal([$"{spa.Location.Name} geschlossen: Ausfall ab 13:00 Uhr."], into.Day.Warnings);
    }

    [Fact]
    public async Task Given_Schliesszeit_When_Entwurf_gespeichert_und_Tag_zurueckgesetzt_Then_Hinweis_beide_Male()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await CloseAsync(spa, Monday, null, Monday, ClosureKind.SpecialClosure);
        var path = $"/api/locations/{spa.Location.Id}/roster/{spa.Anna.Id}/{Monday:yyyy-MM-dd}";

        var draft = await spa.PutAsync<RosterDayResult>(path, new RosterDayInput([Work(spa.Location.Id, 10, 14)], null, Draft: true), Ct);
        var reset = await TestSpa.ReadAsync<RosterDayResult>(await spa.Client.DeleteAsync(path, Ct), Ct);

        Assert.True(draft.Day.Draft);
        Assert.Equal([$"{spa.Location.Name} geschlossen: Sonderschließung."], draft.Day.Warnings);
        Assert.Equal(RosterSource.Pattern, reset.Day.Source);
        Assert.Equal([$"{spa.Location.Name} geschlossen: Sonderschließung."], reset.Day.Warnings);
    }

    [Fact]
    public async Task Given_nur_ein_Standort_geschlossen_When_Dienst_am_anderen_oder_Urlaub_Then_kein_Hinweis()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var salzburg = await spa.CreateLocationAsync("Salzburg", [DayOfWeek.Monday], Ct);
        await CloseAsync(spa, Monday, null, Tuesday, ClosureKind.Vacation);

        var elsewhere = await PlanAsync(spa, Monday, Work(salzburg.Id, 9, 15));
        var vacation = await PlanAsync(spa, Tuesday, new RosterEntry(RosterKind.Vacation, null, null, null));

        // Zwei Dienste am Tag: Der Satz nennt den Standort, der zu ist.
        var both = await PlanAsync(spa, Monday, Work(spa.Location.Id, 9, 12), Work(salzburg.Id, 14, 18));

        Assert.Empty(elsewhere.Day.Warnings);
        Assert.Equal([$"{spa.Location.Name} geschlossen: Betriebsurlaub bis {Tuesday:d.M.}"], both.Day.Warnings);
        Assert.Empty(vacation.Day.Warnings);
    }

    [Fact]
    public async Task Given_Standort_ab_naechstem_Montag_geschlossen_When_Wochenplan_gelesen_Then_Hinweis_erst_ab_dort()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        _ = await spa.CreateLocationAsync("Zweiter Standort", [DayOfWeek.Monday], Ct);
        var nextMonday = Monday.AddDays(7);
        (await spa.Client.PostAsJsonAsync($"/api/locations/{spa.Location.Id}/close", new LocationCloseInput(nextMonday), TestSpa.Json, Ct)).EnsureSuccessStatusCode();

        Assert.Empty((await AnnaAsync(spa, Monday))[0].Warnings);
        Assert.Equal([$"{spa.Location.Name} ab {nextMonday:dd.MM.yyyy} geschlossen."], (await AnnaAsync(spa, nextMonday))[0].Warnings);
    }

    [Fact]
    public async Task Given_Dienst_an_nicht_sichtbarem_geschlossenem_Standort_When_Leitung_speichert_Then_kein_Hinweis_darauf()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var salzburg = await spa.CreateLocationAsync("Salzburg", [DayOfWeek.Monday], Ct);
        using var manager = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Manager, [salzburg.Id]);
        await CloseAsync(spa, Monday, null, Monday, ClosureKind.Vacation);
        await PlanAsync(spa, Monday, Work(spa.Location.Id, 9, 12));

        var response = await manager.PutAsJsonAsync($"/api/locations/{salzburg.Id}/roster/{spa.Anna.Id}/{Monday:yyyy-MM-dd}",
            new RosterDayInput([Work(salzburg.Id, 14, 18)], null), TestSpa.Json, Ct);

        Assert.DoesNotContain((await TestSpa.ReadAsync<RosterDayResult>(response, Ct)).Day.Warnings, w => w.Contains("geschlossen"));
        // Derselbe Tag im Wochenplan, mit und ohne Person: die Leitung Salzburg erfährt nichts, die Inhaberin schon.
        foreach (var person in new[] { "", $"&employeeId={spa.Anna.Id}" })
        {
            var path = $"/api/locations/{salzburg.Id}/roster?from={Monday:yyyy-MM-dd}{person}";
            var seen = await TestSpa.ReadAsync<RosterWeek>(await manager.GetAsync(path, Ct), Ct);
            Assert.DoesNotContain(seen.Employees.Single(e => e.EmployeeId == spa.Anna.Id).Days[0].Warnings, w => w.Contains("geschlossen"));
            var owner = await spa.GetAsync<RosterWeek>(path, Ct);
            Assert.Contains(owner.Employees.Single(e => e.EmployeeId == spa.Anna.Id).Days[0].Warnings, w => w.Contains("geschlossen"));
        }
    }
}
