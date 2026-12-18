namespace AispaStudio.Client;

/// <summary>Satz zu einem Konflikt der Buchung: „Lena ist nicht im Dienst.“, sonst „Team: Niemand ist frei.“</summary>
public static class ConflictSentence
{
    private static readonly string[] Verbs = ["ist ", "hat ", "steht "];

    public static string Text(string? name, string? reason) =>
        reason is not null && Verbs.Any(v => reason.StartsWith(v, StringComparison.Ordinal)) ? $"{name} {reason}." : $"{name}: {reason}.";
}
