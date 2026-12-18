using System.Globalization;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.ViewModels;

namespace AispaStudio.Desktop.Tests;

/// <summary>
/// T-346: der Wochenplan als Zeitachse (Brief 5.32). Achse aus Öffnung und Diensten, Balken nach Uhrzeit, Besetzung als Stufenprofil mit Lücken,
/// Dimmen der Personen ohne Dienst in einer gewählten Stunde und eine gemeinsame Spaltenteilung für Kopf, Zeilen und Besetzung.
/// </summary>
public sealed class RosterTimelineTests
{
    private static readonly DateOnly Monday = RosterSample.Monday;
    private static readonly Guid Here = RosterSample.Vienna.Id;
    private static readonly Guid Elsewhere = RosterSample.Graz.Id;

    private static (TimeOnly Start, TimeOnly End)? Span(string text) =>
        text.Length == 0 ? null : (TimeOnly.Parse(text.Split('-')[0], CultureInfo.InvariantCulture), TimeOnly.Parse(text.Split('-')[1], CultureInfo.InvariantCulture));

    private static RosterEntry Work(Guid location, string span) =>
        new(RosterKind.Work, location, Span(span)!.Value.Start, Span(span)!.Value.End);

    private static RosterWeek Week(IReadOnlyList<RosterOpening> openings, IReadOnlyList<HourlyStaffing>? hourly, params RosterEntry[][] dayOfPeople)
    {
        var dates = Enumerable.Range(0, 7).Select(Monday.AddDays).ToList();
        var rows = dayOfPeople.Select((entries, i) => new RosterRow(Guid.NewGuid(), $"Person {i}", "#2f6f5e",
            [.. dates.Select(d => new RosterCell(d, RosterSource.Plan, d == Monday ? entries : [], null, []))], 0, [])).ToList();
        return new RosterWeek(Here, Monday, dates, rows, 0, null, hourly, openings);
    }

    private static RosterTimeline TimelineOf(RosterWeek week) => RosterTimeline.Of(week, Here, Translations.German);

    [Fact]
    public void Genau_30_Minuten_aus_zwei_Diensten_zaehlen_als_im_Dienst()
    {
        var week = Week([], null, [Work(Here, "06:00-06:05"), Work(Here, "06:10-06:35")]);

        Assert.True(TimelineOf(week).IsOnDuty(week.Employees[0].Days[0], 6));
    }

    [Fact]
    public void Geteilter_Dienst_9_bis_12_15_und_12_45_bis_17_zaehlt_um_12_Uhr_wie_der_Server()
    {
        var week = Week([], null, [Work(Here, "09:00-12:15"), Work(Here, "12:45-17:00")]);

        Assert.True(TimelineOf(week).IsOnDuty(week.Employees[0].Days[0], 12));
    }

    [Theory]
    [InlineData("09:00-18:00", "08:30-17:00", "", 8, 18)]
    [InlineData("09:00-18:00", "", "06:00-22:00", 9, 18)]
    [InlineData("10:00-19:30", "", "", 10, 20)]
    [InlineData("09:00-23:59", "", "", 9, 24)]
    [InlineData("", "07:00-15:15", "", 7, 16)]
    [InlineData("", "", "", 8, 20)]
    public void Given_Oeffnung_und_Dienste_When_die_Achse_berechnet_wird_Then_reicht_sie_ueber_Oeffnung_und_Dienste_am_Standort(
        string opening, string shiftHere, string shiftElsewhere, int start, int end)
    {
        List<RosterOpening> openings = Span(opening) is { } open ? [new RosterOpening(Monday, open.Start, open.End)] : [];
        List<RosterEntry> entries = [];
        if (shiftHere.Length > 0)
        {
            entries.Add(Work(Here, shiftHere));
        }

        if (shiftElsewhere.Length > 0)
        {
            entries.Add(Work(Elsewhere, shiftElsewhere));
        }

        var axis = TimelineOf(Week(openings, null, [.. entries])).Axis;

        Assert.Equal((start, end), (axis.StartHour, axis.EndHour));
    }

    [Fact]
    public void Given_ein_geteilter_Dienst_und_ein_langer_Dienst_anderswo_When_die_Balken_berechnet_werden_Then_liegen_zwei_Balken_an_ihrer_Zeit_und_der_andere_am_Rand()
    {
        var week = Week([new RosterOpening(Monday, new(8, 0), new(20, 0))], null, [Work(Here, "09:00-12:00"), Work(Here, "14:30-18:00")], [Work(Elsewhere, "06:00-22:00")]);
        var timeline = TimelineOf(week);

        var split = timeline.BarsOf(week.Employees[0].Days[0], false, _ => "Graz");
        var other = Assert.Single(timeline.BarsOf(week.Employees[1].Days[0], false, _ => "Graz"));

        Assert.Equal(2, split.Count);
        Assert.Equal(1 / 12.0, split[0].Start, 6);
        Assert.Equal(4 / 12.0, split[0].End, 6);
        Assert.Equal("9–12", split[0].Text);
        Assert.Equal(6.5 / 12, split[1].Start, 6);
        Assert.Equal(10 / 12.0, split[1].End, 6);
        Assert.Equal("14:30–18", split[1].Text);
        Assert.False(split[0].IsElsewhere);
        Assert.Equal((0.0, 1.0, true, "Graz"), (other.Start, other.End, other.IsElsewhere, other.Location));
    }

    [Fact]
    public void Given_zwei_Luecken_am_Montag_und_eine_duenne_Zeit_am_Dienstag_When_das_Profil_berechnet_wird_Then_nennt_es_die_Luecken_sonst_die_Zeit_mit_nur_einer_Person()
    {
        int[] monday = [2, 2, 0, 1, 1, 3, 3, 3, 2, 2, 0];
        int[] tuesday = [2, 2, 2, 1, 1, 2, 2, 3, 3, 2, 2];
        var hourly = monday.Select((count, i) => new HourlyStaffing(Monday, 9 + i, true, count))
            .Concat(tuesday.Select((count, i) => new HourlyStaffing(Monday.AddDays(1), 9 + i, true, count)))
            .ToList();
        var openings = new[] { Monday, Monday.AddDays(1) }.Select(d => new RosterOpening(d, new(9, 0), new(20, 0))).ToList();
        var timeline = TimelineOf(Week(openings, hourly, [Work(Here, "09:00-11:00")], [Work(Here, "09:00-11:00")], [Work(Here, "14:00-19:00")]));

        var first = timeline.Days[0].Profile;
        var second = timeline.Days[1].Profile;

        Assert.True(first.HasGap);
        Assert.Equal(UiText.T("roster.timeline.gap", new { hours = "11–12, 19–20" }), first.NoteText);
        Assert.Equal("3 Personen", first.PeopleText);
        Assert.Equal([2, 0, 1, 3, 2, 0], first.Steps.Select(s => s.Count));
        Assert.Equal(2 / 3.0, first.Steps[0].Height, 6);
        Assert.False(second.HasGap);
        Assert.Equal(UiText.T("roster.timeline.onlyOne", new { hours = "12–14" }), second.NoteText);
    }

    // Rot, wenn ein Tag mit Dienst ohne Öffnungszeiten die Zahl der Personen verschweigt oder ein leerer Tag „0 Personen“ nennt.
    [Fact]
    public void Given_Dienst_ohne_Oeffnungszeiten_When_das_Profil_berechnet_wird_Then_nennt_nur_der_Tag_mit_Dienst_die_Personen()
    {
        var timeline = TimelineOf(Week([], null, [Work(Here, "09:00-17:00")], [Work(Here, "10:00-18:00")]));

        Assert.Equal("2 Personen", timeline.Days[0].Profile.PeopleText);
        Assert.Equal(string.Empty, timeline.Days[1].Profile.PeopleText);
    }

    [Fact]
    public async Task Given_Marco_ab_10_45_im_Dienst_When_die_Stunde_10_bis_11_gewaehlt_wird_Then_ist_nur_Marco_gedimmt_und_Aufheben_dimmt_niemanden()
    {
        EmployeeDto lena = RosterSample.Lena with { WorkingHours = [new WorkingHours(Here, DayOfWeek.Monday, new(9, 0), new(17, 0))] };
        var api = TeamSample.AddTeam(new StubApi()
                .On("GET /api/qualifications", new List<QualificationDto>())
                .On("GET /api/locations", new List<LocationDto> { RosterSample.Vienna, RosterSample.Graz }),
            [lena, RosterSample.Marco], [], [], []);
        var roster = new RosterSample(api, RosterSample.Vienna, lena, RosterSample.Marco);
        roster.Plan(RosterSample.Marco, Monday, false, Work(Here, "10:45-14:00"));
        var team = await RosterTests.Loaded(api);
        Assert.True(await team.SwitchToAsync(TeamViewModel.RosterMode));
        await RosterTests.Until(() => team.Plan!.IsLoaded);
        var plan = team.Plan!;
        bool Dimmed(string name) => plan.Rows.Single(r => r.Name == name).IsDimmed;

        plan.SelectHour(0, 10);
        var atTen = (Dimmed("Lena Huber"), Dimmed("Marco Berger"));
        plan.SelectHour(0, 11);
        var atEleven = (Dimmed("Lena Huber"), Dimmed("Marco Berger"));
        plan.ClearHour();

        Assert.Equal((false, true), atTen);
        Assert.Equal((false, false), atEleven);
        Assert.All(plan.Rows, r => Assert.False(r.IsDimmed));
    }

    [Theory]
    [InlineData(1100.0)]
    [InlineData(1333.7)]
    public void Given_ein_schmaler_geschlossener_Sonntag_When_die_Spalten_geteilt_werden_Then_liegen_alle_Kanten_auf_ganzen_Pixeln_und_der_Sonntag_ist_96_breit(double width)
    {
        bool[] closed = [false, false, false, false, false, false, true];

        var edges = RosterDayColumns.Edges(width, 248, closed);

        Assert.Equal(8, edges.Count);
        Assert.Equal(248, edges[0]);
        Assert.Equal(Math.Round(width), edges[7]);
        Assert.Equal(96, edges[7] - edges[6]);
        Assert.All(edges, e => Assert.Equal(Math.Round(e), e));
        var open = Enumerable.Range(0, 6).Select(d => edges[d + 1] - edges[d]).ToList();
        Assert.True(open.Max() - open.Min() <= 1);
    }
}
