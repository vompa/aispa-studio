using System.Text.RegularExpressions;

namespace AispaStudio.Desktop.Tests;

/// <summary>Quelltext-Scans für die Architekturregeln der Windows-App (<see cref="ClientArchitectureTests"/>); reine Funktionen über Text.</summary>
internal static partial class ArchitectureScan
{
    internal static readonly string RepoRoot = FindRepoRoot();

    // Ausnahmen von der Result-Regel: Eigenschaft Result des Ergebnisses einer Abo-Aktualisierung (kein Task) und die Textschlüssel-Gruppe „Result“.
    private const string DtoResultFile = "SubscriptionsViewModel.cs";
    private const string DtoResultReceiver = "imported";

    /// <summary>Verweise (Paket oder Projekt) auf EF Core, Npgsql oder die API in einer Projektdatei.</summary>
    public static IReadOnlyList<string> ForbiddenReferences(string projectText) =>
        [.. Reference().Matches(projectText).Select(m => m.Groups[1].Value).Where(IsForbiddenReference)];

    /// <summary>Zeilen <c>using Microsoft.EntityFrameworkCore…</c> oder <c>using Npgsql…</c> als „Datei:Zeile: Text“.</summary>
    public static IReadOnlyList<string> ForbiddenUsings(string path, string sourceText) =>
        [.. sourceText.Split('\n')
            .Select((line, index) => (Text: line.Trim(), Line: index + 1))
            .Where(l => ForbiddenUsing().IsMatch(l.Text))
            .Select(l => $"{path}:{l.Line}: {l.Text}")];

    /// <summary>
    /// Interpolierte Texte mit einem Datumsmuster als Datenformat (<c>{x:yyyy-MM-dd}</c>, <c>{x:yyyyMMdd-HHmmss}</c>, <c>{x:yyMMdd}</c>, <c>{x:MMdd}</c>), die keine feste
    /// Kultur bekommen, als „Datei:Zeile: Text“ mit der Zeile des Lochs. Solche Werte gehen an den Server oder in Dateien und dürfen nicht der Kultur
    /// des Threads folgen (T-490). Fest ist die Kultur, wenn der Text direkt hinter <c>CultureInfo.InvariantCulture,</c>, hinter einem Wert namens
    /// <c>Invariant,</c> oder in <c>FormattableString.Invariant(</c> steht, auch über einen Zeilenumbruch. Gemeldet werden nur Muster, die mit „yy“
    /// beginnen, und die Ziffernformen „MMdd“ und „ddMMyy“; die Anzeige „dd.MM.yyyy“ beginnt mit dem Tag und zählt nicht. „O“, „s“ und „u“ schreibt
    /// .NET unabhängig von der Kultur. Die Regel sieht nicht: Löcher ohne Format (<c>{date}</c>, <c>{amount}</c>), die Uhrzeit <c>{x:HH:mm}</c> in
    /// Abfragen, <c>ToString("…", CultureInfo.CurrentCulture)</c>, Löcher über zwei Zeilen und ein Loch hinter einem Loch mit Anführungszeichen.
    /// </summary>
    public static IReadOnlyList<string> CultureDependentIsoHoles(string path, string sourceText)
    {
        var text = sourceText.Replace("\r\n", "\n", StringComparison.Ordinal);
        var lines = text.Split('\n');
        return [.. IsoHole().Matches(text)
            .Select(match => text.AsSpan(0, match.Index + match.Length).Count('\n'))
            .Distinct()
            .Select(line => $"{path}:{line + 1}: {lines[line].Trim()}")];
    }

    /// <summary>
    /// Zeilen, die Datum oder Zahl der Anzeige an der Formatquelle <c>DisplayFormats</c> vorbei schreiben (T-490), als „Datei:Zeile: Text“: ein festes
    /// Zahlendatum (<c>dd.MM.yyyy</c>, <c>d.M.yyyy</c>, <c>dd.MM.yy</c>, <c>dd.MM.</c>, <c>d.M.</c>), ein von Hand gebautes Datum (<c>{x.Day}.{x.Month}.</c>)
    /// oder eine eigene deutsche Kultur (<c>CultureInfo.GetCultureInfo("de…")</c>, <c>CultureInfo.CreateSpecificCulture("de…")</c>, <c>new CultureInfo("de…")</c>,
    /// <c>CultureInfo x = new("de…")</c>). Tag und Monat ohne Schlusspunkt (<c>{x:dd.MM}</c>, <c>"ddd dd.MM"</c>) zählen nur als Formatangabe in einer
    /// Zeichenkette, das gebaute Datum auch mit Stellenangabe (<c>{x.Day:00}.{x.Month:00}.</c>). Kommentarzeilen, Zeilen eines Blockkommentars
    /// (<c>/*</c>, <c>*</c> am Anfang) und Kommentare am Zeilenende zählen nicht. Die Regel sieht bewusst nicht: maskierte Muster (<c>@"dd\.MM\.yyyy"</c>),
    /// das kurze Datum einer Kultur (<c>ToString("d", DisplayFormats.Names)</c>), Muster in AXAML, Muster aus einer Konstanten oder Variablen,
    /// ein Datum über zwei Zeilen und andere Trenner als den Punkt.
    /// </summary>
    public static IReadOnlyList<string> FixedDisplayFormats(string path, string sourceText) =>
        [.. sourceText.Split('\n')
            .Select((line, index) => (Text: line.Trim(), Line: index + 1))
            .Where(l => !IsCommentLine(l.Text) && FixedDisplayFormat().IsMatch(WithoutTrailingComment(l.Text)))
            .Select(l => $"{path}:{l.Line}: {l.Text}")];

    /// <summary>Blockierendes Warten auf Tasks als „Datei:Zeile: Text“; <c>.Result</c> ist nur auf Tasks erlaubt, die <c>Task.WhenAll</c> abgewartet hat.</summary>
    public static IReadOnlyList<string> BlockingCalls(string path, string sourceText)
    {
        var text = sourceText.Replace("\r\n", "\n", StringComparison.Ordinal);
        var awaited = AwaitedTasks(text);
        var found = new List<(int Index, string Text)>();
        found.AddRange(Blocking().Matches(text).Select(m => (m.Index, m.Value)));
        foreach (Match match in ResultAccess().Matches(text))
        {
            var receiver = match.Groups[1].Value;
            var isTypeName = receiver.Length > 0 && char.IsUpper(receiver[0]) && TypeUse().IsMatch(text[(match.Index + match.Length)..]);
            var isKnownProperty = path.EndsWith(DtoResultFile, StringComparison.Ordinal) && receiver == DtoResultReceiver;
            var isTextKey = TextKeyGroup().IsMatch(text[..(match.Index + match.Length)]);
            if (!isTypeName && !isKnownProperty && !isTextKey && !awaited.Any(a => a.Name == receiver && a.End <= match.Index))
            {
                found.Add((match.Index, match.Value));
            }
        }

        return [.. found.OrderBy(f => f.Index).Select(f => $"{path}:{LineOf(text, f.Index)}: {f.Text.Trim()}")];
    }

    private static bool IsCommentLine(string line) =>
        line.StartsWith("//", StringComparison.Ordinal) || line.StartsWith("/*", StringComparison.Ordinal) || line.StartsWith('*');

    // Kommentar am Zeilenende: „//“ außerhalb einer Zeichenkette, also mit einer geraden Zahl von Anführungszeichen davor.
    private static string WithoutTrailingComment(string line)
    {
        for (var index = line.IndexOf("//", StringComparison.Ordinal); index >= 0; index = line.IndexOf("//", index + 2, StringComparison.Ordinal))
        {
            if (line.AsSpan(0, index).Count('"') % 2 == 0)
            {
                return line[..index];
            }
        }

        return line;
    }

    private static bool IsForbiddenReference(string include) =>
        include.Contains("EntityFramework", StringComparison.Ordinal)
        || include.Contains("Npgsql", StringComparison.Ordinal)
        || include.Replace('\\', '/').EndsWith("/AispaStudio.Api.csproj", StringComparison.Ordinal)
        || include == "AispaStudio.Api";

    // Namen der Tasks aus „await Task.WhenAll(a, b)“ mit der Stelle, ab der sie fertig sind (Ende der Anweisung).
    private static List<(string Name, int End)> AwaitedTasks(string text) =>
        [.. WhenAll().Matches(text).SelectMany(m => m.Groups[1].Value.Split(',')
            .Select(name => name.Trim()).Where(name => PlainName().IsMatch(name)).Select(name => (name, m.Index + m.Length)))];

    private static int LineOf(string text, int index) => text.AsSpan(0, index).Count('\n') + 1;

    /// <summary>Die Projektdatei der Windows-App und alle Projekte, auf die sie (auch mittelbar) verweist.</summary>
    public static IReadOnlyList<string> DesktopProjectFiles()
    {
        var pending = new Stack<string>();
        pending.Push(Path.Combine(RepoRoot, "src", "AispaStudio.Desktop", "AispaStudio.Desktop.csproj"));
        var seen = new List<string>();
        while (pending.Count > 0)
        {
            var project = pending.Pop();
            if (seen.Contains(project, StringComparer.OrdinalIgnoreCase))
            {
                continue;
            }

            seen.Add(project);
            foreach (Match reference in ProjectReference().Matches(File.ReadAllText(project)))
            {
                var relative = reference.Groups[1].Value.Replace('\\', Path.DirectorySeparatorChar);
                pending.Push(Path.GetFullPath(Path.Combine(Path.GetDirectoryName(project)!, relative)));
            }
        }

        return seen;
    }

    public static IEnumerable<string> DesktopSourceFiles() => SourceFiles(Path.Combine(RepoRoot, "src", "AispaStudio.Desktop"));

    /// <summary>Quelltext der Windows-App ohne die Formatquellen (<c>Localization/</c>) und die Leser der Eingabefelder unter <c>Controls/</c>.</summary>
    public static IEnumerable<string> DisplaySourceFiles() =>
        DesktopSourceFiles().Where(f => f.Replace('\\', '/') is var file
            && !file.Contains("/Localization/", StringComparison.Ordinal)
            && !(file.Contains("/Controls/", StringComparison.Ordinal)
                && (file.EndsWith("InputParser.cs", StringComparison.Ordinal) || file.EndsWith("/GermanNumbers.cs", StringComparison.Ordinal))));

    public static IEnumerable<string> ViewModelFiles() => SourceFiles(Path.Combine(RepoRoot, "src", "AispaStudio.Desktop", "ViewModels"));

    private static IEnumerable<string> SourceFiles(string folder) =>
        Directory.EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal));

    private static string FindRepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "AispaStudio.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("AispaStudio.slnx nicht gefunden.");
    }

    [GeneratedRegex("<ProjectReference\\s+Include=\"([^\"]+)\"")]
    private static partial Regex ProjectReference();

    [GeneratedRegex("<(?:Package|Project)Reference\\s+Include=\"([^\"]+)\"")]
    private static partial Regex Reference();

    [GeneratedRegex(@"^using\s+(?:Microsoft\.EntityFrameworkCore|Npgsql)\b")]
    private static partial Regex ForbiddenUsing();

    [GeneratedRegex(@"(?<!\bInvariant(?:Culture)?[,(]\s*)(?:\$@?|@\$)""[^""\n]*?\{[^{}""\n]*:(?:yy|MMdd|ddMMyy)")]
    private static partial Regex IsoHole();

    [GeneratedRegex(@"(?<![\w.])dd?\.MM?\.|(?<=[:""]|[d,]\s)dd?\.MM?(?=[}""])|\.Day(?::0+)?\}\.\s?\{[^{}]*\.Month(?::0+)?\}"
        + @"|CultureInfo\.(?:GetCultureInfo|CreateSpecificCulture)\(\s*""de|new\s+CultureInfo\(\s*""de|\bCultureInfo\??\s+\w+\s*=\s*new\(\s*""de")]
    private static partial Regex FixedDisplayFormat();

    [GeneratedRegex(@"\.Wait(?:All|Any)?\(|\.GetAwaiter\(\)\s*\.GetResult\(\)")]
    private static partial Regex Blocking();

    [GeneratedRegex(@"(\w+|\)|\])[?!]?\.Result\b")]
    private static partial Regex ResultAccess();

    [GeneratedRegex(@"await\s+Task\.WhenAll\(([^)]*)\)")]
    private static partial Regex WhenAll();

    // Typname statt Task: auf „.Result“ folgt ein Bezeichner oder „?“/„>“ (DayLayout.Result Build, DayLayout.Result? x).
    [GeneratedRegex(@"^(?:\?\s|>|\s+[A-Za-z_])")]
    private static partial Regex TypeUse();

    // Gruppe „Result“ im Schlüsselbaum der Texte (TextKeys.Keys.Stock.ItemImport.Result.Counts), eine Zeichenfolge, kein Task.
    [GeneratedRegex(@"\bTextKeys\.Keys(?:\.\w+)*\.Result$")]
    private static partial Regex TextKeyGroup();

    [GeneratedRegex(@"^\w+$")]
    private static partial Regex PlainName();
}
