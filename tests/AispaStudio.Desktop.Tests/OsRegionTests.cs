using System.Globalization;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Services;

namespace AispaStudio.Desktop.Tests;

/// <summary>
/// Die Region des Betriebssystems (T-490): <see cref="OsRegion.From"/> nimmt Datumsmuster und Zeichenpaar aus einer Kultur, fällt bei Unbrauchbarem
/// auf die feste Schreibweise zurück und wirft nie. Läuft für sich, weil ein Test die gemeinsame Region umschaltet.
/// </summary>
[Collection(LanguageAlone.Name)]
public sealed class OsRegionTests
{
    private const string Fallback = "dd.MM.yyyy";

    private static readonly NumberRules FourPlaces = new(DecimalPlaces: 4);

    [Theory]
    [InlineData("dd.MM.yyyy", "dd.MM.yyyy")]
    [InlineData("M/d/yyyy", "M/d/yyyy")]
    [InlineData("yyyy-MM-dd", "yyyy-MM-dd")]
    [InlineData("d.M.yyyy 'г.'", "d.M.yyyy")]
    [InlineData("ddd, M/d/yy", "M/d/yyyy")]
    [InlineData("yyyy. MM. dd.", "yyyy.MM.dd")]
    [InlineData("d. M. yyyy", "d.M.yyyy")]
    [InlineData("\u200Fd/\u200FM/\u200Fyyyy", "d/M/yyyy")]
    [InlineData("g yyyy/M/d", "yyyy/M/d")]
    // „/“ steht im Muster für den Datumstrenner der Kultur.
    [InlineData("d/M/yyyy", "d-M-yyyy", "-")]
    // Unbrauchbar: Monatsname, gemischte Trenner, fehlender Teil, Jahr in der Mitte, leer.
    [InlineData("d MMM yyyy", Fallback)]
    [InlineData("d/M-yyyy", Fallback, "/")]
    [InlineData("MM/yyyy", Fallback)]
    [InlineData("d.yyyy.M", Fallback)]
    [InlineData("", Fallback)]
    public void Das_Datumsmuster_der_Kultur_wird_auf_Tag_Monat_Jahr_mit_einem_Trenner_gebracht_sonst_gilt_die_feste_Schreibweise(
        string pattern, string expected, string? dateSeparator = null)
    {
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.DateTimeFormat.ShortDatePattern = pattern;
        if (dateSeparator is not null)
        {
            culture.DateTimeFormat.DateSeparator = dateSeparator;
        }

        Assert.Equal(expected, OsRegion.From(culture).ShortDatePattern);
    }

    [Theory]
    [InlineData(",", ".", ",", ".")]
    [InlineData(".", ",", ".", ",")]
    [InlineData(".", "’", ".", "’")]
    [InlineData(".", "'", ".", "’")]
    [InlineData(".", "\u202F", ".", "\u00A0")]
    [InlineData(",", "\u2009", ",", "\u00A0")]
    [InlineData(",", " ", ",", "\u00A0")]
    [InlineData(",", "\u00A0", ",", "\u00A0")]
    // Ungültig: gleich, leer, mehrstellig, fremdes Dezimalzeichen, Buchstabe, Vorzeichen.
    [InlineData(",", ",", ",", ".")]
    [InlineData(",", "", ",", ".")]
    [InlineData(",,", ".", ",", ".")]
    [InlineData(",", "..", ",", ".")]
    [InlineData("\u066B", "\u066C", ",", ".")]
    [InlineData("’", ".", ",", ".")]
    [InlineData(",", "x", ",", ".")]
    [InlineData(",", "-", ",", ".")]
    public void Das_Zeichenpaar_kommt_aus_der_Waehrungsschreibweise_und_gilt_nur_als_gueltiges_Paar(string currencyDecimal, string currencyGroup, string decimalSign, string groupSign)
    {
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.NumberFormat.CurrencyDecimalSeparator = currencyDecimal;
        culture.NumberFormat.CurrencyGroupSeparator = currencyGroup;
        // Die Zahlenschreibweise ist ein anderes gültiges Paar: Windows führt für Deutsch (Österreich) bei Zahlen ein Leerzeichen, bei Währung den Punkt.
        (culture.NumberFormat.NumberDecimalSeparator, culture.NumberFormat.NumberGroupSeparator) = currencyDecimal == "." ? (",", ".") : (".", ",");

        var region = OsRegion.From(culture);

        Assert.Equal((decimalSign, groupSign), (region.DecimalSeparator, region.GroupSeparator));
    }

    // Echte Kulturen, nicht geklont. Deutsch (Österreich) ist die Kernaussage: Dort ändert sich nichts.
    [Theory]
    [InlineData("de-AT", "dd.MM.yyyy", ",", ".")]
    [InlineData("de-DE", "dd.MM.yyyy", ",", ".")]
    [InlineData("de-CH", "dd.MM.yyyy", ".", "’")]
    [InlineData("en-US", "M/d/yyyy", ".", ",")]
    public void Echte_Kulturen_ergeben_die_erwartete_Region(string name, string pattern, string decimalSign, string groupSign)
    {
        var region = OsRegion.From(CultureInfo.GetCultureInfo(name));

        Assert.Equal((pattern, decimalSign, groupSign), (region.ShortDatePattern, region.DecimalSeparator, region.GroupSeparator));
    }

    [Fact]
    public void Ohne_Kultur_und_mit_fremdem_Kalender_wirft_nichts_und_Datum_und_Zeichenpaar_fallen_getrennt_zurueck()
    {
        var nothing = OsRegion.From(null);
        Assert.Equal((Fallback, ",", "."), (nothing.ShortDatePattern, nothing.DecimalSeparator, nothing.GroupSeparator));

        // Thailändischer Kalender (Jahr 2569): Das Datum fällt zurück, das Zeichenpaar der Kultur bleibt.
        var thai = (CultureInfo)CultureInfo.GetCultureInfo("th-TH").Clone();
        thai.DateTimeFormat.ShortDatePattern = "d/M/yyyy";
        var buddhist = OsRegion.From(thai);
        Assert.Equal((Fallback, ".", ","), (buddhist.ShortDatePattern, buddhist.DecimalSeparator, buddhist.GroupSeparator));

        // Brauchbares Datum mit unbrauchbarem Zeichenpaar.
        var american = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        american.DateTimeFormat.ShortDatePattern = "M/d/yyyy";
        american.NumberFormat.CurrencyGroupSeparator = ".";
        var mixed = OsRegion.From(american);
        Assert.Equal(("M/d/yyyy", ",", "."), (mixed.ShortDatePattern, mixed.DecimalSeparator, mixed.GroupSeparator));
    }

    // Die feste Liste: kein Wert wird still um den Faktor 10, 100 oder 1000 verfälscht, Mehrdeutiges ist abgelehnt (null).
    // Deutsch (Österreich): jede Zeile wie vor dem Lesen der Region.
    [Theory]
    [InlineData(",", ".", "1,5", "1.5", "1.5")]
    [InlineData(",", ".", "12.50", "12.5", null)]
    [InlineData(",", ".", "12,50", "12.5", "12.5")]
    [InlineData(",", ".", "1.234", "1234", "1234")]
    [InlineData(",", ".", "1.234,56", "1234.56", "1234.56")]
    [InlineData(",", ".", "1'234.50", null, null)]
    [InlineData(",", ".", "1’234.50", null, null)]
    [InlineData(",", ".", "1 234,50", "1234.5", "1234.5")]
    [InlineData(",", ".", "0.125", null, null)]
    [InlineData(",", ".", "1 234", "1234", "1234")]
    // Ein Leerzeichen zwischen Ziffern gilt nur in richtigen Dreiergruppen als Tausenderzeichen: „12 50“ ist nie 1250.
    [InlineData(",", ".", "12 345 678", "12345678", "12345678")]
    [InlineData(",", ".", " 12,50 ", "12.5", "12.5")]
    [InlineData(",", ".", "12 50", null, null)]
    [InlineData(",", ".", "1 2", null, null)]
    [InlineData(",", ".", "250 50", null, null)]
    [InlineData(",", ".", "1 5", null, null)]
    // Deutsch (Schweiz): Dezimalpunkt, Apostroph als Tausenderzeichen; der gerade und der typografische Apostroph gelten gleich.
    [InlineData(".", "’", "1,5", null, null)]
    [InlineData(".", "’", "12.50", "12.5", "12.5")]
    [InlineData(".", "’", "12,50", null, null)]
    [InlineData(".", "’", "1.234", null, "1.234")]
    [InlineData(".", "’", "1.234,56", null, null)]
    [InlineData(".", "’", "1'234.50", "1234.5", "1234.5")]
    [InlineData(".", "’", "1’234.50", "1234.5", "1234.5")]
    [InlineData(".", "’", "1 234,50", null, null)]
    [InlineData(".", "’", "0.125", null, "0.125")]
    // Ein Apostroph ist nie ein Dezimalzeichen.
    [InlineData(".", "’", "1’5", null, null)]
    // Französisch (Schweiz), Währung: Dezimalpunkt, schmales Leerzeichen als Tausenderzeichen. Ein Leerzeichen ist nie ein Dezimalzeichen.
    [InlineData(".", "\u202F", "1,5", null, null)]
    [InlineData(".", "\u202F", "12.50", "12.5", "12.5")]
    [InlineData(".", "\u202F", "12,50", null, null)]
    [InlineData(".", "\u202F", "1.234", null, "1.234")]
    [InlineData(".", "\u202F", "1.234,56", null, null)]
    [InlineData(".", "\u202F", "1'234.50", null, null)]
    [InlineData(".", "\u202F", "1’234.50", null, null)]
    [InlineData(".", "\u202F", "1 234,50", null, null)]
    [InlineData(".", "\u202F", "0.125", null, "0.125")]
    [InlineData(".", "\u202F", "1 234.50", "1234.5", "1234.5")]
    [InlineData(".", "\u202F", "1\u202F234.50", "1234.5", "1234.5")]
    [InlineData(".", "\u202F", "12 50", null, null)]
    // Englisch (USA): Dezimalpunkt, Komma als Tausenderzeichen.
    [InlineData(".", ",", "1,5", null, null)]
    [InlineData(".", ",", "12.50", "12.5", "12.5")]
    [InlineData(".", ",", "12,50", null, null)]
    [InlineData(".", ",", "1.234", null, "1.234")]
    [InlineData(".", ",", "1.234,56", null, null)]
    [InlineData(".", ",", "1'234.50", null, null)]
    [InlineData(".", ",", "1’234.50", null, null)]
    [InlineData(".", ",", "1 234,50", null, null)]
    [InlineData(".", ",", "0.125", null, "0.125")]
    public void Betragsfeld_und_Zahlenfeld_lesen_die_feste_Liste_in_jeder_Region_ohne_einen_Wert_zu_verfaelschen(
        string currencyDecimal, string currencyGroup, string input, string? money, string? number)
    {
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.NumberFormat.CurrencyDecimalSeparator = currencyDecimal;
        culture.NumberFormat.CurrencyGroupSeparator = currencyGroup;
        try
        {
            SystemRegion.Default = OsRegion.From(culture);

            Assert.Equal(Value(money), MoneyInputParser.TryParse(input));
            Assert.Equal(Value(number), NumberInputParser.TryParse(input, FourPlaces));
            // Jede Eingabe der Liste lässt sich tippen; das schmale geschützte Leerzeichen kommt nur aus kopiertem Text.
            var typed = input.Replace("\u202F", "", StringComparison.Ordinal);
            Assert.All(typed, sign => Assert.Contains(sign, MoneyInputParser.AllowedCharacters(allowNegative: false)));
            Assert.All(typed, sign => Assert.Contains(sign, NumberInputParser.AllowedCharacters(FourPlaces)));
        }
        finally
        {
            SystemRegion.Default = TestRegion.Fixed;
        }

        static decimal? Value(string? text) => text is null ? null : decimal.Parse(text, CultureInfo.InvariantCulture);
    }
}
