using System.Globalization;
using System.Text;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>
/// Suche in einer geladenen Liste: Jedes Wort der Eingabe muss in einem der Felder vorkommen, in beliebiger Reihenfolge; Groß- und Kleinschreibung und Akzente zählen nicht
/// („polzl“ findet „Pölzl“, „maric“ findet „Marić“), „ß“ gilt als „ss“. Umschreibungen wie „oe“ für „ö“ kennt die Suche nicht.
/// </summary>
public static class SearchWords
{
    public static bool Matches(string query, params string?[] fields)
    {
        var words = Fold(query).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0)
        {
            return true;
        }

        var texts = fields.Where(f => f is not null).Select(f => Fold(f!)).ToList();
        return words.All(word => texts.Any(text => text.Contains(word, StringComparison.Ordinal)));
    }

    /// <summary>Kleinbuchstaben ohne Akzente, „ß“ als „ss“; Zeichen, die sich nicht zerlegen lassen (ø, ł), bleiben.</summary>
    private static string Fold(string text)
    {
        var builder = new StringBuilder(text.Length);
        foreach (var sign in text.ToLowerInvariant().Replace("ß", "ss", StringComparison.Ordinal).Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(sign) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(char.IsWhiteSpace(sign) ? ' ' : sign);
            }
        }

        return builder.ToString();
    }
}
