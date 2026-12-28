using System.Text.RegularExpressions;
using AispaStudio.Api.Assistant;

namespace AispaStudio.Api.Tests;

/// <summary>Test-KI: welcher Auftrag am Satzanfang der Beispielsätze steht.</summary>
internal static partial class FakeCommands
{
    public static AssistantCommand? Detect(string question)
    {
        var text = question.Trim().ToLowerInvariant();
        return text switch
        {
            _ when Book().IsMatch(text) => AssistantCommand.Book,
            _ when Move().IsMatch(text) => AssistantCommand.Move,
            _ when Cancel().IsMatch(text) => AssistantCommand.Cancel,
            _ when Questionnaire().IsMatch(text) => AssistantCommand.SendQuestionnaire,
            _ when Offer().IsMatch(text) => AssistantCommand.Offer,
            _ when OpenBill().IsMatch(text) => AssistantCommand.OpenBill,
            _ => null,
        };
    }

    [GeneratedRegex(@"^\W*(buche|buch)\b")]
    private static partial Regex Book();

    [GeneratedRegex(@"^\W*verschieb\w*\b")]
    private static partial Regex Move();

    [GeneratedRegex(@"^\W*(sag\b.*\bab\b|stornier\w*\b)")]
    private static partial Regex Cancel();

    [GeneratedRegex(@"^\W*(schick\w*|sende|send)\b.*\b(bogen|\w*anamnese\w*|fragebogen)\b")]
    private static partial Regex Questionnaire();

    [GeneratedRegex(@"^\W*(biete?\b.*\ban\b|anbieten\b)")]
    private static partial Regex Offer();

    [GeneratedRegex(@"^\W*offene\w*\s+rechnung\w*\b")]
    private static partial Regex OpenBill();
}
