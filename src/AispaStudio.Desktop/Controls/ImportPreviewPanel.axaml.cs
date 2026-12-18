using Avalonia;
using Avalonia.Controls;

namespace AispaStudio.Desktop.Controls;

/// <summary>Ein Zähler der Vorschau: „12“ über „neu“.</summary>
public sealed record ImportCounter(string Label, string Value)
{
    public string AutomationName => $"{Value} {Label}";
}

/// <summary>Ein Problem der Datei: <c>Title</c> nennt Zeile und Spalte, <c>Detail</c> Wert und Grund.</summary>
public sealed record ImportProblemLine(string Title, string? Detail)
{
    public string AutomationName => string.IsNullOrEmpty(Detail) ? Title : $"{Title}. {Detail}";
}

/// <summary>Eine der ersten Zeilen der Datei mit dem, was der Import damit tut.</summary>
public sealed record ImportSampleLine(string Status, string Text, string? Detail);

/// <summary>
/// Vorschau eines Imports (Zähler, Hinweise, Fehlerliste, Beispielzeilen); bekommt alles von außen, lädt nichts und kennt weder Maske noch Fachbereich.
/// Der Import der Lagerartikel nutzt es; der Kunden-Import bleibt vorerst bei seiner eigenen Anzeige.
/// </summary>
public partial class ImportPreviewPanel : UserControl
{
    public static readonly StyledProperty<IReadOnlyList<ImportCounter>> CountersProperty = AvaloniaProperty.Register<ImportPreviewPanel, IReadOnlyList<ImportCounter>>(nameof(Counters), []);

    public static readonly StyledProperty<IReadOnlyList<string>> WarningsProperty = AvaloniaProperty.Register<ImportPreviewPanel, IReadOnlyList<string>>(nameof(Warnings), []);

    public static readonly StyledProperty<IReadOnlyList<ImportProblemLine>> ProblemsProperty = AvaloniaProperty.Register<ImportPreviewPanel, IReadOnlyList<ImportProblemLine>>(nameof(Problems), []);

    public static readonly StyledProperty<IReadOnlyList<ImportSampleLine>> SampleLinesProperty = AvaloniaProperty.Register<ImportPreviewPanel, IReadOnlyList<ImportSampleLine>>(nameof(SampleLines), []);

    public ImportPreviewPanel() => InitializeComponent();

    public IReadOnlyList<ImportCounter> Counters
    {
        get => GetValue(CountersProperty);
        set => SetValue(CountersProperty, value);
    }

    public IReadOnlyList<string> Warnings
    {
        get => GetValue(WarningsProperty);
        set => SetValue(WarningsProperty, value);
    }

    public IReadOnlyList<ImportProblemLine> Problems
    {
        get => GetValue(ProblemsProperty);
        set => SetValue(ProblemsProperty, value);
    }

    public IReadOnlyList<ImportSampleLine> SampleLines
    {
        get => GetValue(SampleLinesProperty);
        set => SetValue(SampleLinesProperty, value);
    }
}
