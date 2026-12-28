using System.Globalization;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels;

namespace AispaStudio.Desktop.Tests;

/// <summary>
/// Datumsfelder schreiben und lesen in der Reihenfolge der Region (T-490): Was die App in ein Feld schreibt, liest das Feld als denselben Tag zurück.
/// Heute ist in allen Tests der 21.10.2026. Läuft für sich, weil die Tests die gemeinsame Region umschalten.
/// </summary>
[Collection(LanguageAlone.Name)]
public sealed class DateFieldFormatTests
{
    private const string American = "M/d/yyyy";

    private const string Iso = "yyyy-MM-dd";

    private static readonly DateOnly Today = new(2026, 10, 21);

    private static readonly TimeZoneInfo Vienna = TimeZoneInfo.FindSystemTimeZoneById("Europe/Vienna");

    [Theory]
    [InlineData("dd.MM.yyyy", "dd.MM.yyyy")]
    [InlineData("d.M.yyyy", "dd.MM.yyyy")]
    [InlineData("d. M. yyyy", "dd.MM.yyyy")]
    [InlineData("dd/MM/yyyy", "dd/MM/yyyy")]
    [InlineData("M/d/yyyy", "MM/dd/yyyy")]
    [InlineData("M/d/yy", "MM/dd/yyyy")]
    [InlineData("yyyy-MM-dd", "yyyy-MM-dd")]
    [InlineData("yyyy. MM. dd.", "yyyy.MM.dd")]
    // Wochentag, Monatsname und Literale sind kein Tag und kein Trenner des Felds.
    [InlineData("ddd, M/d/yyyy", "MM/dd/yyyy")]
    [InlineData("ddd yyyy-MM-dd", "yyyy-MM-dd")]
    [InlineData("dddd, d. MMMM yyyy", "dd.MM.yyyy")]
    [InlineData("d.M.yyyy 'г.'", "dd.MM.yyyy")]
    [InlineData("'d-m-y:' M/d/yyyy", "MM/dd/yyyy")]
    public void Das_Feldformat_nimmt_Reihenfolge_und_Trenner_des_kurzen_Datums_mit_vollen_Stellen(string shortDate, string field) =>
        Assert.Equal(field, DateInputParser.FieldPattern(shortDate));

    [Theory]
    [InlineData("dd.MM.yyyy", 2027, 3, 5, "05.03.2027")]
    [InlineData("dd.MM.yyyy", 2026, 12, 31, "31.12.2026")]
    [InlineData("dd.MM.yyyy", 1930, 3, 5, "05.03.1930")]
    [InlineData(American, 2027, 3, 5, "03/05/2027")]
    [InlineData(American, 2026, 12, 31, "12/31/2026")]
    [InlineData(American, 1930, 3, 5, "03/05/1930")]
    [InlineData(Iso, 2027, 3, 5, "2027-03-05")]
    [InlineData(Iso, 2026, 12, 31, "2026-12-31")]
    [InlineData(Iso, 1930, 3, 5, "1930-03-05")]
    public void Ein_geschriebenes_Datum_liest_das_Feld_in_jeder_Reihenfolge_als_denselben_Tag_zurueck(string shortDate, int year, int month, int day, string text) =>
        In(shortDate, () =>
        {
            var date = new DateOnly(year, month, day);

            Assert.Equal(text, DateInputParser.Format(date));
            // So liest das Feld seinen eigenen Anzeigetext erneut (DateField.ValueRead): ohne Regeln, auch ein Geburtsjahr vor 1950 bleibt.
            Assert.Equal(date, DateInputParser.TryParse(text, Today));
        });

    [Theory]
    [InlineData(American, "0305", "2026-03-05")]
    [InlineData(American, "030527", "2027-03-05")]
    [InlineData(American, "03052027", "2027-03-05")]
    [InlineData(American, "3/5/27", "2027-03-05")]
    [InlineData(American, "3.5.", "2026-03-05")]
    [InlineData(American, "12-31-2026", "2026-12-31")]
    [InlineData(American, "31/12/2026", null)]
    [InlineData(Iso, "20270305", "2027-03-05")]
    [InlineData(Iso, "2027/3/5", "2027-03-05")]
    [InlineData(Iso, "0305", "2026-03-05")]
    [InlineData(Iso, "03-05", "2026-03-05")]
    [InlineData(Iso, "3.5.", "2026-03-05")]
    [InlineData(Iso, "270305", null)]
    [InlineData(Iso, "27-03-05", null)]
    [InlineData(Iso, "05.03.2027", null)]
    [InlineData(Iso, "2027-03", null)]
    public void Kurzformen_folgen_der_Reihenfolge_der_Region(string shortDate, string input, string? expected) =>
        In(shortDate, () => Assert.Equal(expected, DateInputParser.TryParse(input, Today)?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));

    [Theory]
    [InlineData(American, "02/30/2027", "Den 02/30/2027 gibt es nicht.")]
    [InlineData(Iso, "20270230", "Den 2027-02-30 gibt es nicht.")]
    public void Ein_Tag_den_es_nicht_gibt_steht_im_Fehlertext_in_der_Schreibweise_des_Felds(string shortDate, string input, string error) =>
        In(shortDate, () => Assert.Equal(error, DateInputParser.Parse(input, Today).Error));

    [Fact]
    public void Der_Formatfehler_nennt_das_Beispiel_in_der_Schreibweise_des_Felds_und_lautet_mit_der_festen_Region_wie_bisher()
    {
        Assert.Equal("Bitte das Datum im Format 21.10.2026 eingeben.", DateInputParser.Parse("abc", Today).Error);
        Assert.Equal("Das Datum fehlt. Bitte im Format 21.10.2026 eingeben.", DateInputParser.ParseRequired("", Today).Error);
        Assert.Equal("Bitte das Jahr angeben, z. B. 14.03.1985.", DateInputParser.Parse("14.3.", Today, new DateRules(RequireYear: true)).Error);

        In(Iso, () =>
        {
            Assert.Equal("Bitte das Datum im Format 2026-10-21 eingeben.", DateInputParser.Parse("21.10.2026", Today).Error);
            Assert.Equal("Das Datum fehlt. Bitte im Format 2026-10-21 eingeben.", DateInputParser.ParseRequired("", Today).Error);
            Assert.Equal("Bitte das Jahr angeben, z. B. 1985-03-14.", DateInputParser.Parse("03-14", Today, new DateRules(RequireYear: true)).Error);
        });
    }

    [Fact]
    public void Verschieben_liest_den_vorbelegten_Tag_bei_Monat_zuerst_als_denselben_Tag_und_die_Uhrzeit_bleibt_HH_mm()
    {
        // Freitag, 5. März 2027, 10:00 Uhr in Wien: Tag und Monat sind beide höchstens 12, vertauscht wäre es der 3. Mai.
        var appointment = TestData.Appointment(10, TestData.Anna) with { Start = TestData.At(10).AddDays(4), End = TestData.At(10, 50).AddDays(4) };
        var second = TestData.Appointment(11, TestData.Anna) with { Start = TestData.At(11).AddDays(4), End = TestData.At(11, 50).AddDays(4) };
        var slot = new AvailableSlot(TestData.At(14).AddDays(6), TestData.At(14, 50).AddDays(6), TestData.Anna.Id, TestData.Room.Id, null);
        var guest = SpaSample.Customers[0] with { BirthDate = new DateOnly(1985, 3, 5) };
        var before = CultureInfo.CurrentCulture;
        try
        {
            var culture = (CultureInfo)CultureInfo.GetCultureInfo("en-US").Clone();
            culture.DateTimeFormat.TimeSeparator = ".";
            CultureInfo.CurrentCulture = culture;
            In(American, () =>
            {
                var api = new StubApi().Client();
                var panel = new AppointmentViewModel(api, appointment, "Anna", "Raum Zeder", Vienna, true, true, _ => Task.CompletedTask, () => { },
                    moveTo: _ => Task.FromResult<string?>(null))
                {
                    Time = new ActivityTests.TimerTime(TestData.At(9)),
                };

                Assert.Equal(("03/05/2027", "10:00"), (panel.MoveDateText, panel.MoveTimeText));
                panel.MoveDaysCommand.Execute("1");
                Assert.Equal("03/06/2027", panel.MoveDateText);

                // Jeder weitere Schreiber eines Felds: Beginn der Buchung, Serienende, Auftrag „verschiebe“, Vorschlag einer neuen Zeit, Geburtsdatum.
                var booking = new AppointmentViewModel(api, second, "Anna", "Raum Zeder", Vienna, true, true, _ => Task.CompletedTask, () => { }, group: [appointment, second]);
                Assert.Equal("10:00", booking.GroupStartText);
                panel.EditSeriesCommand.Execute(null);
                Assert.Equal("09/05/2027", panel.SeriesUntil);
                panel.ProposeMove(null, TestData.At(15).AddDays(5));
                Assert.Equal(("03/06/2027", "15:00"), (panel.MoveDateText, panel.MoveTimeText));
                panel.ProposeMove(new DateOnly(2027, 4, 2), null);
                Assert.Equal(("04/02/2027", ""), (panel.MoveDateText, panel.MoveTimeText));
                panel.ChooseRestoreSlotCommand.Execute(new FreeSlotRow(slot, "14:00", "Anna", "#000000", "Raum Zeder", false, null));
                Assert.Equal(("03/07/2027", "14:00"), (panel.MoveDateText, panel.MoveTimeText));
                Assert.Equal("03/05/1985", new CustomerContactFormViewModel(api, guest, [FiscalCountry.AT], _ => Task.CompletedTask, () => { }).BirthDate);
            });
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    private static void In(string shortDate, Action test)
    {
        try
        {
            SystemRegion.Default = new Region(shortDate);
            test();
        }
        finally
        {
            SystemRegion.Default = TestRegion.Fixed;
        }
    }

    private sealed record Region(string ShortDatePattern) : ISystemRegion
    {
        public string DecimalSeparator => ".";

        public string GroupSeparator => ",";
    }
}
