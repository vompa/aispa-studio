using AispaStudio.Contracts;

namespace AispaStudio.Api.Tests;

public sealed class RegisterCodesTests
{
    [Theory]
    [InlineData("WIEN-1", FiscalCountry.AT, "^[1-9][0-9]{5}$")]
    [InlineData("BASEL-1", FiscalCountry.CH, "^[1-9][0-9]{5}$")]
    [InlineData("BERLIN-1", FiscalCountry.DE, "^BERLIN-1-[0-9a-f]{32}$")]
    [InlineData("EMPFANG-HAUPTHAUS-ERDGESCHOSS-LINKS", FiscalCountry.AT, "^[1-9][0-9]{5}$")]
    [InlineData("EMPFANG-HAUPTHAUS-ERDGESCHOSS-LINKS", FiscalCountry.DE, "^EMPFANG-HAUPTHAUS-[0-9a-f]{32}$")]
    public void Gleicher_Kurzname_ergibt_verschiedene_Kennungen_die_in_TSE_und_DATEV_passen(string code, FiscalCountry country, string expected)
    {
        // Kurz nacheinander angelegt: Der Anfang der beiden GUIDs ist gleich, erst das Ende trennt sie.
        var (first, second) = (Guid.CreateVersion7(), Guid.CreateVersion7());
        var (here, there) = (RegisterCodes.FiscalId(code, first, country), RegisterCodes.FiscalId(code, second, country));

        Assert.Matches(expected, here);
        Assert.InRange(here.Length, 1, 50);
        Assert.NotEqual(here, there);
        Assert.NotEqual(RegisterCodes.DocumentPrefix(code, here), RegisterCodes.DocumentPrefix(code, there));
        Assert.InRange($"{RegisterCodes.DocumentPrefix(code, here)}-{999_999_999}".Length, 1, 36);
    }

    [Fact]
    public void Vorsatz_der_Belegnummer_ist_die_Kassennummer_oder_der_Kurzname_mit_acht_Zeichen_der_GUID()
    {
        Assert.Equal("482913", RegisterCodes.DocumentPrefix("WIEN-1", "482913"));
        Assert.Equal("WIEN-1-K7M4QX", RegisterCodes.DocumentPrefix("WIEN-1", "WIEN-1-K7M4QX"));
        Assert.Equal("BERLIN-1-A84E6B07", RegisterCodes.DocumentPrefix("BERLIN-1", "BERLIN-1-019b5d3c7e427a109c3e52f1a84e6b07"));
    }

    [Theory]
    [InlineData("482913", "482913-1842", "WIEN-1 (482913)")]
    [InlineData("WIEN-1-K7M4QX", "wien-1-k7m4qx-1842", "WIEN-1-K7M4QX")]
    [InlineData("WIEN-1", "Rechnung Nr. WIEN-1-1842", "WIEN-1")]
    public void Alle_Formen_der_Kassen_ID_bleiben_suchbar_und_unterscheidbar(string fiscalId, string invoice, string distinct)
    {
        Assert.Equal(1842, RegisterCodes.ReceiptNumber(invoice, "WIEN-1", fiscalId));
        Assert.Equal(distinct, RegisterCodes.DistinctName("WIEN-1", fiscalId));
    }
}
