using AispaStudio.Desktop.ViewModels;

namespace AispaStudio.Desktop.Tests;

public sealed class CountryNamesTests
{
    [Fact]
    public void Ländername_kommt_aus_der_festen_Liste_ein_unbekannter_Code_bleibt_sichtbar_und_nur_leer_ergibt_nichts()
    {
        Assert.Equal(("Österreich", "Deutschland", "Schweiz"), (CountryNames.NameOf("AT"), CountryNames.NameOf(" de "), CountryNames.NameOf("ch")));
        Assert.Equal(("", "", ""), (CountryNames.NameOf(""), CountryNames.NameOf(null), CountryNames.NameOf("1")));
        Assert.Equal(("GB", "US"), (CountryNames.NameOf("gb"), CountryNames.NameOf(" US ")));
    }
}
