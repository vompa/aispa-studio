using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Localization;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Ein weiterer Baustein der Antwort mit seiner Vorlage: Symbol je Art, Satz des Servers und darunter, was er mitbringt (Zahlen, Karten, Tabelle).</summary>
public sealed record CompanionPart(AssistantBlock Block, IReadOnlyList<AssistantFigure> Figures, string? SourceText, IReadOnlyList<CompanionGap> Gaps)
{
    public string Icon => IconOf(Block.Type);

    public string Text => Block.Text;

    public IReadOnlyList<CompanionRow> Rows => [.. (Block.Items ?? []).Select(i => new CompanionRow(i))];

    public bool HasRows => Block.Items is { Count: > 0 };

    public AssistantTable? Table => Block.Table is { Rows.Count: > 0 } table ? table : null;

    public bool HasTable => Table is not null;

    public bool HasFigures => Figures.Count > 0;

    public bool HasSource => SourceText is not null;

    public bool HasGaps => Gaps.Count > 0;

    public AssistantLink? Link => Block.Link;

    public bool HasLink => Link is not null;

    public IReadOnlyList<AssistantFollowUp> FollowUps => Block.FollowUps;

    public bool HasFollowUps => FollowUps.Count > 0;

    public static string IconOf(AssistantBlockType type) => type switch
    {
        AssistantBlockType.Person => Icons.User,
        AssistantBlockType.Appointments => Icons.Calendar,
        AssistantBlockType.FreeTimes => Icons.CalendarSearch,
        AssistantBlockType.Stock => Icons.Archive,
        AssistantBlockType.Figures => Icons.Percent,
        _ => Icons.Info,
    };
}

/// <summary>
/// Antwort in Bausteinen: der erste steht in der Karte selbst (mit Zeilen, Quelle und Angeboten), jeder weitere darunter nach derselben Art von Vorlage.
/// Die Zahlen gehören zum Baustein „Auswertung“, auch wenn er nicht der erste ist.
/// </summary>
public sealed partial class CompanionViewModel
{
    private IReadOnlyList<AssistantBlock> LaterBlocks => Answer?.Blocks is { Count: > 1 } blocks ? [.. blocks.Skip(1)] : [];

    public string BlockIcon => CompanionPart.IconOf(Block?.Type ?? AssistantBlockType.Info);

    private bool FiguresFollow => LaterBlocks.Any(b => b.Type == AssistantBlockType.Figures);

    public IReadOnlyList<AssistantFigure> FirstFigures => FiguresFollow ? [] : Answer?.Figures ?? [];

    public IReadOnlyList<CompanionPart> MoreParts =>
    [
        .. LaterBlocks.Select(b => new CompanionPart(b,
            b.Type == AssistantBlockType.Figures ? Answer!.Figures : [],
            b.Source is { Length: > 0 } source ? T(TextKeys.Keys.Companion.Block.Source, new { source }) : null,
            b.Incomplete?.Select(gap => CompanionGap.Of(gap, Translator)).ToList() ?? [])),
    ];

    public bool HasMoreParts => LaterBlocks.Count > 0;
}
