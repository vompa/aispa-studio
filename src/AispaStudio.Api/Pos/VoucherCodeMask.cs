namespace AispaStudio.Api.Pos;

/// <summary>Ein Gutscheincode ist so gut wie Bargeld: Listen und Treffer zeigen nur die letzten Zeichen, bei sehr kurzen Codes höchstens die Hälfte.</summary>
internal static class VoucherCodeMask
{
    private const int VisibleCharacters = 4;

    public static string Apply(string code) => $"••••{code[^Math.Min(VisibleCharacters, code.Length / 2)..]}";
}
