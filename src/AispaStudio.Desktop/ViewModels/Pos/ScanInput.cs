namespace AispaStudio.Desktop.ViewModels.Pos;

/// <summary>Was mit Enter in einem Suchfeld der Kassa ankommt: der Code allein oder vielleicht ein Code hinter getipptem Suchtext (T-508).</summary>
internal static class ScanInput
{
    /// <summary>So lang ist ein Code mindestens, damit er als solcher erkannt wird.</summary>
    public const int CodeMinLength = 8;

    /// <summary>
    /// Der ganze Text und, wenn er auf einen bekannten Barcode endet, der getippte Teil davor und dieser Barcode. Nicht geteilt wird, wenn davor nur Ziffern oder ein
    /// Bindestrich stehen: Das gehört eher zum Code. Ob der ganze Text ein Code ist, entscheidet der Aufrufer vor dem Teilen.
    /// </summary>
    public static (string Code, string? Typed, string? Tail) Split(string text, IEnumerable<string?> barcodes)
    {
        var whole = text.Trim();
        var known = barcodes.OfType<string>().Where(b => b.Length >= CodeMinLength).ToList();
        var tail = known.Contains(whole, StringComparer.Ordinal) ? null : known.Where(b => whole.EndsWith(b, StringComparison.Ordinal)).MaxBy(b => b.Length);
        if (tail is null || whole[..^tail.Length] is var before && (before.All(char.IsAsciiDigit) || before.EndsWith('-')))
        {
            return (whole, null, null);
        }

        return (whole, text.TrimEnd()[..^tail.Length], tail);
    }
}
