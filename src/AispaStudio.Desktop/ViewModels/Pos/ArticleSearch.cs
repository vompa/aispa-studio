using System.Globalization;
using System.Text;

namespace AispaStudio.Desktop.ViewModels.Pos;

/// <summary>Was die Suche von einem Artikel braucht: Name, Barcode (vom Material) und Warengruppe.</summary>
public sealed record ArticleSearchItem(Guid Id, string Name, string? Barcode, string? Category);

/// <summary>Ein Stück des Artikelnamens; <c>IsMatch</c> ist der Teil, der zur Suche passt (halbfett).</summary>
public sealed record TextSegment(string Text, bool IsMatch);

/// <summary>Treffer der Artikelsuche: <c>Rank</c> ist die Summe der Wortränge, <c>Segments</c> setzen zusammen den Namen.</summary>
public sealed record ArticleHit(Guid Id, int Rank, IReadOnlyList<TextSegment> Segments);

/// <summary>
/// Suche der Kassa nach Artikeln, an einer Stelle für die Artikelspalte und das Suchfeld links. Jedes Wort muss passen, die Reihenfolge ist egal,
/// Wortteile genügen. Groß- und Kleinschreibung, Akzente und ß zählen nicht; ä, ö, ü gelten als „ae“, „oe“, „ue“, also findet „oel“ und „öl“ das „Öl“, aber „öl“ nicht „Sandelholz“.
/// Rang je Wort: Namensanfang 4, Wortanfang 3, Wortmitte (ab zwei Zeichen) 2, Barcode (genau oder Anfang) oder Warengruppe (ab drei Zeichen) 1.
/// </summary>
public static class ArticleSearch
{
    private const char SharpS = 'ß';
    private const char AUmlaut = 'ä';
    private const char OUmlaut = 'ö';
    private const char UUmlaut = 'ü';

    private static readonly StringComparer ByName = StringComparer.Create(CultureInfo.GetCultureInfo("de"), true);

    /// <summary>Treffer nach Rang absteigend, bei gleichem Rang nach Name; ohne Suchwort leer.</summary>
    public static IReadOnlyList<ArticleHit> Find(IEnumerable<ArticleSearchItem> items, string query)
    {
        var terms = query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (terms.Length == 0)
        {
            return [];
        }

        var hits = new List<(ArticleSearchItem Item, ArticleHit Hit)>();
        foreach (var item in items)
        {
            if (Match(item, terms) is { } hit)
            {
                hits.Add((item, hit));
            }
        }

        return [.. hits.OrderByDescending(h => h.Hit.Rank).ThenBy(h => h.Item.Name, ByName).Select(h => h.Hit)];
    }

    /// <summary>Kleinschreibung, ä, ö, ü als „ae“, „oe“, „ue“, ß als „ss“, andere Akzente fallen weg.</summary>
    public static string Fold(string text) => new Folded(text).Text;

    private static ArticleHit? Match(ArticleSearchItem item, string[] terms)
    {
        var name = new Folded(item.Name);
        var rank = 0;
        var marks = new List<(int Start, int End)>();
        foreach (var term in terms)
        {
            var best = Score(item, name, Fold(term), term);
            if (best.Rank == 0)
            {
                return null;
            }

            rank += best.Rank;
            if (best.Start >= 0)
            {
                marks.Add((best.Start, best.End));
            }
        }

        return new ArticleHit(item.Id, rank, Segments(item.Name, marks));
    }

    /// <summary>Rang eines Worts im Namen, mit dem Bereich im Originalnamen (-1, wenn Barcode oder Warengruppe passen).</summary>
    private static (int Rank, int Start, int End) Score(ArticleSearchItem item, Folded name, string word, string original)
    {
        if (word.Length == 0)
        {
            return (0, -1, -1);
        }

        if (name.Text.StartsWith(word, StringComparison.Ordinal))
        {
            return (4, 0, name.OriginalEnd(0, word.Length));
        }

        for (var i = 1; i < name.Text.Length; i++)
        {
            if ((char.IsWhiteSpace(name.Text[i - 1]) || name.Text[i - 1] == ',') && string.CompareOrdinal(name.Text, i, word, 0, word.Length) == 0)
            {
                return (3, name.OriginalStart(i), name.OriginalEnd(i, word.Length));
            }
        }

        if (word.Length > 1 && name.Text.IndexOf(word, StringComparison.Ordinal) is var at and >= 0)
        {
            return (2, name.OriginalStart(at), name.OriginalEnd(at, word.Length));
        }

        var barcode = item.Barcode is { Length: > 0 } code && code.StartsWith(original, StringComparison.OrdinalIgnoreCase);
        var group = word.Length > 2 && item.Category is { } category && Fold(category).Contains(word, StringComparison.Ordinal);
        return barcode || group ? (1, -1, -1) : (0, -1, -1);
    }

    private static List<TextSegment> Segments(string name, List<(int Start, int End)> marks)
    {
        var segments = new List<TextSegment>();
        var position = 0;
        foreach (var (start, end) in Merge(marks))
        {
            if (start > position)
            {
                segments.Add(new TextSegment(name[position..start], false));
            }

            segments.Add(new TextSegment(name[start..end], true));
            position = end;
        }

        if (position < name.Length || segments.Count == 0)
        {
            segments.Add(new TextSegment(name[position..], false));
        }

        return segments;
    }

    private static IEnumerable<(int Start, int End)> Merge(List<(int Start, int End)> marks)
    {
        (int Start, int End)? open = null;
        foreach (var mark in marks.OrderBy(m => m.Start))
        {
            if (open is { } current && mark.Start <= current.End)
            {
                open = (current.Start, Math.Max(current.End, mark.End));
                continue;
            }

            if (open is { } done)
            {
                yield return done;
            }

            open = mark;
        }

        if (open is { } last)
        {
            yield return last;
        }
    }

    /// <summary>Gefalteter Text und für jedes Zeichen davon die Stelle im Original, damit Bereiche auf den echten Namen zurückgehen.</summary>
    private sealed class Folded
    {
        private readonly int[] _origin;
        private readonly int _length;

        public Folded(string text)
        {
            var folded = new StringBuilder(text.Length);
            var origin = new List<int>(text.Length);
            for (var i = 0; i < text.Length; i++)
            {
                foreach (var c in FoldChar(char.ToLowerInvariant(text[i])))
                {
                    folded.Append(c);
                    origin.Add(i);
                }
            }

            Text = folded.ToString();
            _origin = [.. origin];
            _length = text.Length;
        }

        public string Text { get; }

        public int OriginalStart(int index) => _origin[index];

        public int OriginalEnd(int index, int length) => Math.Min(_origin[index + length - 1] + 1, _length);

        private static IEnumerable<char> FoldChar(char c)
        {
            if (c == SharpS)
            {
                return "ss";
            }

            if (c is AUmlaut or OUmlaut or UUmlaut)
            {
                return [c == AUmlaut ? 'a' : c == OUmlaut ? 'o' : 'u', 'e'];
            }

            return c.ToString().Normalize(NormalizationForm.FormD).Where(d => CharUnicodeInfo.GetUnicodeCategory(d) != UnicodeCategory.NonSpacingMark);
        }
    }
}
