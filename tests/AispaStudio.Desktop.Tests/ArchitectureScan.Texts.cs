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

    /// <summary>Die Platzhalter (<c>{{name}}</c>) je Katalogschlüssel; Einzahl und Mehrzahl (<c>_one</c>, <c>_other</c>) zählen zum selben Schlüssel.</summary>
    public static IReadOnlyDictionary<string, HashSet<string>> TextHoles(IEnumerable<(string Key, string Text)> catalog)
    {
        var holes = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, text) in catalog)
        {
            var name = PluralSuffix().Replace(key, "");
            if (!holes.TryGetValue(name, out var found))
            {
                holes[name] = found = [];
            }

            found.UnionWith(TextHole().Matches(text).Select(m => m.Groups[1].Value));
        }

        return holes;
    }

    /// <summary>
    /// Aufrufe mit einem Schlüssel aus <c>TextKeys.Keys</c>, die einen Platzhalter des Katalogtexts nicht übergeben, als „Datei:Zeile: Schlüssel fehlt Name“:
    /// mit Werten (<c>…Keys.A.B, new { name = … }</c>) oder ganz ohne (<c>T(…Keys.A.B)</c>, <c>Translate(…Keys.A.B)</c>). Die Prüfung sieht nicht:
    /// Schlüssel aus einer Konstanten oder einer Auswahl (<c>x ? KeyA : KeyB</c>), Werte aus einem Wörterbuch oder mit geschweiften Klammern im Wert.
    /// </summary>
    public static IReadOnlyList<string> MissingTextValues(string path, string sourceText, IReadOnlyDictionary<string, HashSet<string>> holes)
    {
        var found = new List<string>();
        foreach (Match call in TextCall().Matches(sourceText))
        {
            var key = call.Groups["key"].Value;
            if (!holes.TryGetValue(key, out var expected))
            {
                continue;
            }

            var given = call.Groups["values"].Success ? ValueNames(call.Groups["values"].Value) : [];
            var missing = expected.Where(name => !given.Contains(name)).ToList();
            if (missing.Count > 0)
            {
                found.Add($"{path}:{sourceText.AsSpan(0, call.Index).Count('\n') + 1}: {key} fehlt {string.Join(", ", missing)}");
            }
        }

        return found;
    }

    // Namen eines anonymen Objekts: „name = wert“ oder der letzte Bezeichner einer Übernahme („count“, „item.Name“); Kommas in Klammern trennen nicht.
    private static HashSet<string> ValueNames(string values)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        var depth = 0;
        var start = 0;
        for (var index = 0; index <= values.Length; index++)
        {
            var sign = index < values.Length ? values[index] : ',';
            depth += sign is '(' or '[' ? 1 : sign is ')' or ']' ? -1 : 0;
            if (sign == ',' && depth == 0)
            {
                var part = values[start..index].Trim().TrimStart('@');
                var assignment = ValueName().Match(part);
                var name = assignment.Success ? assignment.Groups[1].Value : LastName().Match(part).Value;
                if (name.Length > 0)
                {
                    names.Add(char.ToLowerInvariant(name[0]) + name[1..]);
                }

                start = index + 1;
            }
        }

        return names;
    }

    [GeneratedRegex(@"_(?:zero|one|two|few|many|other)$")]
    private static partial Regex PluralSuffix();

    [GeneratedRegex(@"\{\{-?\s*(\w+)")]
    private static partial Regex TextHole();

    [GeneratedRegex(@"(?:(?<![\w.])T|\bTranslate)\(TextKeys\.Keys\.(?<key>[\w.]+)\)|TextKeys\.Keys\.(?<key>[\w.]+),\s*new\s*\{(?<values>[^{}]*)\}")]
    private static partial Regex TextCall();

    [GeneratedRegex(@"^(\w+)\s*=(?!=)")]
    private static partial Regex ValueName();

    [GeneratedRegex(@"\w+$")]
    private static partial Regex LastName();
}
