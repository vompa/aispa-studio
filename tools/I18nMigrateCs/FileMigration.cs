using System.Text;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace I18nMigrateCs;

/// <summary>Ergebnis für eine Datei: alle Fundstellen mit Urteil, die neuen Katalogeinträge und der neue Inhalt in den Bytes des Originals.</summary>
internal sealed record FileResult(string Relative, IReadOnlyList<Finding> Findings, IReadOnlyList<CatalogEntry> Entries, byte[] Content)
{
    public bool Changed => Entries.Count > 0;
}

/// <summary>
/// Plant die Umstellung einer Datei: ersetzt nur die Spannen der sicheren Literale durch <c>T(TextKeys.Keys.…)</c>, ergänzt bei Bedarf
/// <c>using AispaStudio.Desktop.Localization;</c> und lässt alles andere byte-gleich (BOM, Zeilenenden, Formatierung).
/// </summary>
internal sealed partial class FileMigration(LiteralClassifier classifier, Keys keys)
{
    private const string LocalizationUsing = "AispaStudio.Desktop.Localization";

    public FileResult Plan(string relative, byte[] original)
    {
        var bom = original.AsSpan().StartsWith((ReadOnlySpan<byte>)[0xEF, 0xBB, 0xBF]);
        var source = Encoding.UTF8.GetString(original, bom ? 3 : 0, original.Length - (bom ? 3 : 0));
        var root = CSharpSyntaxTree.ParseText(source).GetRoot();
        var findings = classifier.Find(root);
        var mandatory = MandatoryFile().IsMatch(Path.GetFileName(relative));

        var entries = new List<CatalogEntry>();
        var edits = new List<(int Start, int End, string Code)>();
        foreach (var finding in findings.Where(f => f.Verdict == Verdict.Replace))
        {
            var key = keys.Allocate(finding.ClassName, finding.Purpose);
            entries.Add(new CatalogEntry(key, finding.CatalogText, $"{relative}: {finding.ClassName}.{finding.Purpose}, {finding.Place}", mandatory));
            edits.Add((finding.Span.Start, finding.Span.End, Call(key, finding.Placeholders)));
        }

        var changed = source;
        foreach (var (start, end, code) in edits.OrderByDescending(e => e.Start))
        {
            changed = changed[..start] + code + changed[end..];
        }

        if (edits.Count > 0)
        {
            changed = WithUsing(changed);
        }

        var result = new FileResult(relative, findings, entries, [.. (bom ? (byte[])[0xEF, 0xBB, 0xBF] : []), .. Encoding.UTF8.GetBytes(changed)]);
        Verify(result, changed);
        return result;
    }

    // Selbstprüfung: Jeder alte Wert steht zeichengleich unter seinem Schlüssel, Platzhalter ergeben mit Beispielwerten denselben Text,
    // und nach dem Ersetzen zählt die Datei genau die übersprungenen Stellen.
    private void Verify(FileResult result, string changed)
    {
        var replaced = result.Findings.Where(f => f.Verdict == Verdict.Replace).ToList();
        for (var i = 0; i < replaced.Count; i++)
        {
            var finding = replaced[i];
            if (result.Entries[i].Text != finding.CatalogText)
            {
                throw new InvalidOperationException($"{result.Relative}:{finding.Line}: Katalogtext weicht ab.");
            }

            var rendered = finding.Placeholders.Aggregate(finding.CatalogText, (text, p) => text.Replace("{{" + p.Name + "}}", $"<{p.Expression}>", StringComparison.Ordinal));
            if (rendered.Contains("{{", StringComparison.Ordinal) || rendered != finding.SampleRender)
            {
                throw new InvalidOperationException($"{result.Relative}:{finding.Line}: Platzhalter ergeben nicht den alten Text.");
            }
        }

        var after = classifier.Find(CSharpSyntaxTree.ParseText(changed).GetRoot()).Count;
        if (after != result.Findings.Count - replaced.Count)
        {
            throw new InvalidOperationException($"{result.Relative}: nach dem Ersetzen {after} statt {result.Findings.Count - replaced.Count} Fundstellen.");
        }
    }

    private static string Call(string key, IReadOnlyList<Placeholder> placeholders)
    {
        if (placeholders.Count == 0)
        {
            return $"T({Keys.Constant(key)})";
        }

        var values = placeholders.Select(p => p.Expression == p.Name ? p.Name : $"{p.Name} = {p.Expression}");
        return $"T({Keys.Constant(key)}, new {{ {string.Join(", ", values)} }})";
    }

    private static string WithUsing(string source)
    {
        var unit = (CompilationUnitSyntax)CSharpSyntaxTree.ParseText(source).GetRoot();
        if (unit.Usings.Any(u => u.Name?.ToString() == LocalizationUsing))
        {
            return source;
        }

        var newline = source.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var line = $"using {LocalizationUsing};{newline}";
        var next = unit.Usings.FirstOrDefault(u => u.StaticKeyword.IsKind(SyntaxKind.None) && u.Alias is null
            && !(u.Name?.ToString() ?? "").StartsWith("System", StringComparison.Ordinal)
            && string.CompareOrdinal(u.Name?.ToString(), LocalizationUsing) > 0);
        if (next is not null)
        {
            return source.Insert(next.FullSpan.Start, line);
        }

        var last = unit.Usings.LastOrDefault(u => u.StaticKeyword.IsKind(SyntaxKind.None) && u.Alias is null);
        return last is not null ? source.Insert(last.FullSpan.End, line) : line + newline + source;
    }

    // Pflichttexte (Kassa, Beleg, Steuer, Anamnese, KI-Hinweis): ganze Dateien nach Namen, wie im AXAML-Skript.
    [GeneratedRegex(@"^(?:Pos|Register|Receipt|Accounting|Compliance|Intake|InvoiceRecipient|Ai(?:View|Footer|Pill))")]
    private static partial Regex MandatoryFile();
}
