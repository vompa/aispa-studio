using AispaStudio.Api.MailIntake;

namespace AispaStudio.Api.Tests;

/// <summary>Zusage auf vorgeschlagene Zeiten ohne KI.</summary>
public sealed class ProposalAnswerTests
{
    // Montag 1.3., Donnerstag 4.3. und Donnerstag 11.3.2027.
    private static readonly DateTime[] Sent = [new(2027, 3, 1, 10, 0, 0), new(2027, 3, 4, 14, 30, 0), new(2027, 3, 11, 9, 0, 0)];

    [Theory]
    [InlineData("Der Montag passt.", 0)]
    [InlineData("Passt, ich nehme den 4.3.", 1)]
    [InlineData("Donnerstag um 9 Uhr bitte.", 2)]
    [InlineData("Der Donnerstag passt.", null)]
    [InlineData("Montag passt leider nicht.", null)]
    [InlineData("Montag um 15 Uhr wäre gut.", null)]
    [InlineData("Ja, gerne.\n> - Montag, 1. März 2027, 10:00", null)]
    public void Ohne_KI_gilt_nur_genau_eine_passende_Zeit_als_angenommen(string reply, int? expected) =>
        Assert.Equal(expected, ProposalAnswer.Match(reply, Sent));
}
