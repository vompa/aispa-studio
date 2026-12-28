using AispaStudio.Api.Stock;

namespace AispaStudio.Api.Tests;

/// <summary>Hauseigene Lagercodes: Format und Prüfziffer (T-307).</summary>
public sealed class StockCodesTests
{
    [Fact]
    public void Given_Laufnummer_1_When_formatiert_Then_stimmen_die_nachgerechneten_Codes()
    {
        Assert.Equal("2010000000014", StockCodes.Format(StockCodeKind.Sale, 1));
        Assert.Equal("2050000000010", StockCodes.Format(StockCodeKind.Material, 1));
        Assert.True(StockCodes.IsInternal(StockCodes.Format(StockCodeKind.Sale, StockCodes.MaxSequence)));
    }

    [Theory]
    [InlineData("4006381333931", true)]
    [InlineData("4006381333932", false)]
    [InlineData("96385074", true)]
    [InlineData("036000291452", true)]
    [InlineData("00012345678905", true)]
    [InlineData("40063813339", false)]
    [InlineData("400638133393x", false)]
    public void Given_ein_Code_When_die_Prüfziffer_geprüft_wird_Then_gilt_GS1_Modulo_10(string code, bool valid)
    {
        Assert.Equal(valid, StockCodes.IsValidCheckDigit(code));
    }

    [Fact]
    public void Given_ungültige_Laufnummern_und_fremde_Codes_When_geprüft_Then_werden_sie_abgelehnt()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => StockCodes.Format(StockCodeKind.Sale, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => StockCodes.Format(StockCodeKind.Sale, StockCodes.MaxSequence + 1));
        Assert.False(StockCodes.IsInternal("4006381333931"));
        Assert.False(StockCodes.IsInternal("2010000000015"));
        Assert.False(StockCodes.IsInternal("201000000001"));
    }
}
