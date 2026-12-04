using System.Text.RegularExpressions;

namespace I18nMigrateCs;

/// <summary>
/// Dieselbe Erkennung deutscher Satz-Literale wie die Sperre <c>FixedUiTextTests</c> (<c>ArchitectureScan.Texts.cs</c>): mindestens zwei
/// Wörter oder ein Wort mit Umlaut, je mit drei Buchstaben, ohne die bewussten Literale und Datumsformate.
/// </summary>
internal sealed partial class GermanText(IReadOnlySet<string> intendedLiterals)
{
    /// <summary>Liest die bewussten Literale aus der Sperre, damit es nur eine Liste gibt.</summary>
    public static GermanText FromScanSource(string scanSource)
    {
        var block = IntendedBlock().Match(scanSource);
        if (!block.Success)
        {
            throw new InvalidOperationException("IntendedLiterals nicht gefunden.");
        }

        return new GermanText(Quoted().Matches(block.Groups[1].Value).Select(m => m.Groups[1].Value).ToHashSet(StringComparer.Ordinal));
    }

    /// <summary>Wie die Sperre: API-Pfad, URL oder Query-Teil ohne Leerraum. <paramref name="textParts"/> ist der Text ohne die Platzhalter.</summary>
    public static bool IsAddress(string textParts) => !textParts.Any(char.IsWhiteSpace) && Address().IsMatch(textParts);

    /// <summary>Ob der Text (Platzhalter schon durch Leerzeichen ersetzt) als deutscher Oberflächentext zählt.</summary>
    public bool IsGerman(string textWithoutHoles)
    {
        var text = textWithoutHoles.Trim();
        if (intendedLiterals.Contains(text) || DateFormat().IsMatch(text))
        {
            return false;
        }

        var words = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Where(w => w.Any(char.IsLetter)).ToList();
        return words.Any(w => ThreeLetters().IsMatch(w) && (words.Count > 1 || Umlaut().IsMatch(w)));
    }

    [GeneratedRegex(@"IntendedLiterals = \[(.*?)\];", RegexOptions.Singleline)]
    private static partial Regex IntendedBlock();

    [GeneratedRegex(@"""([^""]*)""")]
    private static partial Regex Quoted();

    [GeneratedRegex(@"\p{L}{3}")]
    private static partial Regex ThreeLetters();

    [GeneratedRegex(@"^[dMyHhmsf\s.,:/'-]+$")]
    private static partial Regex DateFormat();

    [GeneratedRegex(@"^/?api/|://|[?&][\w-]+=")]
    private static partial Regex Address();

    [GeneratedRegex(@"[äöüÄÖÜß]")]
    private static partial Regex Umlaut();
}
