using AispaStudio.Contracts;
using AispaStudio.Desktop.ViewModels;

namespace AispaStudio.Desktop.Tests;

/// <summary>T-424: Personenliste im Team mit Suche nach Wörtern, Filtern, Zählzeile „x von y“ und „Filter zurücksetzen“.</summary>
public sealed class TeamListFilterTests
{
    private static readonly LocationDto Vienna = new(Guid.NewGuid(), "Wien", "Europe/Vienna", "EUR", []);
    private static readonly LocationDto Salzburg = new(Guid.NewGuid(), "Salzburg", "Europe/Vienna", "EUR", []);
    private static readonly EmployeeDto Lena = new(Guid.NewGuid(), "Lena Huber", "#2f6f5e", [], [new WorkingHours(Vienna.Id, DayOfWeek.Monday, new(9, 0), new(17, 0))]);
    private static readonly EmployeeDto Marco = new(Guid.NewGuid(), "Marco Berger", "#7a4fa3", [], []);
    private static readonly EmployeeDto Sarah = new(Guid.NewGuid(), "Sarah Pölzl", "#b5524a", [], [new WorkingHours(Salzburg.Id, DayOfWeek.Monday, new(9, 0), new(17, 0))]);
    private static readonly EmployeeDto Sophie = new(Guid.NewGuid(), "Sophie Gruber", "#b5524a", [], [new WorkingHours(Vienna.Id, DayOfWeek.Monday, new(9, 0), new(17, 0))]);

    private static async Task<TeamViewModel> Loaded()
    {
        var api = TeamSample.AddTeam(new StubApi()
                .On("GET /api/qualifications", new List<QualificationDto>())
                .On("GET /api/locations", new List<LocationDto> { Vienna, Salzburg }),
            [Lena, Marco, Sarah], [Sophie], [TeamSample.Access("u-lena", Lena, "", StaffRole.Therapist, [Vienna.Id])],
            [TeamSample.Invitation("Elif Demir", "elif@spa.test", StaffRole.Therapist, [Vienna.Id])]);
        var team = new TeamViewModel(api.Client(), TestData.Owner(), TimeProvider.System);
        await team.LoadAsync();
        Assert.Null(team.LoadError);
        return team;
    }

    private static string[] Titles(TeamViewModel team) => [.. team.Entries.Select(e => e.Title).Order(StringComparer.Ordinal)];

    [Theory]
    [InlineData("Huber Lena", "Lena Huber", null, true)]
    [InlineData("polzl", "Sarah Pölzl", null, true)]
    [InlineData("MARIC ana", "Ana Marić", null, true)]
    [InlineData("strasse", "Hauptstraße 3", null, true)]
    [InlineData("spa.test lena", "Lena Huber", "lena@spa.test", true)]
    [InlineData("huber marco", "Lena Huber", "lena@spa.test", false)]
    public void Suche_findet_Woerter_in_beliebiger_Reihenfolge_ohne_Ruecksicht_auf_Gross_Klein_und_Akzente(string query, string title, string? email, bool expected) =>
        Assert.Equal(expected, SearchWords.Matches(query, title, email));

    [Fact]
    public async Task Suche_Standort_und_Kaestchen_wirken_gemeinsam_und_die_Zaehlzeile_nennt_x_von_y()
    {
        var team = await Loaded();
        Assert.Equal("4 Personen", team.CountText);
        Assert.False(team.HasFilter);
        Assert.Equal("Alle Standorte", team.LocationChips[0].Label);

        team.LocationChoice = team.LocationChips.Single(c => c.Label == "Wien");
        Assert.Equal(["Elif Demir", "Lena Huber"], Titles(team));
        Assert.Equal("2 von 4 Personen", team.CountText);

        // Ausgeschiedene zählen in x und y erst, wenn sie eingeblendet sind; am Standort erscheint, wer dort Arbeitszeiten hatte.
        team.ShowFormer = true;
        Assert.Equal("3 von 5 Personen", team.CountText);
        team.Search = "gruber sophie";
        Assert.Equal(["Sophie Gruber"], Titles(team));
        Assert.Equal("1 von 5 Personen", team.CountText);

        team.OnlyWithoutAccess = true;
        team.Search = "lena";
        Assert.Empty(team.Entries);
        Assert.Equal("0 von 5 Personen", team.CountText);
    }

    [Fact]
    public async Task Filter_zuruecksetzen_leert_alle_vier_und_laesst_die_gewaehlte_Person_stehen()
    {
        var team = await Loaded();
        team.SelectedEntry = team.Entries.Single(e => e.Title == "Lena Huber");
        team.Search = "lena";
        team.LocationChoice = team.LocationChips.Single(c => c.Label == "Wien");
        team.OnlyWithoutAccess = true;
        team.ShowFormer = true;
        Assert.True(team.HasFilter);
        var asked = 0;
        team.FiltersReset += () => asked++;

        team.ResetFiltersCommand.Execute(null);

        Assert.False(team.HasFilter);
        Assert.Equal(("", false, false, "Alle Standorte"), (team.Search, team.OnlyWithoutAccess, team.ShowFormer, team.LocationChoice?.Label));
        Assert.Equal("4 Personen", team.CountText);
        Assert.Equal("Lena Huber", team.SelectedEntry?.Title);
        Assert.Equal(1, asked);
    }

    [Fact]
    public async Task Leertext_nennt_Suche_und_Filter_statt_der_ersten_Person_wenn_sie_alles_ausblenden()
    {
        var team = await Loaded();
        Assert.Equal("Niemand gefunden. Mit „Person hinzufügen“ legst du die erste Person an.", team.EmptyText);

        team.Search = "gibtesnicht";

        Assert.True(team.HasNoEntries);
        Assert.Equal("Keine Person passt zu Suche und Filter.", team.EmptyText);
    }
}
