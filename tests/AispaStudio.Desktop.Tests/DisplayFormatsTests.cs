using System.Globalization;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels;

namespace AispaStudio.Desktop.Tests;

/// <summary>
/// Gemeinsame Formatquellen (T-490): Die Anzeige folgt der Region, Belege und Tagesabschluss dem Standort, die Uhrzeit bleibt „HH:mm“.
/// Läuft für sich, weil ein Test die gemeinsame Region umschaltet.
/// </summary>
[Collection(LanguageAlone.Name)]
public sealed class DisplayFormatsTests
{
    private static readonly DateTime Afternoon = new(2026, 3, 5, 14, 7, 9);

    [Fact]
    public void Die_feste_Region_ergibt_die_bisherigen_Schreibweisen_und_dieselbe_Kultur_wie_bisher()
    {
        var formats = new DisplayFormats(new AustrianRegion());
        var before = CultureInfo.GetCultureInfo("de-AT");

        Assert.Equal("05.03.2026", formats.Date(new DateOnly(2026, 3, 5)));
        Assert.Equal("5.3.", Afternoon.ToString(formats.DayMonthPattern, CultureInfo.InvariantCulture));
        Assert.Equal("05.03.", Afternoon.ToString(formats.PaddedDayMonthPattern, CultureInfo.InvariantCulture));
        Assert.Equal("-1.234,50", (-1234.5m).ToString("#,##0.00", formats.Numbers));
        Assert.Equal("März", Afternoon.ToString("MMMM", DisplayFormats.Names));
        // Die Kultur der Threads darf sich mit der festen Region nicht von de-AT unterscheiden, sonst ändert sich die Anzeige schon jetzt.
        Assert.Equal(Afternoon.ToString(before), Afternoon.ToString(formats.ThreadCulture));
        Assert.Equal(Afternoon.ToString("d", before), Afternoon.ToString("d", formats.ThreadCulture));
        Assert.Equal(Afternoon.ToString("D", before), Afternoon.ToString("D", formats.ThreadCulture));
        // Seit Paket 5 trägt die Kultur der Threads auch das Tausenderzeichen der Region: „1.234.567,89“ statt des Leerzeichens von de-AT.
        Assert.Equal("-1.234.567,89", (-1234567.891m).ToString("N2", formats.ThreadCulture));
        Assert.Contains("1.234,5", 12.345m.ToString("P1", formats.ThreadCulture), StringComparison.Ordinal);
        Assert.Equal(1234.5m.ToString("C", before), 1234.5m.ToString("C", formats.ThreadCulture));
    }

    [Fact]
    public void Die_Kultur_der_Threads_schreibt_das_kurze_Datum_mit_dem_Trenner_der_Region()
    {
        var formats = new DisplayFormats(new AmericanRegion());

        Assert.Equal("3/5/2026", formats.Date(new DateOnly(2026, 3, 5)));
        Assert.Equal("3/5/2026", Afternoon.ToString("d", formats.ThreadCulture));
        Assert.Equal("-1,234,567.89", (-1234567.891m).ToString("N2", formats.ThreadCulture));
        Assert.Contains("1,234.50", 1234.5m.ToString("C", formats.ThreadCulture), StringComparison.Ordinal);
        Assert.Contains("1,234.5", 12.345m.ToString("P1", formats.ThreadCulture), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(2026, 3, 5, 14, 7)]
    [InlineData(2026, 12, 31, 23, 59)]
    [InlineData(2024, 2, 29, 0, 0)]
    [InlineData(2027, 11, 9, 8, 5)]
    public void Die_feste_Region_schreibt_jede_Datumsform_wie_das_bisherige_feste_Muster(int year, int month, int day, int hour, int minute)
    {
        var formats = new DisplayFormats(new AustrianRegion());
        var moment = new DateTime(year, month, day, hour, minute, 9);
        var date = DateOnly.FromDateTime(moment);
        var invariant = CultureInfo.InvariantCulture;

        Assert.Equal(moment.ToString("dd.MM.yyyy", invariant), formats.Date(moment));
        Assert.Equal(moment.ToString("dd.MM.yy", invariant), formats.ShortYearDate(date));
        Assert.Equal(moment.ToString("dd.MM.yy", invariant), formats.ShortYearDate(moment));
        Assert.Equal(moment.ToString("d.M.", invariant), formats.DayMonth(date));
        Assert.Equal(moment.ToString("d.M.", invariant), formats.DayMonth(moment));
        Assert.Equal(moment.ToString("dd.MM.", invariant), formats.PaddedDayMonth(date));
        Assert.Equal(moment.ToString("dd.MM.", invariant), formats.PaddedDayMonth(moment));
        Assert.Equal(moment.ToString("HH:mm", invariant), DisplayFormats.Time(TimeOnly.FromDateTime(moment)));
        Assert.Equal(moment.ToString("d.M.yyyy", invariant), formats.UnpaddedDate(date));
        Assert.Equal(moment.ToString("dd.MM.", invariant), formats.RangeStart(date, new DateOnly(year, 12, 31)));
        Assert.Equal(moment.ToString("dd.MM.yyyy", invariant), formats.RangeStart(date, new DateOnly(year + 1, 1, 19)));
    }

    // Die letzten zwei Spalten: das Datum ohne führende Nullen (Serienvorschau) und der Beginn eines Zeitraums im selben Jahr,
    // Tag und Monat so breit wie im kurzen Datum („5/03“ vor „–5/11/2026“).
    // Wochentag und fester Text gehören nicht zum kurzen Datum: Der Name des Wochentags ist Sprache und steht, wo er gebraucht wird, davor.
    [Theory]
    [InlineData("M/d/yyyy", "3/5", "03/05", "3/5/2026", "3/5/26", "3/5/2026", "3/5")]
    [InlineData("MM/dd/yyyy", "3/5", "03/05", "03/05/2026", "03/05/26", "3/5/2026", "03/05")]
    [InlineData("d/MM/yyyy", "5/3", "05/03", "5/03/2026", "5/03/26", "5/3/2026", "5/03")]
    [InlineData("yyyy-MM-dd", "3-5", "03-05", "2026-03-05", "26-03-05", "2026-03-05", "2026-03-05")]
    [InlineData("d. M. yyyy", "5. 3.", "05. 03.", "5. 3. 2026", "5. 3. 26", "5. 3. 2026", "5. 3.")]
    [InlineData("ddd, M/d/yyyy", "3/5", "03/05", "3/5/2026", "3/5/26", "3/5/2026", "3/5")]
    [InlineData("dddd d.M.yyyy 'г.'", "5.3.", "05.03.", "5.3.2026", "5.3.26", "5.3.2026", "5.3.")]
    public void Eine_andere_Region_schreibt_jede_Datumsform_mit_ihrer_Reihenfolge_und_ihrem_Trenner_unabhaengig_von_der_Kultur_des_Threads(
        string pattern, string dayMonth, string paddedDayMonth, string fullDate, string shortYearDate, string unpaddedDate, string rangeStart)
    {
        var date = DateOnly.FromDateTime(Afternoon);
        var before = CultureInfo.CurrentCulture;
        try
        {
            // Arabische Kultur mit islamischem Kalender: Fällt eine Funktion auf die Kultur des Threads zurück, stehen hier ein anderes Jahr und ein anderer Monat.
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ar-SA");
            var formats = new DisplayFormats(new PatternRegion(pattern));

            Assert.Equal(dayMonth, formats.DayMonth(date));
            Assert.Equal(dayMonth, formats.DayMonth(Afternoon));
            Assert.Equal(paddedDayMonth, formats.PaddedDayMonth(date));
            Assert.Equal(paddedDayMonth, formats.PaddedDayMonth(Afternoon));
            Assert.Equal("14:07", DisplayFormats.Time(TimeOnly.FromDateTime(Afternoon)));
            Assert.Equal(fullDate, formats.Date(date));
            Assert.Equal(fullDate, formats.Date(Afternoon));
            Assert.Equal(shortYearDate, formats.ShortYearDate(date));
            Assert.Equal(shortYearDate, formats.ShortYearDate(Afternoon));
            Assert.Equal(unpaddedDate, formats.UnpaddedDate(date));
            Assert.Equal(rangeStart, formats.RangeStart(date, new DateOnly(2026, 11, 5)));
            Assert.Equal(fullDate, formats.RangeStart(date, new DateOnly(2027, 1, 19)));
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    [Fact]
    public async Task Eine_andere_Region_und_Kultur_aendern_die_Anzeige_aber_nicht_Beleg_Ersatzbeleg_Lohn_und_Buchhaltung()
    {
        var receipt = SpaSample.Receipt() with
        {
            Total = 1234.5m,
            Taxes = [new TaxLineDto(TaxCategory.Normal, 8.1m, 1221.53m, 1130m, 91.53m)],
            IssuedVouchers = [new VoucherDto(Guid.NewGuid(), "K7M3-Q9XA-B2CD", VoucherKind.MultiPurpose, 1050m, 1050m, null, VoucherStatus.Active, new DateOnly(2029, 3, 5))],
        };
        var api = new StubApi()
            .On("GET /api/pos/revenue-accounts", new List<RevenueAccountDto>())
            .On("GET /api/accounting/settings", new AccountingSettingsDto(null, null, 4, 1, "1370", "1000", "1360", "1200", "3250", "1460", "1370", "6960", "4960", "19=3;7=2"))
            .On("GET /api/accounting/postings?from=2026-03-01&until=2026-03-31", new List<AccountingPosting>
            {
                new(new DateOnly(2026, 3, 5), "AT1-7", "1600", "4000", 1289.5m, 8.1m, "Beleg 7", "SPA", "EUR", "3", FiscalCountry.DE),
            });
        var culture = CultureInfo.CurrentCulture;
        var uiCulture = CultureInfo.CurrentUICulture;
        try
        {
            SystemRegion.Default = new AmericanRegion();
            CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = ForeignCulture();

            Assert.Equal("1,234.50 €", Money.Format(1234.5m, null));
            Assert.Equal("1,235 €", Money.Whole(1234.5m, null));
            Assert.Equal("CHF 1’234.50", Money.Format(1234.5m, "CHF"));
            Assert.Equal("1,250.5", StockFormat.Quantity(1250.5m));
            Assert.Equal("3/5/2026", StockFormat.Date(new DateOnly(2026, 3, 5)));

            var paper = new ReceiptViewModel(receipt, TimeZoneInfo.Utc, FiscalCountry.AT);
            Assert.Equal("1.234,50 €", paper.Total);
            Assert.EndsWith("19.10.2026 09:40", paper.Subtitle, StringComparison.Ordinal);
            Assert.Equal([new ReceiptRow("8,1 % USt von 1.130,00 €", "91,53 €")], paper.Taxes);
            Assert.Equal("1.050,00 €", paper.Vouchers[0].Value);
            Assert.Equal("   Einzulösen bis 05.03.2029", paper.Vouchers[1].Label);

            var slip = PosViewModel.SubstituteText(receipt, TimeZoneInfo.Utc, "EUR", 42);
            Assert.Contains("1.234,50 €", slip, StringComparison.Ordinal);
            Assert.Contains("19.10.2026 09:40:00", slip, StringComparison.Ordinal);

            Assert.Equal("1234,50 Tage", PayrollRow.From(new PayrollLine(Guid.NewGuid(), "Lena Huber", "17", PayrollItem.SickDays, 1234.5m, "Tage", null)).Quantity);

            var accounting = new AccountingViewModel(api.Client(), TestData.Owner(), new SampleTime()) { From = new DateOnly(2026, 3, 1), Until = new DateOnly(2026, 3, 31) };
            await accounting.ShowPostingsCommand.ExecuteAsync(null);
            var posting = Assert.Single(accounting.Postings);
            Assert.Equal("05.03.2026", posting.Date);
            Assert.Equal("1.289,50 €", posting.Amount);
            Assert.Equal("8,1 %", posting.Tax);
        }
        finally
        {
            SystemRegion.Default = TestRegion.Fixed;
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = uiCulture;
        }
    }

    [Fact]
    public async Task Eine_andere_Region_und_Kultur_aendern_den_Tagesabschluss_nicht_aber_die_laufende_Kassenmaske()
    {
        var draft = new DayClosingDto(Guid.Empty, SpaSample.Register.Id, SpaSample.At(8), SpaSample.At(11, 40), 4, 0, 207.80m, [], [], [], 150m, 0, 0, 357.80m, 0, 0, null);
        var past = draft with
        {
            Id = Guid.NewGuid(),
            From = SpaSample.At(8).AddDays(-3),
            Until = SpaSample.At(19).AddDays(-3),
            Revenue = 1207.80m,
            Payments = [new PaymentTotal(PaymentMethod.Cash, 1000.5m), new PaymentTotal(PaymentMethod.Card, 1207.3m)],
            Taxes = [new TaxLineDto(TaxCategory.Normal, 8.1m, 1221.53m, 1130m, 91.53m)],
            Accounts = [new AccountTotal(Guid.NewGuid(), "4000", "Behandlungen", "SPA", 1207.80m, 1117.30m)],
            OpeningCash = 1150m,
            CashDeposits = 1000m,
            CashWithdrawals = 1200.25m,
            ExpectedCash = 1950.25m,
            CountedCash = 947.75m,
            Difference = -1002.5m,
            Tips = 1012.5m,
            TipsByEmployee = [new TipTotal(null, "Lena", 1012.5m)],
        };
        var api = new StubApi()
            .On("GET /api/locations", new List<LocationDto> { SpaSample.Vienna })
            .On("GET /api/pos/registers", new List<CashRegisterDto> { SpaSample.Register })
            .On("GET /api/pos/articles", SpaSample.Articles)
            .On($"GET /api/pos/locations/{SpaSample.LocationId}/day-list?date=2026-10-19", SpaSample.DayList())
            .On($"GET /api/pos/registers/{SpaSample.Register.Id}/bills", new List<BillDto>())
            .On($"GET /api/pos/registers/{SpaSample.Register.Id}/day-report", draft)
            .On($"GET /api/pos/registers/{SpaSample.Register.Id}/day-closings", new DayClosingPage([past], null));
        var culture = CultureInfo.CurrentCulture;
        var uiCulture = CultureInfo.CurrentUICulture;
        try
        {
            SystemRegion.Default = new AmericanRegion();
            CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = ForeignCulture();

            var pos = new PosViewModel(api.Client(), new SampleTime()) { MaySeeAmountReports = true };
            await pos.InitializeAsync(SpaSample.LocationId);
            await pos.ShowClosingCommand.ExecuteAsync(null);
            await pos.OpenPastClosingsCommand.ExecuteAsync(null);
            var row = Assert.Single(pos.PastClosings!.Rows);
            pos.PastClosings.Selected = row;

            Assert.Equal("16.10.2026, 19:00", row.Day);
            Assert.Equal("1.207,80 €", row.Revenue);
            Assert.Equal("Differenz −1.002,50 €", row.Difference);
            Assert.Equal("Tagesabschluss vom 16.10.2026", pos.ReportTitle);
            Assert.StartsWith("16.10.2026 08:00 bis 16.10.2026 19:00 · ", pos.ReportPeriod, StringComparison.Ordinal);
            Assert.Equal("1.207,80 €", pos.ReportRevenue);
            Assert.Equal(["1.000,50 €", "1.207,30 €", "1.012,50 €", "1.012,50 €"], pos.ReportPayments.Select(r => r.Value));
            Assert.Equal([new ReceiptRow("8,1 % USt von 1.130,00 € netto", "91,53 €")], pos.ReportTaxes);
            Assert.Equal([new ReceiptRow("4000 Behandlungen · SPA", "1.207,80 €")], pos.ReportAccounts);
            Assert.Equal(["1.150,00 €", "1.000,50 €", "1.000,00 €", "-1.200,25 €"], pos.ReportCash.Select(r => r.Value));
            Assert.Equal("1.950,25 €", pos.ExpectedCashText);
            Assert.Equal("Differenz −1.002,50 €", pos.ShownDifferenceText);
            // Die laufende Kassenmaske ist Anzeige und folgt der Region.
            Assert.Equal("0.00 €", pos.TotalText);
        }
        finally
        {
            SystemRegion.Default = TestRegion.Fixed;
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = uiCulture;
        }
    }

    [Fact]
    public void Die_Uhrzeit_bleibt_bei_einem_anderen_Zeittrenner_HH_mm_mit_Doppelpunkt()
    {
        var before = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = WithDotAsTimeSeparator("fi-FI");

            Assert.Equal("14:07", DisplayFormats.Time(Afternoon));
            Assert.Equal("14:07", LocationFormats.Time(Afternoon));
            Assert.Equal("05.03.2026 14:07", LocationFormats.DateTime(Afternoon));
            Assert.Equal("05.03.2026 14:07:09", LocationFormats.Timestamp(Afternoon));
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    [Fact]
    public void Der_Zeitstempel_fuer_anonymisierte_Kunden_bleibt_ISO_bei_anderem_Kalender_und_Zeittrenner()
    {
        var before = CultureInfo.CurrentCulture;
        try
        {
            // Thailändischer Kalender (Jahr 2569) und Punkt als Zeittrenner: en-US würde hier nichts beweisen.
            CultureInfo.CurrentCulture = WithDotAsTimeSeparator("th-TH");

            Assert.Equal("api/customers/anonymized?since=2026-12-27T08:05:09Z", ShellViewModel.AnonymizedSincePath(new DateTimeOffset(2026, 12, 27, 8, 5, 9, TimeSpan.Zero)));
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    /// <summary>en-US mit Punkt als Zeittrenner: Dezimalpunkt, Komma als Tausenderzeichen und „08.00“, falls eine Stelle auf die Kultur des Threads zurückfällt.</summary>
    private static CultureInfo ForeignCulture() => WithDotAsTimeSeparator("en-US");

    private static CultureInfo WithDotAsTimeSeparator(string name)
    {
        var culture = (CultureInfo)CultureInfo.GetCultureInfo(name).Clone();
        culture.DateTimeFormat.TimeSeparator = ".";
        return culture;
    }

    private sealed class SampleTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => SpaSample.At(11, 40);

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.FindSystemTimeZoneById("Europe/Vienna");
    }

    private sealed class AmericanRegion : ISystemRegion
    {
        public string ShortDatePattern => "M/d/yyyy";

        public string DecimalSeparator => ".";

        public string GroupSeparator => ",";
    }

    private sealed record PatternRegion(string ShortDatePattern) : ISystemRegion
    {
        public string DecimalSeparator => ".";

        public string GroupSeparator => ",";
    }
}
