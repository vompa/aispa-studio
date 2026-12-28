using AispaStudio.Contracts;
using AispaStudio.Desktop.Design;
using AispaStudio.Desktop.ViewModels;

namespace AispaStudio.Desktop.Tests;

/// <summary>
/// „Farbe im Kalender“ der Personenkarte (T-488, Brief 5.38): feste Palette aus zwölf Farben, vergebene Farben mit Initialen, eigene Farbe mit Warnung
/// und die erste freie Farbe für eine neue Person.
/// </summary>
public sealed class PersonColorTests
{
    private const string Plum = "#663083";
    private const string Brick = "#a43b3a";

    private static EmployeeDto Person(string name, string color) => new(Guid.NewGuid(), name, color, [], []);

    private static PersonDetailsViewModel Details(EmployeeDto? employee, params EmployeeDto[] team) =>
        new(employee, [], () => { }, team: employee is null ? team : [employee, .. team]);

    [Fact]
    public void Jede_Farbe_der_Palette_traegt_weisse_Initialen_mit_mindestens_4_5_zu_1()
    {
        Assert.Equal(12, PersonColors.Palette.Select(c => c.Code.ToLowerInvariant()).Distinct().Count());
        Assert.Equal(12, PersonColors.Palette.Select(c => c.Key).Distinct().Count());
        Assert.All(PersonColors.Palette, c => Assert.True(PersonColors.ContrastToWhite(c.Code) >= PersonColors.MinimumContrast, $"{c.Key} {c.Code}: {PersonColors.ContrastToWhite(c.Code):0.00}"));

        // Die Rechnung selbst an bekannten Werten: Schwarz 21, Weiß 1, das Grau #767676 liegt knapp über 4,5.
        Assert.Equal(21, PersonColors.ContrastToWhite("#000000")!.Value, 2);
        Assert.Equal(1, PersonColors.ContrastToWhite("#FFFFFF")!.Value, 2);
        Assert.Equal(4.54, PersonColors.ContrastToWhite("#767676")!.Value, 2);
        Assert.Null(PersonColors.ContrastToWhite("gruen"));
    }

    [Fact]
    public void Eine_neue_Person_bekommt_die_erste_freie_Farbe_und_bei_voller_Palette_die_am_seltensten_vergebene()
    {
        var palette = PersonColors.Palette.Select(c => c.Code).ToList();
        Assert.Equal(palette[0], Details(null).Color);

        // Tanne und Moos sind vergeben (Großschreibung zählt nicht), eine eigene Farbe belegt nichts: frei ist als Erste Schilf.
        Assert.Equal(palette[2], Details(null, Person("Lena Huber", palette[0]), Person("Marco Berger", palette[1].ToUpperInvariant()), Person("Malee Chaiyasit", "#c28a2c")).Color);

        // Alle zwölf vergeben, Tanne und Schilf doppelt: die erste der einfach vergebenen ist Moos.
        var full = palette.Select((code, i) => Person($"Person {i}", code)).Append(Person("Dreizehn", palette[0])).Append(Person("Vierzehn", palette[2])).ToArray();
        Assert.Equal(palette[1], Details(null, full).Color);
        // Jede gleich oft: wieder die erste der Palette.
        Assert.Equal(palette[0], PersonColors.NextFor(palette));
    }

    [Fact]
    public void Eine_gespeicherte_Farbe_ausserhalb_der_Palette_bleibt_als_eigene_Farbe_und_warnt_bei_schwachem_Kontrast()
    {
        var changes = 0;
        var malee = Person("Malee Chaiyasit", "#c28a2c");
        var details = new PersonDetailsViewModel(malee, [], () => changes++, team: [malee]);

        Assert.True(details.IsCustomColor);
        Assert.Equal("Eigene Farbe", details.ColorName);
        Assert.Equal("Farbe im Kalender, Eigene Farbe", details.ColorFieldName);
        Assert.Equal("Keine Farbe der Palette gewählt.", details.ColorInfoDetail);
        Assert.Equal("#c28a2c", details.CustomColor);
        Assert.Equal("Weiße Initialen sind auf dieser Farbe schwer lesbar (3,0\u00a0:\u00a01). Eine dunklere Farbe wählen.", details.CustomColorWarning);
        Assert.Equal("#c28a2c", details.ToInput([]).Color);
        Assert.Equal(0, changes);

        // Kein Farbcode: Enter übernimmt nichts und sagt, was erwartet wird.
        details.CustomColor = "c28a2c";
        details.ApplyCustomColorCommand.Execute(null);
        Assert.NotNull(details.CustomColorError);
        Assert.Equal(("#c28a2c", 0), (details.Color, changes));

        // Eine dunklere eigene Farbe trägt keine Warnung; gespeichert wird, was eingegeben ist.
        details.CustomColor = " #8A5A12 ";
        details.ApplyCustomColorCommand.Execute(null);
        Assert.Null(details.CustomColorError);
        Assert.Null(details.CustomColorWarning);
        Assert.True(details.IsCustomColor);
        Assert.Equal(("#8A5A12", 1), (details.ToInput([]).Color, changes));

        // Der Farbcode einer Palettenfarbe wählt diese; das Feld „Eigene Farbe“ ist danach leer.
        details.CustomColor = Plum.ToUpperInvariant();
        details.ApplyCustomColorCommand.Execute(null);
        Assert.Equal(("Pflaume", false, ""), (details.ColorName, details.IsCustomColor, details.CustomColor));
    }

    [Fact]
    public void Eine_vergebene_Farbe_zeigt_die_Initialen_und_nennt_die_Person()
    {
        var lena = Person("Lena Huber", PersonColors.Palette[0].Code);
        var details = Details(lena, Person("Marco Berger", Plum), Person("Sophie Gruber", Brick), Person("Elif Demir", Brick.ToUpperInvariant()));
        PersonColorOption Option(string code) => details.ColorOptions.Single(o => o.Code == code);

        // Die eigene Farbe zählt nicht als vergeben: sie trägt den Haken.
        Assert.Equal((true, false, "Tanne, gewählt"), (Option(lena.Color).IsSelected, Option(lena.Color).IsTaken, Option(lena.Color).AccessibleName));
        Assert.Equal(("MB", true, "Pflaume, vergeben an Marco Berger"), (Option(Plum).Initials, Option(Plum).ShowsInitials, Option(Plum).AccessibleName));
        Assert.Equal(("+2", "Ziegel, vergeben an Sophie Gruber, Elif Demir"), (Option(Brick).Initials, Option(Brick).AccessibleName));
        Assert.Equal(["Tanne", "Ziegel", "Pflaume"], details.ColorOptions.Where(o => o.IsSelected || o.IsTaken).Select(o => o.Name));

        // Mit „Name im Haus“ stehen im Farbfeld die Initialen wie im Kalender; Hinweiszeile und Sprachausgabe nennen den vollständigen Namen.
        var siriporn = Details(lena, Person("Siriporn Kaewdee", Brick) with { PreferredName = "Siri" }).ColorOptions.Single(o => o.Code == Brick);
        Assert.Equal(("SI", "Siriporn Kaewdee", "Ziegel, vergeben an Siriporn Kaewdee"), (siriporn.Initials, siriporn.PeopleText, siriporn.AccessibleName));

        // Zeiger oder Fokus auf einer Farbe: Hinweiszeile und Vorschau folgen, gewählt ist damit nichts.
        Assert.Equal(("Tanne", "", "Vorschau mit Tanne"), (details.ColorInfoName, details.ColorInfoDetail, details.PreviewLabel));
        details.PreviewedColor = Option(Plum);
        Assert.Equal(("Pflaume", " · vergeben an Marco Berger", Plum, "Vorschau mit Pflaume"), (details.ColorInfoName, details.ColorInfoDetail, details.PreviewColor, details.PreviewLabel));
        Assert.Equal(lena.Color, details.Color);

        // Eine vergebene Farbe bleibt wählbar; dann steht der Haken dort und der Name nennt beides.
        details.SelectColorCommand.Execute(Option(Plum));
        Assert.Equal((Plum, "Pflaume, gewählt, auch vergeben an Marco Berger", false), (details.Color, Option(Plum).AccessibleName, Option(Plum).ShowsInitials));
        Assert.False(Option(lena.Color).IsSelected);
    }

    [Fact]
    public void Ein_gueltiger_Farbcode_gilt_auch_beim_Verlassen_der_Aufklappflaeche_ein_ungueltiger_und_Esc_verwerfen()
    {
        var changes = 0;
        var lena = Person("Lena Huber", PersonColors.Palette[0].Code);
        var details = new PersonDetailsViewModel(lena, [], () => changes++, team: [lena]);

        // Getippt und die Aufklappfläche verlassen (Klick daneben, Tab hinaus): übernommen wie mit Enter.
        details.CustomColor = " #8a5a12 ";
        details.CloseColorChoice();
        Assert.Equal(("#8a5a12", true, "#8a5a12", 1), (details.Color, details.IsCustomColor, details.CustomColor, changes));

        // Kein Farbcode: beim Verlassen verworfen, ohne Fehlertext (der steht nur nach Enter).
        details.CustomColor = "8a5a";
        details.CloseColorChoice();
        Assert.Equal(("#8a5a12", "#8a5a12", null, 1), (details.Color, details.CustomColor, details.CustomColorError, changes));

        // Esc stellt zuerst zurück: der getippte Farbcode gilt nicht.
        details.CustomColor = Plum;
        details.ResetColorChoice();
        details.CloseColorChoice();
        Assert.Equal(("#8a5a12", 1), (details.Color, changes));

        // Eine Farbe im Raster gewählt, während ein Farbcode im Feld steht: es gilt die gewählte Farbe.
        details.CustomColor = Brick;
        details.SelectColorCommand.Execute(details.ColorOptions.Single(o => o.Code == Plum));
        details.CloseColorChoice();
        Assert.Equal((Plum, "", 2), (details.Color, details.CustomColor, changes));
    }

    [Fact]
    public void Jede_Beispielperson_traegt_eine_Farbe_der_Palette_und_je_Betrieb_keine_doppelt()
    {
        IReadOnlyList<EmployeeDto>[] teams = [DesignSpa.Resources.Employees, SpaSample.ResourcesWithAbsent.Employees];
        Assert.All(teams, team =>
        {
            Assert.All(team, p => Assert.True(PersonColors.Palette.Any(c => PersonColors.Same(c.Code, p.Color)), $"{p.DisplayName} {p.Color}"));
            Assert.Equal(team.Count, team.Select(p => p.Color.ToLowerInvariant()).Distinct().Count());
        });

        // Dieselbe Person hat in der Vorschau und im Testmuster dieselbe Farbe.
        Assert.All(teams[0], p => Assert.Equal(teams[1].Single(o => o.DisplayName == p.DisplayName).Color, p.Color));
    }
}
