using System.Globalization;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels;

namespace AispaStudio.Desktop.Tests;

/// <summary>
/// Angezeigte Texte folgen der Region (T-490): Unter einer Region mit „M/d/yyyy“ und Dezimalpunkt steht der 5. März als „3/5“.
/// Läuft für sich, weil die Tests die gemeinsame Region und die Kultur des Threads umschalten.
/// </summary>
[Collection(LanguageAlone.Name)]
public sealed class DisplayRegionEtoZTests
{
    private static readonly DateOnly Day = new(2027, 3, 5);

    [Fact]
    public void Datumstexte_stehen_in_der_Reihenfolge_der_Region() => InAmericanRegion(() =>
    {
        var holidays = new CalendarDayFact(Guid.NewGuid(), SubscriptionKind.SchoolHoliday, "Semesterferien", Day.AddDays(-7), Day, "Abo", TestData.At(10));

        Assert.Equal("Fr 03/05", TrendBars.MarkerText(new TrendBar("", 1, "", Day)));
        Assert.Equal("Semesterferien bis 3/5", SubscriptionTexts.WithUntil(holidays, Day.AddDays(-4)));
        Assert.Equal("Semesterferien bis 3/5/2027", SubscriptionTexts.WithUntil(holidays, new DateOnly(2026, 12, 30)));
        var title = ManagementReportViewModel.DocumentSourceFor(TestData.Location, new DateOnly(2027, 2, 1), Day, CompareChoice.For()[0], withAi: false).Title;
        Assert.Contains("2/1/2027", title, StringComparison.Ordinal);
        Assert.Contains("3/5/2027", title, StringComparison.Ordinal);
    });

    [Fact]
    public void Stunden_tragen_das_Dezimalzeichen_der_Region() => InAmericanRegion(() => Assert.Equal("7.5", TimeDayEditorViewModel.Hours(7.5)));

    private static void InAmericanRegion(Action test)
    {
        var culture = CultureInfo.CurrentCulture;
        try
        {
            SystemRegion.Default = new AmericanRegion();
            CultureInfo.CurrentCulture = DisplayFormats.Current.ThreadCulture;
            test();
        }
        finally
        {
            SystemRegion.Default = TestRegion.Fixed;
            CultureInfo.CurrentCulture = culture;
        }
    }

    private sealed class AmericanRegion : ISystemRegion
    {
        public string ShortDatePattern => "M/d/yyyy";

        public string DecimalSeparator => ".";

        public string GroupSeparator => ",";
    }
}
