using AispaStudio.Desktop.ViewModels;

namespace AispaStudio.Desktop.Tests;

public sealed class PostalAddressPartsTests
{
    [Theory]
    [InlineData("Ringstraße 1\n1010 Wien", "", "Ringstraße 1", "1010", "Wien", "")]
    [InlineData("Hauptplatz 3, 8010 Graz", "", "Hauptplatz 3", "8010", "Graz", "")]
    [InlineData("Beispiel GmbH\nRingstraße 1\n10115 Berlin\nDeutschland", "Beispiel GmbH", "Ringstraße 1", "10115", "Berlin", "Deutschland")]
    [InlineData("Rue du Lac 5\nCH-1000 Lausanne", "", "Rue du Lac 5", "1000", "Lausanne", "Schweiz")]
    [InlineData("Marienplatz 1\nD-80331 München", "", "Marienplatz 1", "80331", "München", "Deutschland")]
    [InlineData("Ring 1\nA-1010 Wien\nÖsterreich", "", "Ring 1", "1010", "Wien", "Österreich")]
    [InlineData("Rue 1\nXY-1000 Ort", "", "Rue 1", "XY-1000", "Ort", "")]
    [InlineData("1010 Wien", "", "", "1010", "Wien", "")]
    public void Freitext_wird_in_Zusatz_Strasse_PLZ_Ort_und_Land_zerlegt(string text, string extra, string street, string postalCode, string city, string country) =>
        Assert.Equal(new PostalAddressParts(extra, street, postalCode, city, country), PostalAddressParts.Parse(text));

    [Fact]
    public void Ohne_erkennbare_PLZ_bleibt_der_ganze_Text_in_der_Strasse_und_nichts_geht_verloren()
    {
        var parts = PostalAddressParts.Parse("Postfach 12\nWien");

        Assert.Equal(PostalAddressParts.Empty with { Street = "Postfach 12, Wien" }, parts);
        Assert.Equal(PostalAddressParts.Empty, PostalAddressParts.Parse("  \n "));
    }

    [Fact]
    public void Mehrere_Zeilen_vor_der_Strasse_werden_nicht_mit_Komma_verbunden_zerlegt_sondern_stehen_ganz_in_der_Strasse()
    {
        var parts = PostalAddressParts.Parse("Beispiel GmbH\nAbteilung 4\nRingstraße 1\n10115 Berlin\nDeutschland");

        Assert.Equal(PostalAddressParts.Empty with { Street = "Beispiel GmbH, Abteilung 4, Ringstraße 1, 10115 Berlin, Deutschland" }, parts);
    }

    [Fact]
    public void Zusammengesetzt_entfallen_leere_Zeilen_und_Zerlegen_gibt_denselben_Text_zurueck()
    {
        var parts = new PostalAddressParts("", "Ringstraße 1", "1010", "Wien", " ");

        Assert.Equal("Ringstraße 1\n1010 Wien", parts.ToText());
        Assert.Equal(parts.ToText(), PostalAddressParts.Parse(parts.ToText()).ToText());
        Assert.Equal("Top 4\nRingstraße 1\n1010 Wien\nÖsterreich", new PostalAddressParts("Top 4", "Ringstraße 1", "1010", "Wien", "Österreich").ToText());
    }
}
