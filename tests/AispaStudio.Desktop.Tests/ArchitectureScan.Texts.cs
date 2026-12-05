using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace AispaStudio.Desktop.Tests;

/// <summary>Quelltext-Scan für ADR 0112: feste Oberflächentexte der Windows-App, die nicht aus dem Katalog kommen.</summary>
internal static partial class ArchitectureScan
{
    // Eigennamen und Eingabemuster, die in jeder Sprache gleich bleiben (i18n/README.md, „Nicht übersetzt“).
    private const string HoleMark = "\u0001";

    private const string Word = @"(?=\p{L}*\p{Ll})\p{L}{3,}";

    private static readonly string[] IntendedLiterals = ["AISPA Studio", "AISPA", "ABCD-EFGH", "Host=…;Database=…;Username=…;Password=…"];

    /// <summary>Feste Werte sichtbarer Attribute in AXAML mit mindestens einem Wort aus drei Buchstaben; Bindungen und Kommentare zählen nicht.</summary>
    public static IReadOnlyList<string> FixedAxamlTexts(string xaml) =>
        [.. VisibleAttribute().Matches(XamlComment().Replace(xaml, ""))
            .Select(m => WebUtility.HtmlDecode(m.Groups["text"].Value))
            .Where(text => (!text.StartsWith('{') || text.StartsWith("{}", StringComparison.Ordinal))
                && ThreeLetters().IsMatch(text) && !IntendedLiterals.Contains(text))];

    /// <summary>
    /// Deutsche Satz-Literale in C#: mindestens zwei Wörter, ein Wort mit Umlaut oder ein Wort, das durch Leerraum von einem Platzhalter
    /// getrennt ist. Kommentare zählen nicht, ebenso wenig Literale in Anweisungen nach <c>throw</c> oder in Logger-Aufrufen.
    /// </summary>
    public static IReadOnlyList<string> GermanCodeTexts(string sourceText)
    {
        var found = new List<string>();
        var code = new StringBuilder(); // Quelltext ohne Kommentare und Literale, damit „;“ darin keine Anweisung beendet.
        var end = 0;
        foreach (Match token in CodeToken().Matches(sourceText))
        {
            code.Append(sourceText, end, token.Index - end).Append(' ');
            end = token.Index + token.Length;
            var literal = token.Groups["raw"].Success ? token.Groups["raw"] : token.Groups["text"];
            if (literal.Success && IsGermanText(literal.Value) && !IsTechnicalStatement(code.ToString()))
            {
                found.Add(literal.Value);
            }
        }

        return found;
    }

    private static bool IsGermanText(string literal)
    {
        if (IsAddress(literal))
        {
            return false;
        }

        var text = WithoutHoles(literal).Trim();
        if (IntendedLiterals.Contains(text) || DateFormat().IsMatch(text))
        {
            return false;
        }

        var words = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Where(w => w.Any(char.IsLetter)).ToList();
        return words.Any(w => ThreeLetters().IsMatch(w) && (words.Count > 1 || Umlaut().IsMatch(w))) || IsWordBesideHole(literal);
    }

    // „{name} entfernen“: ein Wort neben einem Wert ist ein Satz. Abkürzungen ohne Kleinbuchstaben („IBAN: {iban}“) zählen nicht.
    private static bool IsWordBesideHole(string literal) => WordBesideHole().IsMatch(WithoutHoles(literal, HoleMark).Trim());

    // API-Pfade, URLs und Query-Teile sind kein Oberflächentext: ohne Leerraum außerhalb der Platzhalter.
    private static bool IsAddress(string literal)
    {
        var text = WithoutHoles(literal, "");
        return !text.Any(char.IsWhiteSpace) && Address().IsMatch(text);
    }

    // Platzhalter von innen nach außen entfernen, auch geschachtelte wie „{T(key, new { url })}“.
    private static string WithoutHoles(string literal, string replacement = " ")
    {
        var text = Hole().Replace(literal, replacement);
        return text == literal ? text : WithoutHoles(text, replacement);
    }

    private static bool IsTechnicalStatement(string codeBefore) =>
        TechnicalCall().IsMatch(codeBefore[(codeBefore.LastIndexOf(';') + 1)..]);

    [GeneratedRegex(@"(?<![\w.:])(?:Text|Content|Header|Title|PlaceholderText|Watermark|Label|Description|Message|Hint|Subtitle|ActionText|Help|DeactivateText|DeleteText|CloseTip|AddText|ToolTip\.Tip|AutomationProperties\.(?:Name|HelpText)|(?:\w+:)?DisabledHint\.Text|(?:\w+:)?OverflowStrip\.Header)\s*=\s*""(?<text>[^""]*)""")]
    private static partial Regex VisibleAttribute();

    [GeneratedRegex(@"<!--.*?-->", RegexOptions.Singleline)]
    private static partial Regex XamlComment();

    [GeneratedRegex(@"\p{L}{3}")]
    private static partial Regex ThreeLetters();

    // Reihenfolge zählt: Kommentare, Rohzeichenfolgen, wörtliche und gewöhnliche Literale, Zeichen.
    [GeneratedRegex(@"//[^\n]*|/\*[\s\S]*?\*/|""""""(?<raw>[\s\S]*?)""""""|(?:@\$?|\$@)""(?<text>(?:[^""]|"""")*)""|""(?<text>(?:[^""\\\n]|\\.)*)""|'(?:[^'\\\n]|\\[^'\n]+|\\')'")]
    private static partial Regex CodeToken();

    [GeneratedRegex(@"\{[^{}]*\}")]
    private static partial Regex Hole();

    [GeneratedRegex(@"^[dMyHhmsf\s.,:/'-]+$")]
    private static partial Regex DateFormat();

    [GeneratedRegex(@"^/?api/|://|[?&][\w-]+=")]
    private static partial Regex Address();

    [GeneratedRegex(@"\u0001\s+" + Word + @"[.!?…:]?(?!\S)|(?<!\S)" + Word + @":?\s+\u0001")]
    private static partial Regex WordBesideHole();

    [GeneratedRegex(@"[äöüÄÖÜß]")]
    private static partial Regex Umlaut();

    [GeneratedRegex(@"\bthrow\b|\.Log(?:Trace|Debug|Information|Warning|Error|Critical)?\s*\(|\bLoggerMessage\b")]
    private static partial Regex TechnicalCall();
}
