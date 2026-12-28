namespace AispaStudio.Contracts;

/// <summary>Beträge verschiedener Währungen werden nicht zusammengezählt und nicht umgerechnet (Auftraggeber, 27.12.2026).</summary>
public static class MixedCurrencies
{
    /// <summary>Der Satz, der in Dokumenten und Antworten des Servers statt der Summe steht.</summary>
    public const string Hint = "Keine Summe: Standorte mit verschiedenen Währungen";
}
