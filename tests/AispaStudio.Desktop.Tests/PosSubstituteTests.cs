using System.Net;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels;

namespace AispaStudio.Desktop.Tests;

/// <summary>Kassieren ohne Verbindung: Ersatzbeleg am Gerät und Nacherfassung beim Abgleich (ADR 0096).</summary>
public sealed class PosSubstituteTests
{
    private sealed class SampleTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => SpaSample.At(11, 40);

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.FindSystemTimeZoneById("Europe/Vienna");
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string ReenterRoute => $"POST /api/pos/registers/{SpaSample.Register.Id}/substitute-receipts";

    private sealed class RecordingPrinter : IReceiptPrinter
    {
        public List<string> Printed { get; } = [];

        /// <summary>Fehler, den jeder Auftrag liefert; null heißt gedruckt.</summary>
        public string? Failure { get; init; }

        public Task<string?> PrintAsync(byte[] escPos, CancellationToken ct)
        {
            System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
            // Ohne Verbindung kommt kein Logo: der Text beginnt gleich nach ESC @ und ESC t 16.
            Printed.Add(System.Text.Encoding.GetEncoding(1252).GetString(escPos[5..]));
            return Task.FromResult(Failure);
        }
    }

    /// <summary>Kassa mit lokalem Stand, geladen mit Verbindung; danach ist der Server weg.</summary>
    private static async Task<(PosViewModel Pos, StubApi Stub, ApiClient Api, OfflineCache Cache)> OfflinePosAsync(bool practice = false,
        DesktopSettings? settings = null, IReceiptPrinter? printer = null)
    {
        var stub = new StubApi()
            .On("GET /api/locations", new List<LocationDto> { SpaSample.Vienna })
            .On("GET /api/pos/registers", new List<CashRegisterDto> { SpaSample.Register with { IsPractice = practice } })
            .On("GET /api/pos/articles", SpaSample.Articles)
            .On($"GET /api/pos/locations/{SpaSample.LocationId}/day-list?date=2026-10-19", SpaSample.DayList(SpaSample.UnbilledVisits()))
            .On($"GET /api/pos/registers/{SpaSample.Register.Id}/bills", new List<BillDto>());
        var cache = new OfflineCache(new MemoryOfflineStore(), new SampleTime()) { Tenant = TestData.Owner().Access!.TenantId };
        var api = stub.Client(cache);
        var store = new MemorySettingsStore();
        store.Save(settings ?? new DesktopSettings());
        var pos = new PosViewModel(api, new SampleTime(), store, printer is null ? null : _ => printer);
        await pos.InitializeAsync(SpaSample.LocationId);
        stub.Down = true;
        await api.GetAsync<List<LocationDto>>("api/locations", Ct);
        Assert.True(api.IsOffline);
        return (pos, stub, api, cache);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Ersatzbeleg_behält_das_Übungskennzeichen_im_lokalen_Stand_und_auf_dem_Bon(bool practice)
    {
        var (pos, _, _, cache) = await OfflinePosAsync(practice);
        await pos.AddAppointmentAsync(SpaSample.Paying);
        pos.FillRestCommand.Execute(pos.Payments.First(payment => payment.Method == PaymentMethod.Cash));
        await pos.PayCommand.ExecuteAsync(null);

        var receipt = Assert.Single(cache.Pending).Substitute!;
        Assert.Equal(practice, receipt.IsPractice);
        Assert.Equal(practice, pos.Receipt!.IsPractice);
        var narrow = PosViewModel.SubstituteText(receipt, TimeZoneInfo.Utc, "EUR", 24).Split('\n');
        var wide = PosViewModel.SubstituteText(receipt, TimeZoneInfo.Utc, "EUR", 42).Split('\n');
        Assert.Equal(practice, wide[0] == ReceiptViewModel.PracticeLabel);
        var copy = PosViewModel.SubstituteText(receipt, TimeZoneInfo.Utc, "EUR", 42, secondCopy: true).Split('\n');
        Assert.Equal(practice, copy[0] == ReceiptViewModel.PracticeLabel);
        Assert.Equal(practice, narrow.Take(2).SequenceEqual(["ÜBUNGSKASSA", "kein gültiger Beleg"]));
        Assert.All(narrow, line => Assert.InRange(line.Length, 0, 24));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Ersatzbeleg_druckt_die_Zweitschrift_immer_am_Bondrucker_den_Gastbeleg_nur_bei_automatischem_Druck(bool automatically)
    {
        var printer = new RecordingPrinter();
        var (pos, _, _, _) = await OfflinePosAsync(settings: new DesktopSettings(PrinterAddress: "192.168.1.60", PrintAutomatically: automatically),
            printer: printer);
        await pos.AddAppointmentAsync(SpaSample.Paying);
        pos.FillRestCommand.Execute(pos.Payments.First(payment => payment.Method == PaymentMethod.Cash));

        await pos.PayCommand.ExecuteAsync(null);

        Assert.Equal(automatically ? 2 : 1, printer.Printed.Count);
        Assert.StartsWith("ZWEITSCHRIFT – in der Kassa aufbewahren\n", printer.Printed[^1], StringComparison.Ordinal);
        Assert.Contains(pos.Receipt!.Receipt.SubstituteNumber!, printer.Printed[^1], StringComparison.Ordinal);
        Assert.All(printer.Printed.SkipLast(1), guest => Assert.DoesNotContain("ZWEITSCHRIFT", guest, StringComparison.Ordinal));
        Assert.Equal(automatically ? "Ersatzbeleg und Zweitschrift gedruckt." : "Zweitschrift gedruckt.", pos.PrintText);
    }

    [Fact]
    public async Task Ersatzbeleg_geht_über_TCP_als_zwei_Aufträge_an_den_Bondrucker_im_Netz()
    {
        System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
        // Nachgebauter Bondrucker auf Port 9100-Art: nimmt je Verbindung einen Auftrag an (Handtest T-397 ohne Gerät).
        var listener = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var jobs = new List<byte[]>();
        var receiving = Task.Run(async () =>
        {
            for (var i = 0; i < 2; i++)
            {
                using var client = await listener.AcceptTcpClientAsync(Ct);
                using var buffer = new MemoryStream();
                await client.GetStream().CopyToAsync(buffer, Ct);
                jobs.Add(buffer.ToArray());
            }
        }, Ct);
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var (pos, _, _, _) = await OfflinePosAsync(settings: new DesktopSettings(PrinterAddress: $"127.0.0.1:{port}", PrintAutomatically: true));
        await pos.AddAppointmentAsync(SpaSample.Paying);
        pos.FillRestCommand.Execute(pos.Payments.First(payment => payment.Method == PaymentMethod.Cash));

        await pos.PayCommand.ExecuteAsync(null);
        await receiving.WaitAsync(TimeSpan.FromSeconds(10), Ct);
        listener.Stop();

        var texts = jobs.Select(job => System.Text.Encoding.GetEncoding(1252).GetString(job)).ToList();
        var number = pos.Receipt!.Receipt.SubstituteNumber!;
        Assert.All(jobs, job => Assert.Equal([0x1B, 0x40], job[..2]));
        Assert.DoesNotContain("ZWEITSCHRIFT", texts[0], StringComparison.Ordinal);
        Assert.Contains("ZWEITSCHRIFT – in der Kassa aufbewahren", texts[1], StringComparison.Ordinal);
        Assert.All(texts, text => Assert.Contains(number, text, StringComparison.Ordinal));
        Assert.Equal("Ersatzbeleg und Zweitschrift gedruckt.", pos.PrintText);
    }

    [Fact]
    public async Task Scheitert_der_Gastbeleg_druckt_die_Kassa_keine_Zweitschrift_und_sagt_von_Hand_zu_notieren()
    {
        var printer = new RecordingPrinter { Failure = "Drucker antwortet nicht" };
        var (pos, _, _, _) = await OfflinePosAsync(settings: new DesktopSettings(PrinterAddress: "192.168.1.60"), printer: printer);
        await pos.AddAppointmentAsync(SpaSample.Paying);
        pos.FillRestCommand.Execute(pos.Payments.First(payment => payment.Method == PaymentMethod.Cash));

        await pos.PayCommand.ExecuteAsync(null);

        Assert.Single(printer.Printed);
        Assert.Equal("Nicht gedruckt: Drucker antwortet nicht. Nummer und Summe des Ersatzbelegs von Hand notieren und aufbewahren.", pos.PrintText);
    }

    [Fact]
    public async Task Ersatzbeleg_ohne_Bondrucker_sagt_die_Zweitschrift_von_Hand_zu_notieren()
    {
        var (pos, _, _, cache) = await OfflinePosAsync();
        await pos.AddAppointmentAsync(SpaSample.Paying);
        pos.FillRestCommand.Execute(pos.Payments.First(payment => payment.Method == PaymentMethod.Cash));

        await pos.PayCommand.ExecuteAsync(null);

        // Ohne Drucker blendet die Kassa die Druckzeile aus und zeigt den Hinweis des Belegs (NoPrinterHint).
        Assert.Single(cache.Pending);
        Assert.False(pos.HasPrinter);
        Assert.Equal("Kein Bondrucker: Nummer und Summe des Ersatzbelegs von Hand notieren und aufbewahren.", pos.Receipt!.NoPrinterHint);
    }

    [Fact]
    public async Task Anzahlung_kassieren_lehnt_ab_solange_eine_Ersatzrechnung_offen_ist_und_verwirft_nichts()
    {
        var (pos, stub, api, _) = await OfflinePosAsync();
        await pos.AddAppointmentAsync(SpaSample.Paying);
        stub.Down = false;
        await api.GetAsync<List<LocationDto>>("api/locations", Ct);
        Assert.False(api.IsOffline);
        var bill = pos.Bill;

        await pos.AddDepositAsync(SpaSample.Paying);

        Assert.True(pos.IsSubstitute);
        Assert.Same(bill, pos.Bill);
        Assert.Equal("Erst den Ersatzbeleg kassieren oder verwerfen, dann die Anzahlung kassieren.", pos.Error);
        Assert.DoesNotContain(stub.Calls, c => c.Route.Contains("/deposit/register", StringComparison.Ordinal) || c.Route == "POST /api/pos/bills");
    }

    // Gegenlesung K3 (T-490): Die Felder bleiben bearbeitbar, während „Bezahlen“ auf den Server wartet. Wurde das Trinkgeld in der Zeit
    // unlesbar, entstand der Ersatzbeleg mit Trinkgeld 0. Der Befehl prüft deshalb selbst, nicht nur seine Freigabe.
    [Fact]
    public async Task Ersatzbeleg_entsteht_nicht_wenn_das_Trinkgeld_beim_Bezahlen_unlesbar_ist()
    {
        var (pos, _, _, _) = await OfflinePosAsync();
        await pos.AddAppointmentAsync(SpaSample.Paying);
        pos.Payments.First(p => p.Method == PaymentMethod.Cash).Amount = "200";
        pos.TipText = "1'0";

        await pos.PayCommand.ExecuteAsync(null);

        Assert.Null(pos.Receipt);
        Assert.True(pos.HasBill);
        Assert.False(string.IsNullOrEmpty(pos.CoverText));
        Assert.Equal(pos.CoverText, pos.Error);
    }

    [Fact]
    public async Task Given_keine_Verbindung_When_Termin_und_Artikel_bar_bezahlt_Then_entsteht_ein_Ersatzbeleg_und_er_ist_zur_Nacherfassung_vorgemerkt()
    {
        // Given die Kassa ohne Verbindung, ein abgeschlossener Termin über 89,00 und ein Artikel
        var (pos, _, _, cache) = await OfflinePosAsync();

        // When der Termin und ein Artikel auf die Rechnung kommen
        await pos.AddAppointmentAsync(SpaSample.Paying);
        await pos.AddArticleCommand.ExecuteAsync(SpaSample.Articles[0]);

        // Then gibt es die Rechnung nur an diesem Gerät, mit dem Hinweis auf den Ersatzbeleg
        Assert.True(pos.IsSubstitute);
        Assert.Null(pos.Error);
        var expected = SpaSample.Paying.Price + SpaSample.Articles[0].Price;
        Assert.Equal(expected, pos.Bill!.Open);
        Assert.Equal(2, pos.Lines.Count);
        Assert.All(pos.Lines, l => Assert.Equal("inkl. USt", l.Tax));

        // When bar mit 5,00 Trinkgeld bezahlt wird
        pos.TipText = "5";
        var cash = pos.Payments.First(p => p.Method == PaymentMethod.Cash);
        cash.Amount = "200";
        Assert.True(pos.CanPay);
        await pos.PayCommand.ExecuteAsync(null);

        // Then zeigt die Kassa den Ersatzbeleg mit eigener Nummer, ohne Belegnummer der Kasse und ohne Signatur
        var receipt = pos.Receipt!;
        Assert.True(receipt.IsSubstitute);
        Assert.StartsWith("Ersatzbeleg E-WIEN-1-20261019-114000-", receipt.Title, StringComparison.Ordinal);
        Assert.Equal("Ersatzbeleg, der signierte Beleg folgt", receipt.SignatureText);
        Assert.False(receipt.CanAddRecipient);
        Assert.Equal(expected, receipt.Receipt.Total);
        Assert.Equal(200m - expected - 5m, receipt.Receipt.Change);
        Assert.Null(pos.Bill);
        Assert.False(pos.IsSubstitute);

        // And er ist mit Termin, Artikel, Summe und Trinkgeld zur Nacherfassung vorgemerkt
        var pending = Assert.Single(cache.Pending);
        Assert.Equal($"api/pos/registers/{SpaSample.Register.Id}/substitute-receipts", pending.Path);
        Assert.Equal(receipt.Receipt.SubstituteNumber, pending.Substitute!.SubstituteNumber);
        Assert.Contains(SpaSample.Paying.Id.ToString(), pending.Body, StringComparison.Ordinal);
        Assert.Contains(SpaSample.Articles[0].Id.ToString(), pending.Body, StringComparison.Ordinal);
        Assert.Contains("\"tip\":5", pending.Body, StringComparison.Ordinal);

        // And derselbe Termin lässt sich nicht noch einmal kassieren
        await pos.AddAppointmentAsync(SpaSample.Paying);
        Assert.Equal("Für diesen Termin gibt es schon einen Ersatzbeleg.", pos.Error);
        Assert.Null(pos.Bill);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Given_bezahlte_Anzahlung_When_ohne_Verbindung_kassiert_wird_Then_zieht_der_Ersatzbeleg_sie_als_eigene_Zeile_ab(bool full)
    {
        // Given 30,00 oder der ganze Preis als Anzahlung auf dem Termin, bezahlt nach dem Öffnen der Kassa: nur die danach vorausgeladene Tagesliste nennt sie
        var deposit = new OpenDepositDto("Anzahlung verrechnet (Beleg WIEN-1 Nr. 7)", full ? SpaSample.Paying.Price : 30m);
        var (pos, stub, api, cache) = await OfflinePosAsync();
        stub.Down = false;
        var owner = TestData.Owner();
        stub.On("GET /api/system/status", new SystemStatus("0.9.0", "Development", DateTimeOffset.UtcNow))
            .On("GET /api/auth/me", owner with { Access = owner.Access! with { TenantId = cache.Tenant!.Value } })
            .On($"GET /api/locations/{SpaSample.LocationId}/resources", SpaSample.Resources)
            .On($"GET /api/locations/{SpaSample.LocationId}/calendar?date=2026-10-19", SpaSample.CalendarDay())
            .On($"GET /api/pos/locations/{SpaSample.LocationId}/day-list?date=2026-10-19",
                new PosDayListDto([SpaSample.DayEntry(SpaSample.Paying) with { OpenDeposits = [deposit] }], [], []));
        var main = new MainViewModel(stub.Client(cache), time: new SampleTime());
        await main.StartAsync();
        var shell = Assert.IsType<ShellViewModel>(main.Content);
        await shell.Calendar.LoadAsync();
        await shell.PrefetchAsync(Ct);
        Assert.Contains(stub.Calls, c => c.Route == $"GET /api/pos/locations/{SpaSample.LocationId}/day-list?date=2026-10-25");
        stub.Down = true;
        await api.GetAsync<List<LocationDto>>("api/locations", Ct);
        var rest = SpaSample.Paying.Price - deposit.Amount;

        // When der Termin mit einem Artikel auf die Rechnung kommt, der Artikel wieder weggeht und bar bezahlt wird
        await pos.AddAppointmentAsync(SpaSample.Paying);
        await pos.AddArticleCommand.ExecuteAsync(SpaSample.Articles[0]);
        Assert.Equal(rest + SpaSample.Articles[0].Price, pos.Bill!.Open);
        await pos.RemoveLineCommand.ExecuteAsync(pos.Lines[1]);
        Assert.Equal((SpaSample.Paying.Price, rest), (pos.Bill!.Total, pos.Bill.Open));
        pos.FillRestCommand.Execute(pos.Payments.First(p => p.Method == PaymentMethod.Cash));
        Assert.True(pos.CanPay);
        await pos.PayCommand.ExecuteAsync(null);

        // Then nennt der Ersatzbeleg den Rest und die Anzahlung mit dem Text des Servers
        var pending = Assert.Single(cache.Pending);
        var receipt = pending.Substitute!;
        Assert.Equal((rest, rest), (receipt.Total, receipt.Lines.Sum(l => l.Amount)));
        Assert.Equal(-deposit.Amount, Assert.Single(receipt.Lines, l => l.Description == deposit.Description).Amount);

        // And die Nacherfassung bekommt dieselbe Summe und den Termin nur einmal
        var input = System.Text.Json.JsonSerializer.Deserialize<SubstituteReceiptInput>(pending.Body, ApiClient.Json)!;
        Assert.Equal((rest, rest), (input.Total, input.Payments!.Sum(p => p.Amount)));
        Assert.Equal(SpaSample.Paying.Id, Assert.Single(input.AppointmentIds!));
    }

    [Theory]
    [InlineData("ohne Anzahlung", false)]
    [InlineData("nicht in der Liste", true)]
    [InlineData("keine Liste gespeichert", true)]
    public async Task Ist_die_Anzahlung_ohne_Verbindung_unbekannt_steht_ein_Hinweis_und_Kassieren_bleibt_moeglich(string state, bool hint)
    {
        var (pos, _, _, _) = await OfflinePosAsync();
        var appointment = state switch
        {
            "nicht in der Liste" => SpaSample.Paying with { Id = Guid.NewGuid() },
            "keine Liste gespeichert" => SpaSample.Paying with { Start = SpaSample.Paying.Start.AddDays(1), End = SpaSample.Paying.End.AddDays(1) },
            _ => pos.Unbilled.First(r => r.Appointment is not null).Appointment!,
        };

        await pos.AddAppointmentAsync(appointment);

        Assert.True(pos.ShowSubstituteInfo);
        Assert.Equal(hint, pos.SubstituteMessage.Contains(UiText.T("pos.offline.depositUnknown"), StringComparison.Ordinal));
        pos.FillRestCommand.Execute(pos.Payments.First(p => p.Method == PaymentMethod.Cash));
        Assert.True(pos.PayCommand.CanExecute(null));
    }

    [Fact]
    public async Task Given_Ersatzbeleg_vorgemerkt_When_die_Verbindung_zurueck_ist_Then_wird_er_nacherfasst_und_die_Vormerkung_ist_weg()
    {
        var (pos, stub, api, cache) = await OfflinePosAsync();
        await pos.AddAppointmentAsync(SpaSample.Paying);
        pos.FillRestCommand.Execute(pos.Payments.First(p => p.Method == PaymentMethod.Card));
        await pos.PayCommand.ExecuteAsync(null);
        Assert.Single(cache.Pending);

        stub.Down = false;
        stub.On(ReenterRoute, SpaSample.Receipt());
        var sent = await api.SyncAsync(Ct);

        Assert.Equal(1, sent);
        Assert.Empty(cache.Pending);
        Assert.Empty(cache.Failed);
        var body = stub.Calls.Single(c => c.Route == ReenterRoute).Body!;
        Assert.Contains("\"method\":\"Card\"", body, StringComparison.Ordinal);
        Assert.Contains("\"number\":\"E-WIEN-1-", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Given_die_Kasse_lehnt_die_Nacherfassung_ab_Then_bleibt_der_Ersatzbeleg_stehen_und_laesst_sich_nur_erneut_senden()
    {
        var (pos, stub, api, cache) = await OfflinePosAsync();
        cache.User = new OfflineUser("anna", "Anna");
        await pos.AddAppointmentAsync(SpaSample.Paying);
        pos.FillRestCommand.Execute(pos.Payments.First(p => p.Method == PaymentMethod.Cash));
        await pos.PayCommand.ExecuteAsync(null);

        // When die Kasse ablehnt, weil der Termin inzwischen an einem anderen Gerät abgerechnet wurde
        stub.Down = false;
        stub.On(ReenterRoute, new { title = "Dieser Termin steht schon auf einer Rechnung." }, HttpStatusCode.Conflict);
        await api.SyncAsync(Ct);

        // Then steht er unter „nicht übernommen“ und lässt sich nicht abhaken: das Geld ist kassiert
        var failed = Assert.Single(cache.Failed);
        Assert.False(failed.CanDismiss);
        Assert.True(failed.CanRetry);
        Assert.NotNull(failed.Substitute);
        cache.DismissFailed(failed.Id);
        Assert.Single(cache.Failed);

        // When der Grund geklärt ist und erneut gesendet wird
        stub.On(ReenterRoute, SpaSample.Receipt());
        cache.User = new OfflineUser("ben", "Ben");
        cache.Retry(failed.Id);
        // Erneut gesendet bleibt er Annas Ersatzbeleg und wartet auf ihre Anmeldung (T-398)
        Assert.Equal("anna", Assert.Single(cache.Pending).UserId);
        Assert.Equal(0, await api.SyncAsync(Ct));
        cache.User = new OfflineUser("anna", "Anna");
        await api.SyncAsync(Ct);

        // Then ist der Ersatzbeleg nacherfasst
        Assert.Empty(cache.Pending);
        Assert.Empty(cache.Failed);
    }

    [Fact]
    public async Task Given_Ersatzbelege_ausgegeben_Then_stehen_sie_unter_Belege_lassen_sich_zeigen_und_verschwinden_nach_der_Nacherfassung()
    {
        // Given zwei Ersatzbelege ohne Verbindung
        var (pos, stub, api, cache) = await OfflinePosAsync();
        Assert.False(pos.HasSubstitutes);
        await pos.AddAppointmentAsync(SpaSample.Paying);
        pos.FillRestCommand.Execute(pos.Payments.First(p => p.Method == PaymentMethod.Cash));
        await pos.PayCommand.ExecuteAsync(null);
        await pos.AddArticleCommand.ExecuteAsync(SpaSample.Articles[0]);
        pos.FillRestCommand.Execute(pos.Payments.First(p => p.Method == PaymentMethod.Card));
        await pos.PayCommand.ExecuteAsync(null);

        // Then stehen beide in der Liste, der älteste zuerst, mit Nummer, Betrag und Stand
        Assert.True(pos.HasSubstitutes);
        Assert.Equal("Ersatzbelege, noch nicht nacherfasst (2)", pos.SubstitutesTitle);
        Assert.All(pos.Substitutes, s => Assert.Equal(UiText.T("pos.offline.waiting"), s.State));
        Assert.All(pos.Substitutes, s => Assert.StartsWith("E-WIEN-1-", s.Number, StringComparison.Ordinal));
        Assert.Equal("89,00 €", pos.Substitutes[0].Total);

        // When einer gewählt wird, Then steht er rechts als Ersatzbeleg, ohne Storno und ohne Empfänger
        pos.SelectedSubstitute = pos.Substitutes[0];
        Assert.True(pos.HasShownReceipt);
        Assert.True(pos.SelectedReceipt!.IsSubstitute);
        Assert.False(pos.SelectedReceipt.CanVoid);
        Assert.False(pos.SelectedReceipt.CanAddRecipient);
        Assert.Null(pos.SelectedReceiptItem);

        // When die Kasse den zweiten nacherfasst hat und den ersten ablehnt
        stub.Down = false;
        stub.On(ReenterRoute, new { title = "Dieser Termin steht schon auf einer Rechnung." }, HttpStatusCode.Conflict);
        cache.Complete(cache.Pending[1].Id);
        await api.SyncAsync(Ct);

        // Then bleibt nur der abgelehnte stehen, mit dem Grund
        var rejected = Assert.Single(pos.Substitutes);
        Assert.True(rejected.IsRejected);
        Assert.Equal("nicht übernommen: Dieser Termin steht schon auf einer Rechnung.", rejected.State);
        Assert.Equal("Ersatzbelege, noch nicht nacherfasst (1)", pos.SubstitutesTitle);

        // When der Grund geklärt ist und erneut gesendet wird, Then ist die Liste leer und rechts steht nichts mehr
        stub.On(ReenterRoute, SpaSample.Receipt());
        stub.On($"GET /api/pos/registers/{SpaSample.Register.Id}/receipts?date=2026-10-19", new List<ReceiptDto>());
        await pos.RetrySubstituteCommand.ExecuteAsync(rejected);
        Assert.False(pos.HasSubstitutes);
        Assert.Null(pos.SelectedSubstitute);
        Assert.False(pos.HasShownReceipt);
    }

    [Fact]
    public async Task Given_keine_Verbindung_When_Eintritt_kassiert_wird_Then_steht_er_mit_dem_Preis_der_Tagesliste_auf_dem_Ersatzbeleg()
    {
        // Given die Tagesliste mit einem Eintritt für zwei Personen in die Sauna (58,00) und einem ohne Artikel am Bereich
        var (pos, _, _, cache) = await OfflinePosAsync();
        await pos.LoadDayAsync();
        var visits = SpaSample.UnbilledVisits();
        var sauna = visits[0];
        var relax = visits[1];

        // When der Eintritt in die Sauna auf die Rechnung kommt
        await pos.AddVisitAsync(sauna);

        // Then steht er mit Personenzahl und dem Preis der Tagesliste auf der Rechnung ohne Verbindung
        Assert.True(pos.IsSubstitute);
        Assert.Null(pos.Error);
        var line = Assert.Single(pos.Bill!.Lines);
        Assert.Equal((BillLineKind.AreaVisit, 2, sauna.Id), (line.Kind, line.Quantity, line.AreaVisitId));
        var price = SpaSample.DayEntry(sauna).Price!.Value;
        Assert.Equal(price, pos.Bill.Open);
        Assert.Equal(sauna.CustomerName, pos.Bill.CustomerName);

        // And ein Eintritt ohne bekannten Preis lässt sich ohne Verbindung nicht kassieren
        await pos.AddVisitAsync(relax);
        Assert.Equal("Der Preis dieses Eintritts ist ohne Verbindung nicht bekannt. Den Betrag notieren und mit Verbindung kassieren.", pos.Error);
        Assert.Single(pos.Bill.Lines);

        // When bezahlt wird, Then nennt die Vormerkung den Eintritt, und er lässt sich nicht noch einmal kassieren
        pos.FillRestCommand.Execute(pos.Payments.First(p => p.Method == PaymentMethod.Card));
        await pos.PayCommand.ExecuteAsync(null);
        var pending = Assert.Single(cache.Pending);
        Assert.Contains($"\"areaVisitIds\":[\"{sauna.Id}\"]", pending.Body, StringComparison.Ordinal);
        Assert.Equal(price, pending.Substitute!.Total);
        await pos.AddVisitAsync(sauna);
        Assert.Equal("Für diesen Eintritt gibt es schon einen Ersatzbeleg.", pos.Error);
    }

    [Fact]
    public async Task Given_keine_Verbindung_When_mit_Gutschein_bezahlt_werden_soll_Then_lehnt_die_Kassa_ab_und_parken_geht_nicht()
    {
        var (pos, _, _, cache) = await OfflinePosAsync();
        await pos.AddAppointmentAsync(SpaSample.Paying);

        var voucher = pos.Payments.First(p => p.IsVoucher);
        voucher.Amount = "89";
        voucher.VoucherCode = "K7M3-Q9XA-B2CD";
        await pos.PayCommand.ExecuteAsync(null);

        Assert.Equal(UiText.T("pos.offline.paymentsOnly"), pos.Error);
        Assert.Empty(cache.Pending);
        Assert.NotNull(pos.Bill);

        await pos.ParkBillCommand.ExecuteAsync(null);
        Assert.Equal("Ohne Verbindung lässt sich die Rechnung nicht parken. Bezahlen oder verwerfen.", pos.Error);
        Assert.NotNull(pos.Bill);

        await pos.DiscardBillCommand.ExecuteAsync(null);
        Assert.Null(pos.Bill);
        Assert.False(pos.IsSubstitute);
    }

    [Fact]
    public async Task Given_keine_Verbindung_und_kein_lokaler_Stand_Then_bleibt_es_beim_Hinweis_auf_die_Verbindung()
    {
        // Einzelplatz: kein lokaler Stand, also auch kein Ersatzbeleg
        var stub = new StubApi()
            .On("GET /api/locations", new List<LocationDto> { SpaSample.Vienna })
            .On("GET /api/pos/registers", new List<CashRegisterDto> { SpaSample.Register })
            .On("GET /api/pos/articles", SpaSample.Articles);
        var pos = new PosViewModel(stub.Client(), new SampleTime());
        await pos.InitializeAsync(SpaSample.LocationId);
        stub.Down = true;

        await pos.AddAppointmentAsync(SpaSample.Paying);

        Assert.False(pos.IsSubstitute);
        Assert.Null(pos.Bill);
        Assert.NotNull(pos.Error);
    }

    [Fact]
    public void Der_Bon_des_Ersatzbelegs_nennt_Nummer_Summe_Zahlung_und_dass_der_signierte_Beleg_folgt()
    {
        var receipt = SpaSample.Receipt() with { Number = 0, Tip = 5m, SubstituteNumber = "E-WIEN-1-20261019-114000-7F", SubstituteIssuedAt = SpaSample.At(11, 40) };

        var text = PosViewModel.SubstituteText(receipt, TimeZoneInfo.FindSystemTimeZoneById("Europe/Vienna"), "EUR", 42);

        Assert.Contains("ERSATZBELEG", text, StringComparison.Ordinal);
        Assert.Contains("E-WIEN-1-20261019-114000-7F", text, StringComparison.Ordinal);
        Assert.Contains("Summe inkl. USt", text, StringComparison.Ordinal);
        Assert.Contains("138,80", text, StringComparison.Ordinal);
        Assert.Contains("Trinkgeld (kein Umsatz)", text, StringComparison.Ordinal);
        Assert.Contains("Rückgeld", text, StringComparison.Ordinal);
        Assert.Contains("Der signierte Beleg wird nacherfasst", text, StringComparison.Ordinal);
        Assert.All(text.Split('\n'), line => Assert.True(line.Length <= 42, line));
    }

    [Fact]
    public void Der_Bon_des_Ersatzbelegs_bricht_lange_Positionen_um_und_bleibt_linksbuendig()
    {
        var line = SpaSample.Receipt().Lines[0] with { Description = "Anzahlung Rückenmassage Express 19.12.2026 11:15", Quantity = 1 };
        var receipt = SpaSample.Receipt() with { Number = 0, SubstituteNumber = "E-WIEN-1", SubstituteIssuedAt = SpaSample.At(11, 40), Lines = [line], IsPractice = true };

        foreach (var width in new[] { 32, 48 })
        {
            var rows = PosViewModel.SubstituteText(receipt, TimeZoneInfo.Utc, "EUR", width).Split('\n');

            Assert.All(rows, row => Assert.True(row.Length <= width, row));
            var first = Array.FindIndex(rows, r => r.StartsWith("Anzahlung", StringComparison.Ordinal));
            var text = new List<string> { rows[first].Split("  ")[0].Trim() };
            for (var next = first + 1; rows[next].Length > 0 && rows[next][0] != '-'; next++)
            {
                text.Add(rows[next].Trim());
            }

            Assert.Equal("Anzahlung Rückenmassage Express 19.12.2026 11:15", string.Join(' ', text));
            Assert.All(rows.Where(r => r.Length > 0), r => Assert.False(r.StartsWith(' ')));
        }
    }
}
