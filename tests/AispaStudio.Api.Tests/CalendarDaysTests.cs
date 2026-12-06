using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AispaStudio.Contracts;

namespace AispaStudio.Api.Tests;

/// <summary>
/// Mehrere Kalendertage in einem Aufruf (ADR 0113, Punkt 7.2): jeder Tag der Spanne gleicht Feld für Feld der Antwort des Endpunkts für einen Tag,
/// auch über Mitternacht und über die Zeitumstellung; die Zahl der Tage ist begrenzt, und die Rechte des Standorts gelten wie beim einzelnen Tag.
/// </summary>
public sealed class CalendarDaysTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Jeder_Tag_der_Spanne_gleicht_dem_einzelnen_Tag()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var monday = TestSpa.Monday;
        await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id);
        await spa.BookOkAsync(TestSpa.At(14), Ct, spa.Ben.Id);
        // Eine Sperrzeit über Mitternacht gehört zu beiden Tagen, wie beim Abruf je Tag.
        await spa.PostAsync<BlockDto>("/api/blocks", new BlockInput(ResourceKind.Room, spa.RoomA.Id, TestSpa.At(22), TestSpa.At(2, 0, monday.AddDays(1)), "Wartung"), Ct);
        await spa.PostAsync<CalendarNoteDto>($"/api/locations/{spa.Location.Id}/calendar-notes", new CalendarNoteInput(monday, "Montag"), Ct);
        await spa.PostAsync<CalendarNoteDto>($"/api/locations/{spa.Location.Id}/calendar-notes", new CalendarNoteInput(monday.AddDays(2), "Mittwoch"), Ct);

        var days = await spa.GetAsync<List<CalendarDay>>($"/api/locations/{spa.Location.Id}/calendar/days?date={monday.AddDays(-1):yyyy-MM-dd}&days=4", Ct);

        Assert.Equal([monday.AddDays(-1), monday, monday.AddDays(1), monday.AddDays(2)], days.Select(d => d.Date));
        await AssertSameAsSingleDaysAsync(spa, monday.AddDays(-1), 4);
        Assert.Equal(2, days[1].Appointments.Count);
        Assert.Single(days[1].Blocks);
        Assert.Single(days[2].Blocks);
        Assert.Equal(["Montag"], days[1].Notes!.Select(n => n.Text));
        Assert.Equal(["Mittwoch"], days[3].Notes!.Select(n => n.Text));
    }

    [Fact]
    public async Task Ueber_die_Zeitumstellung_gleicht_jeder_Tag_dem_einzelnen_Tag()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        // In Wien beginnt die Sommerzeit am 28.03.2027 um 2 Uhr; der Sonntag hat 23 Stunden.
        var saturday = new DateOnly(2027, 3, 27);
        var monday = saturday.AddDays(2);
        await spa.BookOkAsync(TestSpa.At(10, 0, monday), Ct, spa.Anna.Id);
        await spa.PostAsync<BlockDto>("/api/blocks",
            new BlockInput(ResourceKind.Room, spa.RoomB.Id, TestSpa.At(23, 0, saturday), TestSpa.At(4, 0, saturday.AddDays(1)), "Reinigung"), Ct);
        await spa.PostAsync<CalendarNoteDto>($"/api/locations/{spa.Location.Id}/calendar-notes", new CalendarNoteInput(saturday.AddDays(1), "Sonntag"), Ct);

        var days = await spa.GetAsync<List<CalendarDay>>($"/api/locations/{spa.Location.Id}/calendar/days?date={saturday:yyyy-MM-dd}&days=3", Ct);

        await AssertSameAsSingleDaysAsync(spa, saturday, 3);
        Assert.Equal(new DateTimeOffset(2027, 3, 27, 8, 0, 0, TimeSpan.Zero), days[0].Opening.Single().Start);
        Assert.Empty(days[1].Opening);
        Assert.Equal(new DateTimeOffset(2027, 3, 29, 7, 0, 0, TimeSpan.Zero), days[2].Opening.Single().Start);
        Assert.Single(days[0].Blocks);
        Assert.Single(days[1].Blocks);
        Assert.Single(days[2].Appointments);
    }

    [Theory]
    [InlineData(30, 7)]
    [InlineData(0, 1)]
    [InlineData(-3, 1)]
    public async Task Die_Zahl_der_Tage_ist_begrenzt(int asked, int delivered)
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);

        var days = await spa.GetAsync<List<CalendarDay>>($"/api/locations/{spa.Location.Id}/calendar/days?date={TestSpa.Monday:yyyy-MM-dd}&days={asked}", Ct);

        Assert.Equal(Enumerable.Range(0, delivered).Select(TestSpa.Monday.AddDays), days.Select(d => d.Date));
    }

    [Fact]
    public async Task Fremder_Standort_ist_verboten_und_unbekannter_nicht_gefunden()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var salzburg = await spa.CreateLocationAsync("Salzburg", [DayOfWeek.Monday], Ct);
        using var manager = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Manager, [salzburg.Id]);

        var own = await manager.GetAsync($"/api/locations/{salzburg.Id}/calendar/days?date={TestSpa.Monday:yyyy-MM-dd}&days=7", Ct);
        var other = await manager.GetAsync($"/api/locations/{spa.Location.Id}/calendar/days?date={TestSpa.Monday:yyyy-MM-dd}&days=7", Ct);
        var unknown = await spa.Client.GetAsync($"/api/locations/{Guid.NewGuid()}/calendar/days?date={TestSpa.Monday:yyyy-MM-dd}&days=7", Ct);

        Assert.Equal(HttpStatusCode.OK, own.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, other.StatusCode);
        Assert.NotEqual(HttpStatusCode.OK, unknown.StatusCode);
    }

    /// <summary>Feld für Feld: jeder Tag der Spanne ist als JSON genau die Antwort des Abrufs je Tag.</summary>
    private static async Task AssertSameAsSingleDaysAsync(TestSpa spa, DateOnly from, int count)
    {
        var range = await spa.Client.GetFromJsonAsync<JsonElement>($"/api/locations/{spa.Location.Id}/calendar/days?date={from:yyyy-MM-dd}&days={count}", Ct);
        Assert.Equal(count, range.GetArrayLength());
        for (var i = 0; i < count; i++)
        {
            var single = await spa.Client.GetFromJsonAsync<JsonElement>($"/api/locations/{spa.Location.Id}/calendar?date={from.AddDays(i):yyyy-MM-dd}", Ct);
            Assert.Equal(single.GetRawText(), range[i].GetRawText());
        }
    }
}
