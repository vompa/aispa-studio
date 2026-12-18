using System.Globalization;
using System.Text;

namespace I18nMigrateCs;

/// <summary>Bericht des Laufs: Zahlen nach Urteil und Grund, Abgleich mit der Ausgangsliste der Sperre, Einzelstellen.</summary>
internal static class Report
{
    public static string Build(bool apply, int checkedFiles, IReadOnlyList<FileResult> results, IReadOnlyDictionary<string, int> baseline)
    {
        var all = results.SelectMany(r => r.Findings.Select(f => (r.Relative, Finding: f))).ToList();
        int Count(Verdict verdict) => all.Count(x => x.Finding.Verdict == verdict);
        var baselineSum = results.Sum(r => baseline.GetValueOrDefault(r.Relative));
        var text = new StringBuilder();
        text.AppendLine(CultureInfo.InvariantCulture, $"{(apply ? "Umgestellt" : "Trockenlauf")}: {results.Count} Dateien mit deutschen Literalen von {checkedFiles} geprüften");
        text.AppendLine(CultureInfo.InvariantCulture, $"Fundstellen {all.Count} = ersetzbar {Count(Verdict.Replace)} + ersetzbar nach Basiswechsel {Count(Verdict.AfterBaseSwitch)} + nicht ersetzbar {Count(Verdict.Skip)}");
        text.AppendLine(CultureInfo.InvariantCulture, $"Ausgangsliste der Sperre für diese Dateien: {baselineSum} (Abweichungen der Roslyn-Erkennung unten je Datei)");
        text.AppendLine(CultureInfo.InvariantCulture, $"Neue Schlüssel: {results.Sum(r => r.Entries.Count)}, davon Pflichttext nach Dateiliste: {results.Sum(r => r.Entries.Count(e => e.Mandatory))}");
        text.AppendLine();
        text.AppendLine("Nicht ersetzbar nach Grund:");
        foreach (var group in all.Where(x => x.Finding.Verdict == Verdict.Skip).GroupBy(x => x.Finding.Reason).OrderByDescending(g => g.Count()))
        {
            text.AppendLine(CultureInfo.InvariantCulture, $"  {group.Count(),5}  {group.Key}");
        }

        text.AppendLine();
        text.AppendLine("Je Datei (gefunden: ersetzbar / nach Basiswechsel / nicht ersetzbar; Sperre):");
        foreach (var result in results)
        {
            var found = result.Findings;
            var expected = baseline.GetValueOrDefault(result.Relative);
            var mark = expected == found.Count ? "" : "  ≠ Sperre";
            text.AppendLine(CultureInfo.InvariantCulture, $"  {result.Relative}: {found.Count}: {found.Count(f => f.Verdict == Verdict.Replace)} / "
                + $"{found.Count(f => f.Verdict == Verdict.AfterBaseSwitch)} / {found.Count(f => f.Verdict == Verdict.Skip)}; {expected}{mark}");
        }

        text.AppendLine();
        text.AppendLine("Eigenschaften mit Ausdruckskörper, die in die translated-Liste von LocalizedViewModel gehören (sonst kein Sprachwechsel):");
        foreach (var group in all.Where(x => x.Finding.Verdict != Verdict.Skip && x.Finding.TranslatedProperty is not null).GroupBy(x => x.Finding.ClassName))
        {
            text.AppendLine(CultureInfo.InvariantCulture, $"  {group.Key}: {string.Join(", ", group.Select(x => x.Finding.TranslatedProperty).Distinct(StringComparer.Ordinal))}");
        }

        foreach (var (title, verdict) in new[] { ("Ersetzbar", Verdict.Replace), ("Ersetzbar nach Basiswechsel", Verdict.AfterBaseSwitch), ("Nicht ersetzbar", Verdict.Skip) })
        {
            text.AppendLine();
            text.AppendLine(CultureInfo.InvariantCulture, $"{title}:");
            foreach (var (relative, finding) in all.Where(x => x.Finding.Verdict == verdict))
            {
                var why = finding.Reason ?? (finding.Place == Finding.DisplayArgument ? $"{finding.Place}: {finding.Purpose}" : finding.Place);
                text.AppendLine(CultureInfo.InvariantCulture, $"  {relative}:{finding.Line}: „{finding.CatalogText.ReplaceLineEndings(" ")}“ ({why})");
            }
        }

        return text.ToString().Replace("\r\n", "\n", StringComparison.Ordinal);
    }
}
