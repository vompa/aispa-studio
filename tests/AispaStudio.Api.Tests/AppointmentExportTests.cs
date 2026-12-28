using System.Net;
using System.Text;
using AispaStudio.Contracts;
using ClosedXML.Excel;

namespace AispaStudio.Api.Tests;

/// <summary>Terminliste eines Standorts als Excel und CSV (Export/Import, Aufgabe C): Zeitraum, Person, Raum und Status als Filter, Notiz nur für die Leitung, Eintrag im Verlauf.</summary>
public sealed class AppointmentExportTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly DateOnly Tuesday = TestSpa.Monday.AddDays(1);

    private static string FileName(HttpResponseMessage response) =>
        (response.Content.Headers.ContentDisposition?.FileNameStar ?? response.Content.Headers.ContentDisposition?.FileName ?? "").Trim('"');

    private static async Task<byte[]> SavedAsync(HttpResponseMessage response)
    {
        var bytes = await response.Content.ReadAsByteArrayAsync(Ct);
        SampleFiles.Save(FileName(response), bytes);
        return bytes;
    }

    private async Task<TestSpa> SpaWithAppointmentsAsync()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var anna = await spa.BookOkAsync(TestSpa.At(10), Ct, employee: spa.Anna.Id, room: spa.RoomA.Id);
        _ = await spa.BookOkAsync(TestSpa.At(12), Ct, employee: spa.Ben.Id, room: spa.RoomB.Id);
        _ = await spa.BookOkAsync(TestSpa.At(10, date: Tuesday), Ct, employee: spa.Ben.Id, room: spa.RoomB.Id);
        _ = await spa.PutAsync<AppointmentDto>($"/api/appointments/{anna.Id}/note", new AppointmentNoteRequest("Lavendelöl"), Ct);
        return spa;
    }

    [Fact]
    public async Task Excel_eines_Tages_mit_Notiz_fuer_die_Leitung_und_Eintrag_im_Verlauf()
    {
        var spa = await SpaWithAppointmentsAsync();

        using var response = await spa.Client.GetAsync($"/api/locations/{spa.Location.Id}/appointments/export?from=2027-03-01&until=2027-03-01&format=xlsx", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Termine_2027-03-01.xlsx", FileName(response));
        using var workbook = new XLWorkbook(new MemoryStream(await SavedAsync(response)));
        var sheet = Assert.Single(workbook.Worksheets);
        Assert.Equal(["Datum", "Beginn", "Dauer", "Ende", "Gast", "Behandlung", "Mitarbeiter", "Raum", "Status", "Preis", "Buchungsweg", "Bezahlt mit", "Belegnummer", "Notiz"],
            sheet.Row(1).CellsUsed().Select(c => c.GetString()));
        // Zwei Termine, eine Leerzeile, die Summe.
        Assert.Equal(5, sheet.LastRowUsed()!.RowNumber());
        var row = sheet.Row(2);
        Assert.Equal(new DateTime(2027, 3, 1), row.Cell(1).GetDateTime());
        Assert.Equal(new TimeSpan(10, 0, 0), row.Cell(2).GetTimeSpan());
        Assert.Equal(50, row.Cell(3).GetDouble());
        Assert.Equal(new TimeSpan(10, 50, 0), row.Cell(4).GetTimeSpan());
        Assert.Equal($"{spa.Customer.FirstName} {spa.Customer.LastName}", row.Cell(5).GetString());
        Assert.Equal(("Massage", "Anna", "Raum A", "Gebucht"), (row.Cell(6).GetString(), row.Cell(7).GetString(), row.Cell(8).GetString(), row.Cell(9).GetString()));
        Assert.Equal(79, row.Cell(10).GetDouble());
        Assert.Equal(("Rezeption", "offen", "Lavendelöl"), (row.Cell(11).GetString(), row.Cell(12).GetString(), row.Cell(14).GetString()));
        Assert.Equal("Ben", sheet.Row(3).Cell(7).GetString());

        var history = await spa.GetAsync<List<HistoryEntry>>("/api/exports/history", Ct);
        Assert.Equal("Export Terminliste (Excel, 2 Zeilen, 01.03.2027 bis 01.03.2027) von Test Person", Assert.Single(history).Text);
    }

    [Fact]
    public async Task CSV_fuer_die_Rezeption_ohne_Notiz_mit_Filter_Person()
    {
        var spa = await SpaWithAppointmentsAsync();
        using var reception = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Reception, [spa.Location.Id]);

        using var response = await reception.GetAsync(
            $"/api/locations/{spa.Location.Id}/appointments/export?from=2027-03-01&until=2027-03-02&employeeId={spa.Ben.Id}&format=csv", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var bytes = await SavedAsync(response);
        var lines = Encoding.UTF8.GetString(bytes[3..]).Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        var guest = $"{spa.Customer.FirstName} {spa.Customer.LastName}";
        Assert.Equal(["Datum;Beginn;Dauer;Ende;Gast;Behandlung;Mitarbeiter;Raum;Status;Preis;Buchungsweg;Bezahlt mit;Belegnummer",
            $"01.03.2027;12:00;50;12:50;{guest};Massage;Ben;Raum B;Gebucht;79,00;Rezeption;offen;",
            $"02.03.2027;10:00;50;10:50;{guest};Massage;Ben;Raum B;Gebucht;79,00;Rezeption;offen;"], lines);
    }

    [Fact]
    public async Task Bezahlt_mit_nennt_gemischt_und_andere_Zahlarten_und_ein_stornierter_Beleg_zaehlt_nicht()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await spa.PostAsync<CashRegisterDto>("/api/pos/registers", new CashRegisterInput(
            spa.Location.Id, $"A-{Guid.NewGuid():N}"[..14], FiscalCountry.AT, "Test-Spa GmbH\nTeststraße 1, 1010 Wien\nATU12345678",
            "Test-Spa GmbH", "AT61 1904 3002 3457 3201", null), Ct);
        var mixed = await spa.BookOkAsync(TestSpa.At(10), Ct, employee: spa.Anna.Id, room: spa.RoomA.Id);
        var transfer = await spa.BookOkAsync(TestSpa.At(12), Ct, employee: spa.Anna.Id, room: spa.RoomA.Id);
        var voided = await spa.BookOkAsync(TestSpa.At(14), Ct, employee: spa.Anna.Id, room: spa.RoomA.Id);

        async Task<ReceiptDto> PayAsync(AppointmentDto appointment, params PaymentInput[] payments)
        {
            await spa.SetStatusAsync(appointment.Id, AppointmentStatus.CheckedIn, Ct);
            var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, null, [appointment.Id]), Ct);
            return await spa.PostAsync<ReceiptDto>($"/api/pos/bills/{bill.Id}/checkout", new CheckoutRequest(null, payments), Ct);
        }

        var first = await PayAsync(mixed, new PaymentInput(PaymentMethod.Cash, 40, null, null), new PaymentInput(PaymentMethod.Card, mixed.Price - 40, null, null));
        var second = await PayAsync(transfer, new PaymentInput(PaymentMethod.InstantTransfer, transfer.Price, null, null));
        var third = await PayAsync(voided, new PaymentInput(PaymentMethod.Cash, voided.Price, null, null));
        await spa.PostAsync<ReceiptDto>($"/api/pos/receipts/{third.Id}/void", new VoidRequest("Versehen"), Ct);

        using var response = await spa.Client.GetAsync($"/api/locations/{spa.Location.Id}/appointments/export?from=2027-03-01&until=2027-03-01&format=xlsx", Ct);
        using var workbook = new XLWorkbook(new MemoryStream(await SavedAsync(response)));
        var sheet = workbook.Worksheet(1);

        (string, string) Paid(int row) => (sheet.Cell(row, 12).GetString(), sheet.Cell(row, 13).GetString());
        Assert.Equal(("gemischt", $"{register.Code} Nr. {first.Number}"), Paid(2));
        Assert.Equal(("Sofortüberweisung", $"{register.Code} Nr. {second.Number}"), Paid(3));
        Assert.Equal(("offen", ""), Paid(4));
    }

    [Fact]
    public async Task Ohne_Buchungsrecht_fehlen_Bezahlt_mit_und_Belegnummer()
    {
        var spa = await SpaWithAppointmentsAsync();
        using var therapist = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Therapist, [spa.Location.Id], spa.Anna.Id);

        using var response = await therapist.GetAsync($"/api/locations/{spa.Location.Id}/appointments/export?from=2027-03-01&until=2027-03-01&format=csv", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var header = Encoding.UTF8.GetString((await SavedAsync(response))[3..]).Split("\r\n")[0];
        Assert.EndsWith(";Preis;Buchungsweg", header);
    }

    [Fact]
    public async Task Abwesenheit_und_Storno_stehen_im_Status_sind_gefaerbt_und_Storno_zaehlt_nicht_zur_Summe()
    {
        var spa = await SpaWithAppointmentsAsync();
        await spa.PutAsync<RosterDayResult>($"/api/locations/{spa.Location.Id}/roster/{spa.Anna.Id}/2027-03-01",
            new RosterDayInput([new RosterEntry(RosterKind.Sick, null, null, null)], "Grippe"), Ct);
        var day = await spa.GetAsync<CalendarDay>($"/api/locations/{spa.Location.Id}/calendar?date=2027-03-01", Ct);
        var ofBen = day.Appointments.Single(a => a.EmployeeId == spa.Ben.Id);
        await spa.PostAsync<AppointmentDto>($"/api/appointments/{ofBen.Id}/cancel", new CancelAppointmentRequest("Gast verhindert"), Ct);

        using var response = await spa.Client.GetAsync($"/api/locations/{spa.Location.Id}/appointments/export?from=2027-03-01&until=2027-03-02&format=xlsx", Ct);
        using var workbook = new XLWorkbook(new MemoryStream(await SavedAsync(response)));
        var sheet = workbook.Worksheet(1);

        Assert.Equal(["Gebucht, abwesend", "Storniert: Gast verhindert", "Gebucht"], Enumerable.Range(2, 3).Select(r => sheet.Cell(r, 9).GetString()));
        Assert.Equal([XLFillPatternValues.Solid, XLFillPatternValues.Solid, XLFillPatternValues.None],
            Enumerable.Range(2, 3).Select(r => sheet.Cell(r, 1).Style.Fill.PatternType));
        Assert.Equal(("Summe", 158d), (sheet.Cell(6, 1).GetString(), sheet.Cell(6, 10).GetDouble()));
    }

    [Fact]
    public async Task Filter_Raum_und_Status_grenzen_ein()
    {
        var spa = await SpaWithAppointmentsAsync();
        var path = $"/api/locations/{spa.Location.Id}/appointments/export?from=2027-03-01&until=2027-03-07&format=csv";

        Assert.Equal(2, await RowsAsync(spa, $"{path}&roomId={spa.RoomB.Id}"));
        Assert.Equal(3, await RowsAsync(spa, $"{path}&status=booked"));
        Assert.Equal(0, await RowsAsync(spa, $"{path}&status=noshow"));
    }

    private static async Task<int> RowsAsync(TestSpa spa, string path)
    {
        using var response = await spa.Client.GetAsync(path, Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var text = Encoding.UTF8.GetString((await response.Content.ReadAsByteArrayAsync(Ct))[3..]);
        return text.Split("\r\n", StringSplitOptions.RemoveEmptyEntries).Length - 1;
    }

    [Theory]
    [InlineData("from=2027-03-02&until=2027-03-01&format=xlsx")]
    [InlineData("until=2027-03-01&format=xlsx")]
    [InlineData("from=2026-01-01&until=2027-03-01&format=xlsx")]
    [InlineData("from=2027-03-01&until=2027-03-01&format=vcf")]
    [InlineData("from=2027-03-01&until=2027-03-01&format=xlsx&status=offen")]
    public async Task Ungueltiger_Zeitraum_Status_oder_Format_ergeben_einen_Hinweis(string query)
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);

        using var response = await spa.Client.GetAsync($"/api/locations/{spa.Location.Id}/appointments/export?{query}", Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
