using System.Globalization;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.ViewModels;

namespace AispaStudio.Desktop.Tests;

/// <summary>Datum als Datenwert an den Server (T-490): ISO 8601, egal welche Kultur der Thread hat.</summary>
public sealed class WireFormatTests
{
    [Theory]
    [InlineData("th-TH")]
    [InlineData("fa-IR")]
    [InlineData("ar-SA")]
    public void Das_Datum_bleibt_ISO_bei_anderem_Kalender(string culture)
    {
        var before = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);

            Assert.Equal("2026-03-05", WireFormat.Date(new DateOnly(2026, 3, 5)));
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    [Fact]
    public void Der_Pfad_der_Tagesliste_der_Kassa_bleibt_ISO_bei_anderem_Kalender()
    {
        var before = CultureInfo.CurrentCulture;
        try
        {
            // Thailändischer Kalender (Jahr 2569): en-US würde hier nichts beweisen.
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("th-TH");
            var location = Guid.Parse("11111111-2222-3333-4444-555555555555");

            Assert.Equal($"api/pos/locations/{location}/day-list?date=2026-12-27", PosViewModel.DayListPath(location, new DateOnly(2026, 12, 27)));
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }
}
