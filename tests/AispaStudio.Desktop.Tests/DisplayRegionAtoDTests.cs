using System.Globalization;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels;

namespace AispaStudio.Desktop.Tests;

/// <summary>
/// Datumstexte der Anzeige folgen der Region (T-490, Paket 4a): Stichproben aus Kalender, Serie, Kundenkarte, Geburtstag und Verlauf.
/// Läuft für sich, weil die Tests die gemeinsame Region umschalten.
/// </summary>
[Collection(LanguageAlone.Name)]
public sealed class DisplayRegionAtoDTests
{
    private static readonly DateOnly Friday = new(2027, 3, 5);

    [Fact]
    public void Kurzdatum_des_Kalenders_und_Serienvorschau_folgen_der_Region()
    {
        var occurrence = new SeriesOccurrence(Friday, new DateTimeOffset(2027, 3, 5, 14, 7, 0, TimeSpan.Zero), null, null, SeriesOccurrenceState.Free, null);
        var row = new SeriesRowViewModel(occurrence, TimeZoneInfo.Utc);

        Assert.Equal("Fr. 5.3.2027", row.DateText);
        WithRegion(new DateRegion("M/d/yyyy"), () =>
        {
            Assert.Equal("Fr. 3/5", DayLayout.ShortDay(Friday));
            Assert.Equal("Fr. 3/5 14:07", DayLayout.ShortDayTime(new DateTimeOffset(2027, 3, 5, 14, 7, 0, TimeSpan.Zero), TimeZoneInfo.Utc));
            Assert.Equal("Fr. 3/5/2027", row.DateText);
        });
        // Jahr zuerst: das kurze Datum unverändert, nicht „2027-3-5“.
        WithRegion(new DateRegion("yyyy-MM-dd"), () => Assert.Equal("Fr. 2027-03-05", row.DateText));
    }

    [Fact]
    public void Kundenkarte_Geburtstag_und_Verlauf_schreiben_das_Datum_der_Region()
    {
        WithRegion(new DateRegion("M/d/yyyy"), () =>
        {
            Assert.Equal("3/5", CustomersViewModel.ShortDate(Friday, new DateOnly(2027, 8, 1)));
            Assert.Equal("3/5/2027", CustomersViewModel.ShortDate(Friday, new DateOnly(2028, 1, 1)));
            Assert.Equal("Geburtstag am 03/04", BirthdayText.Line(new GuestBirthday(new(2027, 3, 4), 3, 37, 36)));
            Assert.EndsWith(" 03/05, 14:07", ActivityRow.StartText(new DateTime(2027, 3, 5, 14, 7, 0)), StringComparison.Ordinal);
        });
    }

    private static void WithRegion(ISystemRegion other, Action check)
    {
        var region = SystemRegion.Default;
        var culture = CultureInfo.CurrentCulture;
        try
        {
            SystemRegion.Default = other;
            CultureInfo.CurrentCulture = DisplayFormats.Current.ThreadCulture;
            check();
        }
        finally
        {
            SystemRegion.Default = region;
            CultureInfo.CurrentCulture = culture;
        }
    }

    private sealed record DateRegion(string ShortDatePattern) : ISystemRegion
    {
        public string DecimalSeparator => ".";

        public string GroupSeparator => ",";
    }
}
