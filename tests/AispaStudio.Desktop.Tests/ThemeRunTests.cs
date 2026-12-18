using System.Text.RegularExpressions;

namespace AispaStudio.Desktop.Tests;

/// <summary>
/// Ansichtstests ohne Farbbezug laufen im normalen Lauf nur im hellen Schema (ADR 0110): sie nehmen <c>[MemberData(nameof(ViewTests.ImageThemes))]</c>.
/// Hell und dunkel mit festen <c>InlineData</c> behalten nur Tests, die eine Farbe oder einen Kontrast prüfen, oder die hier mit Grund stehen.
/// </summary>
public sealed partial class ThemeRunTests
{
    /// <summary>Tests mit beiden Schemata trotz fehlender Farbwörter im Rumpf, mit Grund (derzeit keine).</summary>
    private static readonly Dictionary<string, string> Exceptions = new(StringComparer.Ordinal);

    [Fact]
    public void Theorien_in_Hell_und_Dunkel_pruefen_Farbe_oder_Kontrast()
    {
        // Der Quelltext liegt im Testprojekt neben dieser Datei; der Weg zum Repository kommt aus dem Scan der Architekturtests.
        var root = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(ArchitectureScan.DesktopProjectFiles()[0])!, "..", ".."));
        var folder = Path.Combine(root, "tests", "AispaStudio.Desktop.Tests");
        var problems = new List<string>();
        foreach (var file in Directory.EnumerateFiles(folder, "ViewTests*.cs"))
        {
            var lines = File.ReadAllText(file).Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
            for (var i = 0; i < lines.Length; i++)
            {
                if (!TestStart().IsMatch(lines[i]))
                {
                    continue;
                }

                var attributes = new List<string>();
                var signature = i;
                while (signature < lines.Length && lines[signature].TrimStart().StartsWith('['))
                {
                    attributes.Add(lines[signature].Trim());
                    signature++;
                }

                var end = signature + 1;
                while (end < lines.Length && !NextMember().IsMatch(lines[end]))
                {
                    end++;
                }

                var members = attributes.Where(a => a.StartsWith("[InlineData", StringComparison.Ordinal) || a.StartsWith("[MemberData", StringComparison.Ordinal)).ToList();
                if (!members.SequenceEqual(["[InlineData(\"hell\")]", "[InlineData(\"dunkel\")]"]) || signature >= lines.Length)
                {
                    continue;
                }

                var name = Signature().Match(lines[signature]).Groups[1].Value;
                var body = string.Join('\n', lines[signature..end]);
                if (!ColorWords().IsMatch(body) && !Exceptions.ContainsKey(name))
                {
                    problems.Add($"{Path.GetFileName(file)}: {name}");
                }

                i = end - 1;
            }
        }

        Assert.True(problems.Count == 0, $"Theorien in Hell und Dunkel ohne Farbbezug: [MemberData(nameof(ImageThemes))] nehmen oder Ausnahme mit Grund eintragen (ADR 0110).\n{string.Join('\n', problems)}");
    }

    [GeneratedRegex(@"^    \[(?:Fact|Theory)\b")]
    private static partial Regex TestStart();

    [GeneratedRegex(@"^    (?:\[|public |private |internal |protected )")]
    private static partial Regex NextMember();

    [GeneratedRegex(@"(\w+)\(")]
    private static partial Regex Signature();

    [GeneratedRegex("Brush|Color|Contrast|Foreground|Background|Opacity")]
    private static partial Regex ColorWords();
}
