namespace AispaStudio.Api.Documents;

/// <summary>Seitenformat eines Dokuments: A4 hoch, A4 quer, A3 quer (Aushang) oder Bon mit 80 mm Breite, dessen Höhe mit dem Inhalt wächst (eine Seite).</summary>
public enum PaperFormat
{
    A4Portrait,
    A4Landscape,
    A3Landscape,
    Receipt80,
}

public enum DocumentAlign
{
    Left,
    Center,
    Right,
}

/// <summary>Spalte einer Tabelle: Titel, Gewicht als Anteil an der Breite und Ausrichtung; Beträge stehen rechtsbündig (dokumente.md).</summary>
public sealed record DocumentColumn(string Title, double Weight = 1, DocumentAlign Align = DocumentAlign.Left);

/// <summary>Ein waagrechter Balken: Beschriftung links, Länge nach <paramref name="Value"/> (Anteil am größten Wert der Reihe), der Wert als Text rechts.</summary>
public sealed record DocumentBar(string Label, decimal Value, string Text);

/// <summary>
/// Zeile einer Tabelle; <paramref name="Bold"/> für Summen, <paramref name="Muted"/> ganze Zeile grau hinterlegt, <paramref name="MutedCells"/> nur die genannten Zellen
/// (Nummern ab 0), z. B. die Pause einer Person im Tagesplan.
/// </summary>
public sealed record DocumentRow(IReadOnlyList<string> Cells, bool Bold = false, bool Muted = false, IReadOnlyList<int>? MutedCells = null)
{
    public static DocumentRow Of(params string[] cells) => new(cells);
}

/// <summary>Ein Zeitraum auf der Zeitachse in Stunden ab Mitternacht (9,5 ist 09:30) mit dem Text im Balken.</summary>
public sealed record DocumentSpan(double From, double Until, string Text);

/// <summary>Eine Zeile der Zeitachse: Beschriftung links, je Zeitraum ein Balken.</summary>
public sealed record DocumentLane(string Label, IReadOnlyList<DocumentSpan> Spans);
