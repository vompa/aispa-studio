using AispaStudio.Api.Assistant.Answers;

namespace AispaStudio.Api.Tests;

/// <summary>Zeiträume in den Antworten des Assistenten stehen in Worten. Ohne Datenbank.</summary>
public sealed class AnswerDatesTests
{
    [Fact]
    public void Zeitraeume_werden_in_Worten_genannt()
    {
        Assert.Equal("September 2026", AnswerDates.Describe(new(2026, 9, 1), new(2026, 9, 30)));
        Assert.Equal("3. Quartal 2026", AnswerDates.Describe(new(2026, 7, 1), new(2026, 9, 30)));
        Assert.Equal("am 03.03.2027", AnswerDates.Describe(new(2027, 3, 3), new(2027, 3, 3)));
        Assert.Equal("01.10.2026 bis 22.10.2026", AnswerDates.Describe(new(2026, 10, 1), new(2026, 10, 22)));
        Assert.Equal("Mittwoch, 03.03.2027", AnswerDates.Long(new(2027, 3, 3)));
    }
}
