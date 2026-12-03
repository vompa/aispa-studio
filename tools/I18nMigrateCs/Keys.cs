using System.Text.RegularExpressions;

namespace I18nMigrateCs;

/// <summary>
/// Vergibt Schlüssel <c>bereich.klasse.zweck</c> wie das AXAML-Skript: ein Name ist Text oder Gruppe, nicht beides, und eine erzeugte
/// Konstante heißt nie wie ihre Klasse (CS0542). Gleicher Text wird nicht zusammengelegt; bei Gleichstand zählt der Zweck hoch.
/// </summary>
internal sealed partial class Keys
{
    private readonly HashSet<string> _leaves = new(StringComparer.Ordinal);
    private readonly HashSet<string> _groups = new(StringComparer.Ordinal);

    public Keys(IEnumerable<string> existing)
    {
        foreach (var key in existing)
        {
            Take(key);
        }
    }

    public string Allocate(string className, string purpose)
    {
        var (area, mask) = AreaAndMask(className);
        var name = Camel(purpose);
        if (string.Equals(name, mask, StringComparison.OrdinalIgnoreCase))
        {
            name += "Text";
        }

        for (var number = 1; ; number++)
        {
            var key = $"{area}.{mask}.{name}{(number > 1 ? number : "")}";
            if (IsFree(key))
            {
                Take(key);
                return key;
            }
        }
    }

    /// <summary><c>stock.orders.loadError</c> → <c>TextKeys.Keys.Stock.Orders.LoadError</c>.</summary>
    public static string Constant(string key) =>
        "TextKeys.Keys." + string.Join('.', key.Split('.').Select(part => char.ToUpperInvariant(part[0]) + part[1..]));

    /// <summary><c>StockOrdersViewModel</c> → (<c>stock</c>, <c>orders</c>), <c>StockViewModel</c> → (<c>stock</c>, <c>view</c>) wie bei den Masken.</summary>
    public static (string Area, string Mask) AreaAndMask(string className)
    {
        var words = Words().Matches(className).Select(m => m.Value).ToList();
        if (words.Count > 2 && words[^1] == "Model" && words[^2] == "View")
        {
            words.RemoveAt(words.Count - 1);
        }

        var area = words[0];
        var rest = words.Skip(1).ToList();
        if (rest.Count > 1 && rest[^1] is "View" or "Section")
        {
            rest.RemoveAt(rest.Count - 1);
        }

        var mask = Camel(rest.Count > 0 ? string.Concat(rest) : "view");
        var areaKey = Camel(area);
        return (areaKey, string.Equals(mask, areaKey, StringComparison.OrdinalIgnoreCase) ? mask + "Page" : mask);
    }

    public static string Camel(string identifier)
    {
        var name = identifier.TrimStart('_').Replace("Async", "", StringComparison.Ordinal);
        if (name.Length == 0)
        {
            return "text";
        }

        return name.All(char.IsUpper) ? name.ToLowerInvariant() : char.ToLowerInvariant(name[0]) + name[1..];
    }

    private bool IsFree(string key)
    {
        if (_leaves.Contains(key) || _groups.Contains(key))
        {
            return false;
        }

        var parts = key.Split('.');
        return !Enumerable.Range(1, parts.Length - 1).Any(n => _leaves.Contains(string.Join('.', parts[..n])));
    }

    private void Take(string key)
    {
        _leaves.Add(key);
        var parts = key.Split('.');
        for (var n = 1; n < parts.Length; n++)
        {
            _groups.Add(string.Join('.', parts[..n]));
        }
    }

    [GeneratedRegex(@"[A-Z]+(?![a-z])|[A-Z][a-z0-9]*")]
    private static partial Regex Words();
}
