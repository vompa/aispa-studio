using AispaStudio.Contracts;
using AispaStudio.Desktop.ViewModels;

namespace AispaStudio.Desktop.Tests;

/// <summary>Terminkarte und Schließband: was zusätzliche Höhe bekommt und wo die Kapsel einem Termin weicht.</summary>
public sealed class CalendarCardLineTests
{
    private static CalendarItem Card(double height, int lanes = 1, bool affected = false, double factor = 1, string name = "Anna Berger") =>
        new(Guid.NewGuid(), name, "Massage", "10:00–11:00", 0, height, "#000000", AppointmentStatus.NoShow,
            TestData.Appointment(10, TestData.Anna))
        {
            IsAffected = affected,
            Place = new LanePlace(0, lanes),
            LayoutFactor = factor,
        };

    [Fact]
    public void Karte_gibt_Zusatz_und_Umbuchen_eigene_Zeilen_sobald_die_Hoehe_reicht()
    {
        Assert.False(Card(79).DetailOnOwnLine);
        Assert.True(Card(80).DetailOnOwnLine);
        Assert.False(Card(80, factor: 1.25).DetailOnOwnLine);
        Assert.True(Card(100, factor: 1.25).DetailOnOwnLine);

        // Halbe Spaltenbreite: zuerst „Umbuchen“, dann die zweite Zeile des Namens, dann der Zusatz.
        var tight = Card(80, lanes: 2, affected: true);
        Assert.Equal((true, false, Avalonia.Media.TextWrapping.NoWrap), (tight.RebookOnOwnLine, tight.DetailOnOwnLine, tight.TitleWrapping));
        var one = Card(98, lanes: 2, affected: true);
        Assert.Equal((true, false, Avalonia.Media.TextWrapping.Wrap), (one.RebookOnOwnLine, one.DetailOnOwnLine, one.TitleWrapping));
        var two = Card(116, lanes: 2, affected: true);
        Assert.Equal((true, true), (two.RebookOnOwnLine, two.DetailOnOwnLine));
        Assert.False(Card(116, affected: true).RebookOnOwnLine);
        // Ein kurzer Name braucht keine zweite Zeile, der Zusatz rückt nach.
        Assert.True(Card(98, lanes: 2, affected: true, name: "Eva Haas").DetailOnOwnLine);
    }

    [Fact]
    public void Kapsel_der_Raumsperre_steht_in_der_ersten_freien_Luecke()
    {
        var closure = new RoomClosureSpanItem(Guid.NewGuid(), 100, 200, RoomClosureKind.Maintenance, "Wartung", "");

        Assert.Equal(0, closure.WithLabelPlaced([]).LabelOffset);
        // Die Lücke von 150 bis 160 ist zu niedrig, die ab 200 reicht.
        Assert.Equal(100, closure.WithLabelPlaced([(160, 200), (90, 150)]).LabelOffset);
        Assert.Null(closure.WithLabelPlaced([(90, 280)]).LabelOffset);
    }

    [Fact]
    public void Kapsel_des_Schliessbands_weicht_nur_wo_ein_Termin_darunter_liegt()
    {
        var scale = new CalendarScale(DayLayout.PixelsPerMinute, DayLayout.ColumnWidth);
        var band = new ClosureBandItem(Guid.NewGuid(), 100, 400, ClosureKind.Vacation, "Betriebsurlaub", "Betriebsurlaub · Inventur", "", 0);
        CalendarColumn Column(double top)
        {
            var column = new CalendarColumn(Guid.NewGuid(), "Anna", "#000000");
            column.Items.Add(Card(40) with { Top = top });
            return column;
        }

        var empty = new CalendarColumn(Guid.NewGuid(), "Ben", "#000000");
        Assert.True(band.IsLabelCovered([Column(110)], scale));
        Assert.False(band.IsLabelCovered([Column(140)], scale));
        Assert.False(band.IsLabelCovered([Column(40)], scale));
        // Zwei Spalten weiter reicht die Kapsel nicht.
        Assert.False(band.IsLabelCovered([empty, empty, Column(110)], scale));
    }
}
