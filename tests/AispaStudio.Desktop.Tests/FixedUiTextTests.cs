using System.Text.Encodings.Web;
using System.Text.Json;

namespace AispaStudio.Desktop.Tests;

/// <summary>
/// Riegel gegen neue feste Oberflächentexte der Windows-App (ADR 0112): Neue Texte kommen als Schlüssel in <c>i18n/de.json</c>.
/// Der Bestand steht je Datei in <c>fixed-ui-texts.json</c> und darf nur sinken. Gezählt wird die Anzahl, nicht die Zeile.
/// </summary>
public sealed class FixedUiTextTests
{
    private const string UpdateSwitch = "AISPA_UPDATE_TEXT_BASELINE";

    private static readonly string BaselineFile = Path.Combine(ArchitectureScan.RepoRoot, "tests", "AispaStudio.Desktop.Tests", "fixed-ui-texts.json");

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, NewLine = "\n", Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    [Fact]
    public void Given_AXAML_mit_festen_und_gebundenen_Texten_When_gesucht_wird_Then_zaehlen_nur_die_festen()
    {
        var found = ArchitectureScan.FixedAxamlTexts(
            """
            <StackPanel x:Name="Wurzel" HorizontalContentAlignment="Center">
              <!-- <TextBlock Text="Auskommentiert" /> -->
              <TextBlock Text="Neuer Termin" ToolTip.Tip="{loc:T login.welcome}" />
              <Button Content="{Binding Title}" AutomationProperties.Name="Schließen" />
              <TextBlock Text="AISPA Studio" /><TextBlock Text="h" />
            </StackPanel>
            """);

        Assert.Equal(["Neuer Termin", "Schließen"], found);
    }

    [Fact]
    public void Given_CSharp_mit_Texten_Logger_und_throw_When_gesucht_wird_Then_zaehlen_nur_die_Oberflaechentexte()
    {
        var found = ArchitectureScan.GermanCodeTexts(
            """
            // "Kommentar mit Text"
            Error = "Bitte einen Gast wählen."; Land = "Österreich"; Path = "api/locations"; Format = "dddd, d. MMMM";
            _logger.LogWarning("Nicht geladen; neuer Versuch folgt {Id}", id);
            var store = settings as IStore ?? throw new IOException("Der Speicher fehlt.");
            Summary = $"{count} Gäste informiert"; Hint = $"{T(Key)} {T(Other, new { url = Page })}";
            Orders = $"api/locations/{Id}/orders/{Order}"; Query = $"?from={From}&to={To}"; More = $"&employeeId={Id}";
            Web = $"https://{Host}/buchen/{Slug}"; Export = $"/api/stock/{Id}/export"; Link = $"Siehe https://{Host} im Netz";
            """);

        Assert.Equal(["Bitte einen Gast wählen.", "Österreich", "{count} Gäste informiert", "Siehe https://{Host} im Netz"], found);
    }

    [Fact]
    public void Given_ein_Wort_neben_einem_Platzhalter_When_gesucht_wird_Then_zaehlt_es_ausser_bei_Abkuerzungen_und_Dateinamen()
    {
        var found = ArchitectureScan.GermanCodeTexts(
            """
            Name = $"{Text} entfernen"; Message = $"{fileName} gespeichert."; Net = $"netto {Money}";
            File = $"{name}.pdf"; Iban = $"IBAN: {transfer.Iban}"; Both = $"{a} ({b})"; Id = $"employee-{Id}";
            """);

        Assert.Equal(["{Text} entfernen", "{fileName} gespeichert.", "netto {Money}"], found);
    }

    [Fact]
    public void Given_der_Bestand_fester_Texte_When_mit_der_Ausgangsliste_verglichen_wird_Then_ist_keine_Datei_gestiegen_oder_gesunken()
    {
        var current = CurrentCounts();
        if (Environment.GetEnvironmentVariable(UpdateSwitch) == "1")
        {
            Lower(current);
        }

        var baseline = ReadBaseline();
        var more = current.Where(c => c.Value > baseline.GetValueOrDefault(c.Key))
            .Select(c => $"{c.Key}: {c.Value} statt erlaubt {baseline.GetValueOrDefault(c.Key)}").ToList();
        var fewer = baseline.Where(b => current.GetValueOrDefault(b.Key) < b.Value)
            .Select(b => $"{b.Key}: {current.GetValueOrDefault(b.Key)} statt {b.Value}").ToList();

        Assert.True(more.Count == 0, $"""
            Neue feste Oberflächentexte in der Windows-App:
            {string.Join('\n', more)}
            Neue Texte nur als Katalogschlüssel: in i18n/de.json eintragen, „python -X utf8 scripts/i18n-generate.py“ ausführen und mit
            Text="{"{"}loc:T bereich.name{"}"}" (AXAML) oder ITranslator und TextKeys.Keys (C#) verwenden. Anleitung: i18n/README.md.
            """);
        Assert.True(fewer.Count == 0, $"""
            Weniger feste Texte als in der Ausgangsliste, gut. Bitte die Liste senken: diesen Test einmal mit {UpdateSwitch}=1 ausführen
            und tests/AispaStudio.Desktop.Tests/fixed-ui-texts.json committen.
            {string.Join('\n', fewer)}
            """);
    }

    // Alle AXAML-Dateien der App; C# nur unter ViewModels und Views. Schlüssel: Pfad ab dem Projektordner mit „/“.
    private static SortedDictionary<string, int> CurrentCounts()
    {
        var project = Path.Combine(ArchitectureScan.RepoRoot, "src", "AispaStudio.Desktop");
        var counts = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (var file in Directory.EnumerateFiles(project, "*.*", SearchOption.AllDirectories))
        {
            var name = Path.GetRelativePath(project, file).Replace('\\', '/');
            if (name.StartsWith("bin/", StringComparison.Ordinal) || name.StartsWith("obj/", StringComparison.Ordinal))
            {
                continue;
            }

            var count = name.EndsWith(".axaml", StringComparison.Ordinal) ? ArchitectureScan.FixedAxamlTexts(File.ReadAllText(file)).Count
                : name.EndsWith(".cs", StringComparison.Ordinal) && (name.StartsWith("ViewModels/", StringComparison.Ordinal) || name.StartsWith("Views/", StringComparison.Ordinal))
                    ? ArchitectureScan.GermanCodeTexts(File.ReadAllText(file)).Count
                    : 0;
            if (count > 0)
            {
                counts[name] = count;
            }
        }

        return counts;
    }

    private static Dictionary<string, int> ReadBaseline() => JsonSerializer.Deserialize<Dictionary<string, int>>(File.ReadAllText(BaselineFile))!;

    // Schreibt die Liste neu, hebt aber keinen Wert an; nur eine fehlende Liste wird aus dem ganzen Bestand angelegt.
    private static void Lower(SortedDictionary<string, int> current)
    {
        var old = File.Exists(BaselineFile) ? ReadBaseline() : null;
        var lowered = new SortedDictionary<string, int>(
            current.Where(c => old is null || old.ContainsKey(c.Key))
                .ToDictionary(c => c.Key, c => old is null ? c.Value : Math.Min(c.Value, old[c.Key])),
            StringComparer.Ordinal);
        File.WriteAllText(BaselineFile, JsonSerializer.Serialize(lowered, Json) + "\n");
    }
}
