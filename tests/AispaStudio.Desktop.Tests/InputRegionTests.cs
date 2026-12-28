using System.Globalization;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels;

namespace AispaStudio.Desktop.Tests;

/// <summary>
/// Zahl und Geld in Eingabefeldern (T-490): Was die App in ein Feld schreibt, trägt die Zeichen der Region, und der Leser des Felds liest es zurück.
/// Läuft für sich, weil die Tests die gemeinsame Region umschalten.
/// </summary>
[Collection(LanguageAlone.Name)]
public sealed class InputRegionTests
{
    private static readonly NumberRules TwoPlaces = new(DecimalPlaces: 2);

    private static readonly NumberRules FourPlaces = new(DecimalPlaces: 4);

    private static readonly ISystemRegion American = new OtherRegion(".", ",");

    [Theory]
    [InlineData("Zahl", "1234.5", "1.234,5", "1,234.5")]
    [InlineData("Zahl", "1000000", "1.000.000", "1,000,000")]
    [InlineData("Betrag", "1234.5", "1.234,50", "1,234.50")]
    [InlineData("Betrag", "1000000", "1.000.000,00", "1,000,000.00")]
    [InlineData("Betrag EUR", "1234.5", "1234,50", "1234.50")]
    [InlineData("Betrag EUR", "1000000", "1000000,00", "1000000.00")]
    [InlineData("Betrag CHF", "1234.5", "1234.50", "1234.50")]
    [InlineData("Betrag CHF", "1000000", "1000000.00", "1000000.00")]
    [InlineData("Lagermenge", "1234.5", "1234,5", "1234.5")]
    [InlineData("Einstandspreis", "0.1234", "0,1234", "0.1234")]
    [InlineData("Rabatt Kunde", "12.5", "12,5", "12.5")]
    [InlineData("Rabatt Kassa", "12.5", "12,5", "12.5")]
    [InlineData("Aktion", "12.5", "12,5", "12.5")]
    [InlineData("KI-Limit", "1000000", "1.000.000", "1,000,000")]
    [InlineData("Urlaub", "24.5", "24,5", "24.5")]
    [InlineData("Urlaub", "1234.5", "1234,5", "1234.5")]
    public void Jeder_Schreiber_nimmt_die_Zeichen_der_Region_und_sein_Leser_liest_den_Text_zurueck(string field, string number, string fixedText, string americanText)
    {
        var value = decimal.Parse(number, CultureInfo.InvariantCulture);
        var (write, read) = Field(field);

        Assert.Equal(fixedText, write(value));
        Assert.Equal(value, read(fixedText));
        try
        {
            SystemRegion.Default = American;

            Assert.Equal(americanText, write(value));
            Assert.Equal(value, read(americanText));
        }
        finally
        {
            SystemRegion.Default = TestRegion.Fixed;
        }
    }

    [Theory]
    // Feste Region: was die Felder bisher angenommen und abgelehnt haben.
    [InlineData(false, "Rabatt Kunde", "12,5", "12.5")]
    [InlineData(false, "Rabatt Kunde", "12,5 %", "12.5")]
    // Ein Leerzeichen zwischen Ziffern gilt nur in Dreiergruppen (Korrektur K3: auch im Rabatt der Kundenkarte).
    [InlineData(false, "Rabatt Kunde", "1 2", null)]
    [InlineData(false, "Rabatt Kunde", "1%2", null)]
    [InlineData(false, "Rabatt Kassa", "10 %", "10")]
    [InlineData(false, "Rabatt Kassa", "1%5", null)]
    [InlineData(false, "Rabatt Kunde", "12,3 4 %", null)]
    [InlineData(false, "Rabatt Kunde", "12,5\u202F%", "12.5")]
    [InlineData(false, "Rabatt Kunde", "12,5\u2009%", "12.5")]
    [InlineData(false, "Rabatt Kunde", "1.5", null)]
    [InlineData(false, "KI-Limit", "1.000.000", "1000000")]
    [InlineData(false, "KI-Limit", "1,5", null)]
    [InlineData(false, "Urlaub", "24.5", "24.5")]
    [InlineData(false, "Aktion", "5.00", "5")]
    [InlineData(false, "Lagermenge", "1\u00A0250", "1250")]
    // Eine Gruppe mit führender Null ist keine Tausendergruppierung.
    [InlineData(false, "Betrag", "0.125", null)]
    [InlineData(false, "Betrag", "00.125", null)]
    [InlineData(false, "Zahl", "0.125", null)]
    [InlineData(false, "Zahl mit vier Stellen", "0.125", null)]
    [InlineData(false, "Zahl", "1.250", "1250")]
    [InlineData(false, "Betrag", "1.250", "1250")]
    [InlineData(false, "Betrag", "0.5", "0.5")]
    [InlineData(true, "Betrag", "0,125", null)]
    [InlineData(true, "Zahl", "0,125", null)]
    // US-Schreibweise: dieselbe Duldung, mit vertauschten Zeichen.
    [InlineData(true, "Betrag", "12,5", null)]
    [InlineData(true, "Betrag", "1,234.56", "1234.56")]
    [InlineData(true, "Betrag", "1.234", null)]
    [InlineData(true, "Betrag", "1,23.50", null)]
    [InlineData(true, "Zahl", "1,234.5", "1234.5")]
    [InlineData(true, "Zahl", "12,5", null)]
    [InlineData(true, "Rabatt Kunde", "12,5", null)]
    [InlineData(true, "KI-Limit", "1.5", null)]
    [InlineData(true, "Urlaub", "24,5", null)]
    [InlineData(true, "Lagermenge", "2,5", null)]
    public void Die_Leser_dulden_in_jeder_Region_dasselbe_mit_den_Zeichen_der_Region(bool american, string field, string input, string? number)
    {
        decimal? expected = number is null ? null : decimal.Parse(number, CultureInfo.InvariantCulture);
        try
        {
            if (american)
            {
                SystemRegion.Default = American;
            }

            Assert.Equal(expected, Field(field).Read(input));
        }
        finally
        {
            SystemRegion.Default = TestRegion.Fixed;
        }
    }

    [Theory]
    // Dezimalkomma mit geschütztem Leerzeichen als Tausenderzeichen: so liefert .NET de-AT.
    [InlineData(",", "\u00A0", "Betrag CHF", "50", "50.00")]
    [InlineData(",", "\u00A0", "Betrag CHF", "1234.5", "1234.50")]
    [InlineData(",", "\u00A0", "Betrag EUR", "1234.5", "1234,50")]
    [InlineData(",", "\u00A0", "Betrag", "1234.5", "1\u00A0234,50")]
    // Dezimalpunkt mit Apostroph wie in der Schweiz.
    [InlineData(".", "’", "Betrag CHF", "1234.5", "1234.50")]
    [InlineData(".", "’", "Betrag EUR", "1234.5", "1234.50")]
    [InlineData(".", "’", "Betrag", "1234.5", "1’234.50")]
    public void Betragstexte_in_Franken_und_Euro_bleiben_in_Regionen_mit_anderem_Tausenderzeichen_lesbar(string decimalSign, string groupSign, string field, string number, string text)
    {
        var value = decimal.Parse(number, CultureInfo.InvariantCulture);
        var (write, read) = Field(field);
        try
        {
            SystemRegion.Default = new OtherRegion(decimalSign, groupSign);

            Assert.Equal(text, write(value));
            Assert.Equal(value, read(text));
        }
        finally
        {
            SystemRegion.Default = TestRegion.Fixed;
        }
    }

    // Ein Leser für Beträge: Was das Betragsfeld ablehnt, liest auch die Kassa nicht (null), sonst rechnete sie mit einem anderen Wert als dem angezeigten.
    [Theory]
    [InlineData(",", ".", "12'50", null)]
    [InlineData(",", ".", "1'5", null)]
    [InlineData(",", ".", "1’234.50", null)]
    [InlineData(",", ".", "1.234,50", "1234.5")]
    [InlineData(",", ".", "1 234,50", "1234.5")]
    [InlineData(",", ".", "0.125", null)]
    [InlineData(",", ".", "12,50", "12.5")]
    [InlineData(",", ".", "12.50", "12.5")]
    [InlineData(",", ".", "", "0")]
    [InlineData(".", "’", "12'50", null)]
    [InlineData(".", "’", "1'5", null)]
    [InlineData(".", "’", "1’234.50", "1234.5")]
    [InlineData(".", "’", "1'234.50", "1234.5")]
    [InlineData(".", "’", "1.234,50", null)]
    [InlineData(".", "’", "1 234,50", null)]
    [InlineData(".", "’", "0.125", null)]
    [InlineData(".", "’", "12,50", null)]
    [InlineData(".", "’", "12.50", "12.5")]
    [InlineData(".", "’", "", "0")]
    public void Die_Kassa_liest_einen_Betrag_wie_das_Betragsfeld(string decimalSign, string groupSign, string input, string? number)
    {
        decimal? expected = number is null ? null : decimal.Parse(number, CultureInfo.InvariantCulture);
        try
        {
            SystemRegion.Default = new OtherRegion(decimalSign, groupSign);
            var field = MoneyInputParser.Parse(input);

            Assert.Equal(expected, Money.ParseInput(input));
            Assert.Equal(expected, field.IsEmpty ? 0 : field.Value);
        }
        finally
        {
            SystemRegion.Default = TestRegion.Fixed;
        }
    }

    [Theory]
    [InlineData(",", ".")]
    [InlineData(".", "’")]
    public async Task Kassa_sperrt_Bezahlen_bei_einem_Betrag_mit_Apostroph_statt_mit_1250_zu_rechnen(string decimalSign, string groupSign)
    {
        var api = new StubApi()
            .On("GET /api/locations", new List<LocationDto> { SpaSample.Vienna })
            .On("GET /api/pos/registers", new List<CashRegisterDto> { SpaSample.Register })
            .On("GET /api/pos/articles", SpaSample.Articles)
            .On($"GET /api/pos/locations/{SpaSample.LocationId}/day-list?date=2026-10-19", SpaSample.DayList())
            .On($"GET /api/pos/registers/{SpaSample.Register.Id}/bills", new List<BillDto>())
            .On("POST /api/pos/bills", SpaSample.Bill());
        try
        {
            SystemRegion.Default = new OtherRegion(decimalSign, groupSign);
            var pos = new PosViewModel(api.Client(), new SampleTime());
            await pos.InitializeAsync(SpaSample.LocationId);
            await pos.AddAppointmentAsync(SpaSample.Paying);
            Assert.InRange(pos.Bill!.Open, 12.51m, 1249.99m);

            // Das Betragsfeld zeigt bei „12'50“ einen Fehler und meldet den Text unverändert.
            pos.Payments.First(p => p.Method == PaymentMethod.Cash).Amount = "12'50";

            Assert.Equal(Translations.German.Translate(TextKeys.Keys.Pos.View.CoverText), pos.CoverText);
            Assert.Equal("", pos.ChangeText);
            Assert.False(pos.CanPay);
            Assert.False(pos.PayCommand.CanExecute(null));
        }
        finally
        {
            SystemRegion.Default = TestRegion.Fixed;
        }
    }

    // Die Limits lesen wie das Zahlenfeld: dieselben Schreibweisen, und „1.5“ ist keine 15.
    [Theory]
    [InlineData(",", ".", "50.000", "50000")]
    [InlineData(",", ".", "1.000.000", "1000000")]
    [InlineData(",", ".", "50 000", "50000")]
    [InlineData(",", ".", "1.5", null)]
    [InlineData(",", ".", "1,5", null)]
    [InlineData(",", ".", "-5", null)]
    [InlineData(".", "’", "50’000", "50000")]
    [InlineData(".", "’", "50'000", "50000")]
    [InlineData(".", "’", "50 000", "50000")]
    [InlineData(".", "\u00A0", "50 000", "50000")]
    [InlineData(".", "\u00A0", "50\u00A0000", "50000")]
    [InlineData(".", "\u00A0", "50'000", null)]
    public void KI_Limit_liest_dieselben_Schreibweisen_wie_das_Zahlenfeld(string decimalSign, string groupSign, string input, string? number)
    {
        long? expected = number is null ? null : long.Parse(number, CultureInfo.InvariantCulture);
        try
        {
            SystemRegion.Default = new OtherRegion(decimalSign, groupSign);

            Assert.Equal(expected, AiViewModel.TryNumber(input, out var limit) ? limit : null);
            Assert.Equal(expected, (long?)NumberInputParser.TryParse(input));
        }
        finally
        {
            SystemRegion.Default = TestRegion.Fixed;
        }
    }

    [Fact]
    public Task Sofortueberweisung_ab_1000_Euro_behaelt_die_Zahlungsdaten_wenn_das_Betragsfeld_seinen_Text_meldet() => ViewTests.Session.Dispatch(() =>
    {
        var entry = new PaymentEntry(PaymentMethod.InstantTransfer, () => { }) { Amount = Money.Input(1234.5m) };
        var transfer = new InstantTransferQr("BCD\n002\n1\nSCT\n\nDay-Spa Wien GmbH\nAT611904300234573201\nEUR1234.50", 1234.5m, "AT61 1904 3002 3457 3201", "Day-Spa Wien GmbH");
        entry.Transfer = transfer;

        // Beim Verlassen meldet das Betragsfeld seinen Anzeigetext, ab 1.000 mit Tausenderzeichen: derselbe Betrag, anderer Text.
        entry.Amount = MoneyInputParser.Format(1234.5m);
        Assert.NotNull(entry.Transfer);

        entry.Amount = "1.234,00";
        Assert.Null(entry.Transfer);

        // Ein geleertes oder unlesbares Feld passt zu keinen Zahlungsdaten, auch nicht zu solchen über 0,00.
        foreach (var (amount, cleared) in new[] { (1234.5m, ""), (1234.5m, " "), (1234.5m, "12x"), (0m, ""), (0m, " ") })
        {
            entry.Amount = Money.Input(amount);
            entry.Transfer = transfer with { Amount = amount };
            entry.Amount = cleared;
            Assert.True(entry.Transfer is null, $"Betrag {amount}, Feldtext „{cleared}“");
        }

        entry.Amount = "0,00";
        entry.Transfer = transfer with { Amount = 0m };
        entry.Amount = "0";
        Assert.NotNull(entry.Transfer);
    }, CancellationToken.None);

    [Fact]
    public void Urlaubstage_der_Anzeige_tragen_das_Dezimalzeichen_der_Region_wie_das_Feld()
    {
        Assert.Equal(("24,5 Tage", "24,5"), (LeaveAccountViewModel.Days(24.5m), LeaveAccountViewModel.Format(24.5m)));
        try
        {
            SystemRegion.Default = American;

            Assert.Equal(("24.5 Tage", "24.5"), (LeaveAccountViewModel.Days(24.5m), LeaveAccountViewModel.Format(24.5m)));
        }
        finally
        {
            SystemRegion.Default = TestRegion.Fixed;
        }
    }

    [Fact]
    public void Platzhalter_und_Meldungen_des_Betragsfelds_nennen_ihr_Beispiel_in_den_Zeichen_der_Region()
    {
        Assert.Equal(
            ["z. B. 12,50", "z. B. 50,00", "0,00", "Bitte einen Betrag wie 12,50 eingeben.", "Der Betrag fehlt. Bitte wie 12,50 eingeben."],
            Examples());
        try
        {
            SystemRegion.Default = American;

            Assert.Equal(
                ["z. B. 12.50", "z. B. 50.00", "0.00", "Bitte einen Betrag wie 12.50 eingeben.", "Der Betrag fehlt. Bitte wie 12.50 eingeben."],
                Examples());
        }
        finally
        {
            SystemRegion.Default = TestRegion.Fixed;
        }

        static string?[] Examples() =>
            [MoneyField.ExampleText(12.5m), MoneyField.ExampleText(50m), MoneyField.ZeroText, MoneyInputParser.Parse("abc").Error, MoneyInputParser.MissingError(Translations.German)];
    }

    // T-505: „1.250“ las das Lager still als 1,25. Spalten: Mengenfelder (Lager, Aktionen, Urlaubskonto), Betragsfeld; null ist der Fehler am Feld.
    [Theory]
    // Deutsch (Österreich und Deutschland): Dezimalkomma, Tausenderpunkt.
    [InlineData(",", ".", "1.250", "1250", "1250")]
    [InlineData(",", ".", "1.250,5", "1250.5", "1250.5")]
    [InlineData(",", ".", "1,25", "1.25", "1.25")]
    [InlineData(",", ".", "1.25", "1.25", "1.25")]
    [InlineData(",", ".", "12.50", "12.5", "12.5")]
    [InlineData(",", ".", "1\u00A0250", "1250", "1250")]
    [InlineData(",", ".", "1,250", "1.25", null)]
    [InlineData(",", ".", "0.125", "0.125", null)]
    [InlineData(",", ".", "1250.000", null, null)]
    [InlineData(",", ".", "01.250", null, null)]
    [InlineData(",", ".", "1.25,5", null, null)]
    [InlineData(",", ".", "12 50", null, null)]
    // Deutsch (Österreich), wie .NET es ohne Windows liefert: Tausenderzeichen ist ein geschütztes Leerzeichen.
    [InlineData(",", "\u00A0", "1.250", null, null)]
    [InlineData(",", "\u00A0", "1\u202F250", "1250", "1250")]
    // Deutsch (Schweiz): Dezimalpunkt, Apostroph.
    [InlineData(".", "’", "1.250", "1.25", null)]
    [InlineData(".", "’", "1.250,5", null, null)]
    [InlineData(".", "’", "1,25", "1.25", null)]
    [InlineData(".", "’", "1,250", null, null)]
    [InlineData(".", "’", "1.25", "1.25", "1.25")]
    [InlineData(".", "’", "12.50", "12.5", "12.5")]
    [InlineData(".", "’", "1\u00A0250", "1250", "1250")]
    [InlineData(".", "’", "1'250", "1250", "1250")]
    // Englisch (USA): Dezimalpunkt, Komma als Tausenderzeichen.
    [InlineData(".", ",", "1.250", "1.25", null)]
    [InlineData(".", ",", "1.250,5", null, null)]
    [InlineData(".", ",", "1,250", "1250", "1250")]
    [InlineData(".", ",", "1,25", null, null)]
    [InlineData(".", ",", "1,5", null, null)]
    [InlineData(".", ",", "1.25", "1.25", "1.25")]
    [InlineData(".", ",", "12.50", "12.5", "12.5")]
    [InlineData(".", ",", "1\u00A0250", "1250", "1250")]
    public void Tausenderzeichen_werden_nie_als_Dezimalzeichen_geraten(string decimalSign, string groupSign, string input, string? quantity, string? money)
    {
        try
        {
            SystemRegion.Default = new OtherRegion(decimalSign, groupSign);

            Assert.Equal(
                (Value(quantity), Value(quantity), Value(quantity), Value(money)),
                (Field("Lagermenge").Read(input), Field("Aktion").Read(input), Field("Urlaub").Read(input), Field("Betrag").Read(input)));
        }
        finally
        {
            SystemRegion.Default = TestRegion.Fixed;
        }

        static decimal? Value(string? text) => text is null ? null : decimal.Parse(text, CultureInfo.InvariantCulture);
    }

    [Theory]
    [InlineData(",", ".")]
    [InlineData(",", "\u00A0")]
    [InlineData(".", "’")]
    [InlineData(".", ",")]
    public void Eine_angezeigte_Menge_liest_das_Feld_als_denselben_Wert_zurueck(string decimalSign, string groupSign)
    {
        try
        {
            SystemRegion.Default = new OtherRegion(decimalSign, groupSign);

            foreach (var value in new[] { -1250.5m, 0m, 0.125m, 1.125m, 12.5m, 999m, 1250m, 1234.567m, 1000000m })
            {
                Assert.Equal(value, StockFormat.Parse(StockFormat.Plain(value)));
                Assert.Equal(value, StockFormat.Parse(StockFormat.Quantity(value)));
                Assert.Equal(value, StockFormat.Parse(StockFormat.Cost(value)));
            }
        }
        finally
        {
            SystemRegion.Default = TestRegion.Fixed;
        }
    }

    private static (Func<decimal, string> Write, Func<string, decimal?> Read) Field(string field) => field switch
    {
        "Zahl" => (v => NumberInputParser.Format(v, TwoPlaces), t => NumberInputParser.TryParse(t, TwoPlaces)),
        "Zahl mit vier Stellen" => (v => NumberInputParser.Format(v, FourPlaces), t => NumberInputParser.TryParse(t, FourPlaces)),
        "Betrag" => (MoneyInputParser.Format, t => MoneyInputParser.TryParse(t)),
        "Betrag EUR" => (v => Money.Input(v), Money.ParseInput),
        "Betrag CHF" => (v => Money.Input(v, "CHF"), Money.ParseInput),
        "Lagermenge" => (StockFormat.Plain, StockFormat.Parse),
        "Einstandspreis" => (StockFormat.Cost, StockFormat.Parse),
        "Rabatt Kunde" => (CustomersViewModel.DiscountInput, CustomersViewModel.ReadDiscount),
        "Rabatt Kassa" => (PosViewModel.DiscountPercentInput, t => NumberInputParser.TryParse(t, PosViewModel.DiscountPercentRules)),
        "Aktion" => (PromotionsViewModel.ValueInput, StockFormat.Parse),
        "KI-Limit" => (v => AiViewModel.Count((long)v), t => AiViewModel.TryNumber(t, out var limit) ? limit : null),
        "Urlaub" => (v => LeaveAccountViewModel.Format(v), t => LeaveAccountViewModel.TryParse(t, out var days) ? days : null),
        _ => throw new ArgumentOutOfRangeException(nameof(field), field, null),
    };

    private sealed class SampleTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => SpaSample.At(11, 40);

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.FindSystemTimeZoneById("Europe/Vienna");
    }

    private sealed class OtherRegion(string decimalSeparator, string groupSeparator) : ISystemRegion
    {
        public string ShortDatePattern => "M/d/yyyy";

        public string DecimalSeparator => decimalSeparator;

        public string GroupSeparator => groupSeparator;
    }
}
