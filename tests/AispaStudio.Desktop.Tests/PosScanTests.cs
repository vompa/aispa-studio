using System.Net;
using System.Text.Json;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.Tests;

/// <summary>T-507: Was die Kassa mit wartenden Scans macht, wenn sich währenddessen Zahlung, Rechnung oder Kasse ändern.</summary>
public sealed partial class PosScanTests
{
    private static readonly CashRegisterDto First = SpaSample.Register;
    private static readonly CashRegisterDto Second = SpaSample.Register with { Id = Guid.NewGuid(), Code = "WIEN-2" };
    private static readonly PaymentTerminalDto Terminal = new(Guid.NewGuid(), SpaSample.LocationId, "Empfang", TerminalProvider.Local, "192.168.1.50", true);

    private static readonly string[] Codes = ["111", "222", "333"];

    /// <summary>Barcodes der ersten drei Artikel im Katalog der Artikelspalte.</summary>
    private static readonly string[] Barcodes = ["4012345000001", "4012345000002", "4012345000003"];

    private sealed class SampleTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => SpaSample.At(11, 40);
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.FindSystemTimeZoneById("Europe/Vienna");
    }

    /// <summary>Kassa-Server mit zwei Kassen; jede Rechnung behält Kennung, Kasse und Zeilen. Die Codes 111, 222 und 333 sind die ersten drei Artikel.</summary>
    private sealed class Server
    {
        public StubApi Api { get; } = new();
        public Dictionary<Guid, BillDto> Bills { get; } = [];
        public string? Guest { get; set; } = "Laufkundschaft";

        public Server()
        {
            Api.On("GET /api/locations", new List<LocationDto> { SpaSample.Vienna })
                .On("GET /api/pos/registers", new List<CashRegisterDto> { First, Second })
                .On("GET /api/pos/articles", SpaSample.Articles)
                .On($"GET /api/pos/terminals?locationId={SpaSample.LocationId}", new List<PaymentTerminalDto> { Terminal })
                .On($"GET /api/pos/locations/{SpaSample.LocationId}/day-list?date=2026-10-19", SpaSample.DayList())
                .On($"GET /api/pos/registers/{First.Id}/bills", new List<BillDto>())
                .On($"GET /api/pos/registers/{Second.Id}/bills", new List<BillDto>());
            foreach (var (code, article) in Codes.Zip(SpaSample.Articles))
            {
                Api.On(ByCode(code), article);
            }

            var catalog = Barcodes.Zip(SpaSample.Articles, (barcode, a) => new PosCatalogArticleDto(a.Id, a.Name, a.Price, a.TaxCategory, a.Category, barcode, null, null)).ToList();
            Api.On($"GET /api/pos/locations/{SpaSample.LocationId}/catalog", new PosCatalogDto(catalog, []));
            foreach (var (barcode, article) in Barcodes.Zip(SpaSample.Articles))
            {
                Api.On(ByCode(barcode), article);
            }

            Api.OnJson("POST /api/pos/bills", body =>
            {
                var input = JsonSerializer.Deserialize<BillInput>(body!, ApiClient.Json)!;
                var id = input.Id ?? Guid.NewGuid();
                var bill = Add(id, input.RegisterId, Guest);
                return Bills[id] = bill with { Lines = [.. input.AppointmentIds.Select(_ => AppointmentLine())] };
            });
        }

        private static BillLineDto AppointmentLine() =>
            new(Guid.NewGuid(), BillLineKind.Appointment, "Termin", 1, 95, 0, 95, 0, TaxCategory.Normal, 20, Guid.Empty, null);

        public BillDto Add(Guid id, Guid register, string? name)
        {
            var bill = new BillDto(id, register, null, name, BillStatus.Open, [], 0, 0, 0, []);
            Bills[id] = bill;
            Api.OnJson($"POST /api/pos/bills/{id}/lines", body =>
            {
                var line = JsonSerializer.Deserialize<BillLineInput>(body!, ApiClient.Json)!;
                var article = SpaSample.Articles.FirstOrDefault(a => a.Id == line.ArticleId) ?? SpaSample.Articles[0] with { Name = "Termin" };
                List<BillLineDto> lines = [.. Bills[id].Lines, new(Guid.NewGuid(), BillLineKind.Article, article.Name, 1, article.Price, 0, article.Price, 0, article.TaxCategory, 20, Guid.Empty, null, ArticleId: article.Id)];
                return Bills[id] = Bills[id] with { Lines = lines, Total = lines.Sum(l => l.Amount), Open = lines.Sum(l => l.Amount) };
            });
            Api.OnJson($"GET /api/pos/bills/{id}", _ => Bills[id]);
            return bill;
        }
    }

    private static string ByCode(string code) => $"GET /api/pos/articles/by-barcode?code={code}";

    private static async Task<(PosViewModel Pos, Server Server)> Open()
    {
        var server = new Server();
        var pos = new PosViewModel(server.Api.Client(), new SampleTime(), cardPoll: TimeSpan.FromMilliseconds(1));
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.LoadDayAsync();
        pos.Register = pos.Registers.First(r => r.Id == First.Id);
        return (pos, server);
    }

    private static async Task Arrived(StubApi api, string route)
    {
        var limit = DateTime.UtcNow.AddSeconds(10);
        while (api.Calls.ToList().All(c => c.Route != route))
        {
            Assert.True(DateTime.UtcNow < limit, $"Die Anfrage {route} kam nicht an.");
            await Task.Delay(2, TestContext.Current.CancellationToken);
        }
    }

    private static Task Scan(PosViewModel pos, string code)
    {
        pos.ScanText += code;
        return pos.ScanCommand.ExecuteAsync(null);
    }

    [Fact]
    public async Task Eine_genehmigte_Zahlung_am_Terminal_bleibt_stehen_wenn_noch_ein_Artikel_gescannt_wird()
    {
        var (pos, server) = await Open();
        await Scan(pos, "111");
        var bill = pos.Bill!;
        var approved = new CardPaymentDto(Guid.NewGuid(), bill.Id, Terminal.Id, bill.Open, "EUR", CardPaymentStatus.Approved, null, null, null, null, "42", null, SpaSample.At(11, 40), null);
        server.Api.On($"POST /api/pos/bills/{bill.Id}/card-payments", approved with { Status = CardPaymentStatus.Pending })
            .On($"GET /api/pos/card-payments/{approved.Id}", approved);
        var card = pos.Payments.First(p => p.IsCard);
        await pos.StartCardPaymentCommand.ExecuteAsync(card);
        Assert.True(card.IsApproved);
        var amount = card.Amount;

        await Scan(pos, "222");

        Assert.Equal(2, pos.Lines.Count);
        Assert.Equal(approved.Id, card.CardPayment?.Id);
        Assert.Equal(amount, card.Amount);
        await pos.ParkBillCommand.ExecuteAsync(null);
        Assert.NotNull(pos.Bill);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Wartende_Scans_kommen_noch_auf_ihre_Rechnung_bevor_geparkt_oder_eine_andere_geoeffnet_wird(bool park)
    {
        var (pos, server) = await Open();
        var other = server.Add(Guid.NewGuid(), First.Id, "Anna Zweitgast");
        await Scan(pos, "111");
        var mine = pos.Bill!.Id;
        var slow = new TaskCompletionSource();
        server.Api.Hold(ByCode("222"), slow.Task);
        Task[] scans = [Scan(pos, "222"), Scan(pos, "333")];
        await Arrived(server.Api, ByCode("222"));

        var leave = park ? pos.ParkBillCommand.ExecuteAsync(null) : pos.OpenBillByIdAsync(other.Id);
        slow.SetResult();
        await Task.WhenAll([.. scans, leave]);

        Assert.Equal(3, server.Bills[mine].Lines.Count);
        Assert.Empty(server.Bills[other.Id].Lines);
        Assert.Equal(2, server.Bills.Count);
        Assert.Equal(park ? null : other.Id, pos.Bill?.Id);
    }

    [Fact]
    public async Task Nach_dem_Wechsel_der_Kasse_nennt_die_Kassa_jeden_wartenden_Code()
    {
        var (pos, server) = await Open();
        await Scan(pos, "111");
        var slow = new TaskCompletionSource();
        server.Api.Hold(ByCode("222"), slow.Task);
        Task[] scans = [Scan(pos, "222"), Scan(pos, "333")];
        await Arrived(server.Api, ByCode("222"));

        pos.Register = pos.Registers.First(r => r.Id == Second.Id);
        slow.SetResult();
        await Task.WhenAll(scans);

        Assert.Null(pos.Bill);
        Assert.Contains("222", pos.Error, StringComparison.Ordinal);
        Assert.Contains("333", pos.Error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Wechselt_die_Kasse_waehrend_die_erste_Rechnung_entsteht_bleibt_sie_an_der_vorigen()
    {
        var (pos, server) = await Open();
        var slow = new TaskCompletionSource();
        server.Api.Hold("POST /api/pos/bills", slow.Task);
        var scan = Scan(pos, "111");
        await Arrived(server.Api, "POST /api/pos/bills");

        pos.Register = pos.Registers.First(r => r.Id == Second.Id);
        slow.SetResult();
        await scan;

        Assert.Null(pos.Bill);
        var bill = Assert.Single(server.Bills.Values);
        Assert.Equal((First.Id, 1), (bill.RegisterId, bill.Lines.Count));
        await Scan(pos, "222");
        Assert.Equal(Second.Id, pos.Bill?.RegisterId);
    }

    /// <summary>Enter im Suchfeld: wie die Taste nichts, solange der Befehl gesperrt ist.</summary>
    private static Task Enter(IAsyncRelayCommand command) => command.CanExecute(null) ? command.ExecuteAsync(null) : Task.CompletedTask;

    [Theory]
    [InlineData(2)]
    [InlineData(0)]
    public async Task Schnelle_Scans_im_Suchfeld_der_Artikelspalte_sind_je_ein_eigener_Artikel(int unknownAt)
    {
        var (pos, server) = await Open();
        var panel = pos.ArticlePanel;
        var slow = new TaskCompletionSource();
        server.Api.Hold("POST /api/pos/bills", slow.Task);
        List<string> codes = [.. Barcodes];
        codes.Insert(unknownAt, "9999999999999");

        List<Task> scans = [];
        foreach (var code in codes)
        {
            panel.SearchText += code;
            scans.Add(Enter(panel.SubmitSearchCommand));
        }

        slow.SetResult();
        await Task.WhenAll(scans);

        Assert.Equal(3, Assert.Single(server.Bills.Values).Lines.Count);
        Assert.Contains("9999999999999", panel.SearchError, StringComparison.Ordinal);
        Assert.Equal("", panel.SearchText);

        // Die nächste Eingabe nach der Folge beendet die Meldung.
        panel.SearchText = Barcodes[0];
        await Enter(panel.SubmitSearchCommand);
        Assert.Null(panel.SearchError);
    }

    [Fact]
    public async Task Scan_und_Kachel_ohne_offene_Rechnung_ergeben_eine_Rechnung_mit_beiden_Artikeln()
    {
        var (pos, server) = await Open();
        var slow = new TaskCompletionSource();
        server.Api.Hold("POST /api/pos/bills", slow.Task);
        var scan = Scan(pos, "111");
        await Arrived(server.Api, "POST /api/pos/bills");

        var tile = pos.AddArticleByIdAsync(SpaSample.Articles[1].Id);
        slow.SetResult();
        await Task.WhenAll(scan, tile);

        Assert.Equal(2, Assert.Single(server.Bills.Values).Lines.Count);
        Assert.Equal(2, pos.Lines.Count);
    }

    [Fact]
    public async Task Ohne_Verbindung_nennt_die_Meldung_jeden_nicht_gebuchten_Code_bis_er_nachgebucht_ist()
    {
        var (pos, server) = await Open();
        server.Api.Down = true;
        await Scan(pos, "222");
        await Scan(pos, "333");

        Assert.Contains("222", pos.MissedText, StringComparison.Ordinal);
        Assert.Contains("333", pos.MissedText, StringComparison.Ordinal);
        Assert.Null(pos.Error);

        server.Api.Down = false;
        await Scan(pos, "222");

        Assert.DoesNotContain("222", pos.MissedText, StringComparison.Ordinal);
        Assert.Contains("333", pos.MissedText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Ein_Scan_hinter_getipptem_Suchtext_zaehlt_fuer_sich_und_der_Text_bleibt_stehen()
    {
        var (pos, server) = await Open();
        pos.ScanText = "Anna ";

        await Scan(pos, Barcodes[0]);

        Assert.Single(Assert.Single(server.Bills.Values).Lines);
        Assert.Equal("Anna ", pos.ScanText);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Ein_Scan_waehrend_Bezahlen_wartet_auf_das_Ergebnis(bool paid)
    {
        var (pos, server) = await Open();
        await Scan(pos, "111");
        var bill = pos.Bill!.Id;
        var checkout = $"POST /api/pos/bills/{bill}/checkout";
        if (paid)
        {
            server.Api.On(checkout, SpaSample.Receipt());
        }
        else
        {
            server.Api.On(checkout, null, HttpStatusCode.Conflict);
        }

        var slow = new TaskCompletionSource();
        server.Api.Hold(checkout, slow.Task);
        pos.FillRestCommand.Execute(pos.Payments.First(p => p.Method == PaymentMethod.Cash));
        var pay = pos.PayCommand.ExecuteAsync(null);
        await Arrived(server.Api, checkout);

        var scan = Task.WhenAll(Scan(pos, "Anna"), Scan(pos, "222"));
        slow.SetResult();
        await Task.WhenAll(pay, scan);

        Assert.DoesNotContain("Anna", pos.MissedText ?? "", StringComparison.Ordinal);
        Assert.Equal(paid ? 1 : 2, Assert.Single(server.Bills.Values).Lines.Count);
        if (paid)
        {
            Assert.NotNull(pos.Receipt);
            Assert.Contains("222", pos.MissedText, StringComparison.Ordinal);
        }
        else
        {
            Assert.False(string.IsNullOrEmpty(pos.Error));
        }
    }

    [Fact]
    public async Task Nach_dem_Bezahlen_wartet_der_naechste_Scan_nicht_auf_Tagesliste_und_Druck()
    {
        var (pos, server) = await Open();
        await Scan(pos, "111");
        var bill = pos.Bill!.Id;
        server.Api.On($"POST /api/pos/bills/{bill}/checkout", SpaSample.Receipt());
        pos.FillRestCommand.Execute(pos.Payments.First(p => p.Method == PaymentMethod.Cash));
        var slow = new TaskCompletionSource();
        server.Api.Hold($"GET /api/pos/locations/{SpaSample.LocationId}/day-list?date=2026-10-19", slow.Task);
        var pay = pos.PayCommand.ExecuteAsync(null);
        var limit = DateTime.UtcNow.AddSeconds(10);
        while (pos.Receipt is null)
        {
            Assert.True(DateTime.UtcNow < limit, "Der Beleg kam nicht.");
            await Task.Delay(2, TestContext.Current.CancellationToken);
        }

        var scan = Scan(pos, "222");
        await Arrived(server.Api, ByCode("222"));

        slow.SetResult();
        await Task.WhenAll(pay, scan);
        Assert.Equal(2, server.Bills.Count);
    }

    /// <summary>„111“ liegt auf der Rechnung, bar ist gefüllt, die Antwort auf „Bezahlen“ steht noch aus.</summary>
    private static async Task<(Task Pay, TaskCompletionSource Gate, Guid Bill)> Paying(PosViewModel pos, Server server, bool succeeds = true)
    {
        await Scan(pos, "111");
        var bill = pos.Bill!.Id;
        var checkout = $"POST /api/pos/bills/{bill}/checkout";
        if (succeeds)
        {
            server.Api.On(checkout, SpaSample.Receipt());
        }
        else
        {
            server.Api.On(checkout, new { title = "Karte abgelehnt." }, HttpStatusCode.Conflict);
        }

        var gate = new TaskCompletionSource();
        server.Api.Hold(checkout, gate.Task);
        pos.FillRestCommand.Execute(pos.Payments.First(p => p.Method == PaymentMethod.Cash));
        var pay = pos.PayCommand.ExecuteAsync(null);
        await Arrived(server.Api, checkout);
        return (pay, gate, bill);
    }

    private static async Task Until(Func<bool> condition)
    {
        var limit = DateTime.UtcNow.AddSeconds(10);
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < limit, "Der erwartete Stand kam nicht.");
            await Task.Delay(2, TestContext.Current.CancellationToken);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Alles_was_waehrend_einer_gelungenen_Zahlung_kommt_wird_in_einer_Meldung_genannt(bool scans)
    {
        var (pos, server) = await Open();
        var other = server.Add(Guid.NewGuid(), First.Id, "Anna Zweitgast");
        var (pay, gate, _) = await Paying(pos, server);

        Task[] added = scans
            ? [Scan(pos, "222"), Scan(pos, "333")]
            : [pos.AddArticleByIdAsync(SpaSample.Articles[1].Id), pos.AddArticleByIdAsync(SpaSample.Articles[2].Id)];
        var open = pos.OpenBillByIdAsync(other.Id);
        gate.SetResult();
        await Task.WhenAll([pay, .. added, open]);

        Assert.Single(Assert.Single(server.Bills.Values, b => b.Id != other.Id).Lines);
        Assert.NotNull(pos.Receipt);
        Assert.Null(pos.Bill);
        foreach (var name in scans ? ["222", "333"] : new[] { SpaSample.Articles[1].Name, SpaSample.Articles[2].Name })
        {
            Assert.Contains(name, pos.MissedText, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Waehrend_des_Drucks_kommt_auch_der_zweite_Artikel_des_naechsten_Gastes_sofort_dazu()
    {
        var (pos, server) = await Open();
        var (pay, gate, paid) = await Paying(pos, server);
        var dayList = $"GET /api/pos/locations/{SpaSample.LocationId}/day-list?date=2026-10-19";
        var before = server.Api.Calls.ToList().Count(c => c.Route == dayList);
        var slow = new TaskCompletionSource();
        server.Api.Hold(dayList, slow.Task);
        gate.SetResult();
        await Until(() => server.Api.Calls.ToList().Count(c => c.Route == dayList) > before);
        server.Api.Hold(dayList, Task.CompletedTask);

        var next = Task.WhenAll(Scan(pos, "222"), Scan(pos, "333"));
        await Until(() => next.IsCompleted);

        Assert.Equal(2, Assert.Single(server.Bills.Values, b => b.Id != paid).Lines.Count);
        slow.SetResult();
        await pay;
    }

    [Fact]
    public async Task Der_Grund_der_abgelehnten_Zahlung_steht_auch_vor_einem_unbekannten_Code()
    {
        var (pos, server) = await Open();
        var (pay, gate, _) = await Paying(pos, server, succeeds: false);

        var scan = Scan(pos, "999");
        gate.SetResult();
        await Task.WhenAll(pay, scan);

        Assert.StartsWith("Karte abgelehnt.", pos.Error, StringComparison.Ordinal);
        Assert.Contains("999", pos.Error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Scheitert_ein_Scan_waehrend_geparkt_wird_bleibt_die_Rechnung_offen()
    {
        var (pos, server) = await Open();
        await Scan(pos, "111");
        var slow = new TaskCompletionSource();
        server.Api.Hold(ByCode("999"), slow.Task);
        var scan = Scan(pos, "999");
        await Arrived(server.Api, ByCode("999"));

        var park = pos.ParkBillCommand.ExecuteAsync(null);
        slow.SetResult();
        await Task.WhenAll(scan, park);

        Assert.NotNull(pos.Bill);
        Assert.Contains("999", pos.Error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Ein_Terminklick_waehrend_ein_Scan_laeuft_ergibt_eine_Rechnung()
    {
        var (pos, server) = await Open();
        var slow = new TaskCompletionSource();
        server.Api.Hold("POST /api/pos/bills", slow.Task);
        var scan = Scan(pos, "111");
        await Arrived(server.Api, "POST /api/pos/bills");

        var appointment = pos.AddAppointmentAsync(SpaSample.Paying);
        slow.SetResult();
        await Task.WhenAll(scan, appointment);

        Assert.Equal(2, Assert.Single(server.Bills.Values).Lines.Count);
    }

    [Fact]
    public async Task Ein_Terminklick_loescht_nicht_was_waehrend_der_Zahlung_gescannt_wurde()
    {
        var (pos, server) = await Open();
        var (pay, gate, _) = await Paying(pos, server);

        var scan = Scan(pos, "222");
        var appointment = pos.AddAppointmentAsync(SpaSample.Paying);
        gate.SetResult();
        await Task.WhenAll(pay, scan, appointment);

        // Beleg und Rückgeld bleiben; der Termin steht im Hinweis.
        Assert.NotNull(pos.Receipt);
        Assert.Null(pos.Bill);
        Assert.Contains("222", pos.MissedText, StringComparison.Ordinal);
        Assert.Contains(SpaSample.Paying.CustomerName, pos.MissedText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Nach_dem_Abbruch_am_Terminal_ist_der_gescannte_Artikel_auf_der_Rechnung_und_Bezahlen_wartet_nicht()
    {
        var (pos, server) = await Open();
        await Scan(pos, "111");
        var bill = pos.Bill!;
        var pending = new CardPaymentDto(Guid.NewGuid(), bill.Id, Terminal.Id, bill.Open, "EUR", CardPaymentStatus.Pending, null, null, null, null, null, null, SpaSample.At(11, 40), null);
        var cancelled = pending with { Status = CardPaymentStatus.Cancelled };
        server.Api.On($"POST /api/pos/bills/{bill.Id}/card-payments", pending)
            .On($"GET /api/pos/card-payments/{pending.Id}", pending)
            .On($"POST /api/pos/card-payments/{pending.Id}/cancel", cancelled);
        var card = pos.Payments.First(p => p.IsCard);
        var waiting = pos.StartCardPaymentCommand.ExecuteAsync(card);
        await Until(() => card.IsWaiting);

        await Scan(pos, "222");
        server.Api.On($"GET /api/pos/card-payments/{pending.Id}", cancelled);
        await pos.CancelCardPaymentCommand.ExecuteAsync(card);
        await waiting;

        Assert.False(card.IsLocked);
        Assert.Equal(2, pos.Lines.Count);
        Assert.Null(pos.Error);
    }

    [Fact]
    public async Task Nicht_auf_der_Rechnung_steht_nur_was_wirklich_fehlt()
    {
        var (pos, server) = await Open();
        server.Api.Down = true;
        await Scan(pos, Barcodes[1]);
        await Scan(pos, "Anna");
        await Scan(pos, "999");
        Assert.DoesNotContain("Anna", pos.MissedText, StringComparison.Ordinal);

        server.Api.Down = false;
        await pos.AddArticleByIdAsync(SpaSample.Articles[1].Id);

        Assert.DoesNotContain(SpaSample.Articles[1].Name, pos.MissedText, StringComparison.Ordinal);
        Assert.Contains("999", pos.MissedText, StringComparison.Ordinal);

        await Scan(pos, "999");

        Assert.Null(pos.MissedText);
        Assert.Contains("999", pos.Error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Ein_Code_mit_Buchstaben_davor_wird_zuerst_ganz_gesucht()
    {
        var (pos, server) = await Open();
        var whole = "SETA" + Barcodes[0];
        server.Api.On(ByCode(whole), SpaSample.Articles[2]);

        await Scan(pos, whole);
        await Scan(pos, "SET-" + Barcodes[0]);

        var line = Assert.Single(Assert.Single(server.Bills.Values).Lines);
        Assert.Equal(SpaSample.Articles[2].Id, line.ArticleId);
        Assert.Equal("", pos.ScanText);
    }

    [Fact]
    public async Task Scheitert_ein_Eintrag_mit_einer_Ausnahme_kommen_die_wartenden_Codes_trotzdem_dran()
    {
        var (pos, server) = await Open();
        var slow = new TaskCompletionSource();
        server.Api.OnJson(ByCode("222"), _ => throw new InvalidOperationException("kaputt")).Hold(ByCode("222"), slow.Task);

        Task[] scans = [Scan(pos, "222"), Scan(pos, "333")];
        slow.SetResult();
        await Task.WhenAll(scans);

        Assert.Single(Assert.Single(server.Bills.Values).Lines);
        Assert.Contains("222", pos.MissedText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Der_Hinweis_bleibt_bis_jemand_ihn_schliesst_oder_die_Kasse_wechselt()
    {
        var (pos, server) = await Open();
        var other = server.Add(Guid.NewGuid(), First.Id, "Anna Zweitgast");
        server.Api.Down = true;
        await Scan(pos, "222");
        server.Api.Down = false;

        await pos.AddAppointmentAsync(SpaSample.Paying);
        var bill = pos.Bill!.Id;
        server.Api.On($"POST /api/pos/bills/{bill}/checkout", new { title = "Karte abgelehnt." }, HttpStatusCode.Conflict);
        pos.FillRestCommand.Execute(pos.Payments.First(p => p.Method == PaymentMethod.Cash));
        await pos.PayCommand.ExecuteAsync(null);
        Assert.Equal("Karte abgelehnt.", pos.Error);
        await pos.RefreshCommand.ExecuteAsync(null);
        await pos.ParkBillCommand.ExecuteAsync(null);
        await pos.OpenBillByIdAsync(other.Id);
        Assert.Contains("222", pos.MissedText, StringComparison.Ordinal);

        pos.CloseMissedCommand.Execute(null);
        Assert.Null(pos.MissedText);

        server.Api.Down = true;
        await Scan(pos, "333");
        pos.Register = pos.Registers.First(r => r.Id == Second.Id);
        Assert.Null(pos.MissedText);
    }

    [Fact]
    public async Task Derselbe_Artikel_steht_einmal_mit_Stueckzahl_egal_ob_Scan_oder_Kachel()
    {
        var (pos, server) = await Open();
        var name = SpaSample.Articles[1].Name;
        server.Api.Down = true;
        await Scan(pos, Barcodes[1]);
        await Scan(pos, Barcodes[1]);
        await pos.AddArticleByIdAsync(SpaSample.Articles[1].Id);

        Assert.Equal(2, pos.MissedText!.Split(name).Length);
        Assert.Contains($"3 × {name}", pos.MissedText, StringComparison.Ordinal);
        Assert.DoesNotContain(Barcodes[1], pos.MissedText, StringComparison.Ordinal);

        server.Api.Down = false;
        await Scan(pos, Barcodes[1]);
        Assert.Contains($"2 × {name}", pos.MissedText, StringComparison.Ordinal);
        await Scan(pos, Barcodes[1]);
        await Scan(pos, Barcodes[1]);
        Assert.Null(pos.MissedText);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Ein_Scan_nach_dem_Klick_auf_Termin_oder_Gutschein_ergibt_keine_zweite_Rechnung(bool appointment)
    {
        var (pos, server) = await Open();
        var slow = new TaskCompletionSource();
        server.Api.Hold("POST /api/pos/bills", slow.Task);
        pos.VoucherValue = "50";
        var click = appointment ? pos.AddAppointmentAsync(SpaSample.Paying) : pos.SellVoucherCommand.ExecuteAsync(null);
        await Arrived(server.Api, "POST /api/pos/bills");

        var scan = Scan(pos, "111");
        slow.SetResult();
        await Task.WhenAll(click, scan);

        Assert.Equal(2, Assert.Single(server.Bills.Values).Lines.Count);
    }

    [Fact]
    public async Task Anzahlung_kassieren_wartet_auf_den_laufenden_Scan()
    {
        var (pos, server) = await Open();
        server.Api.On($"GET /api/appointments/{SpaSample.Paying.Id}/deposit/register", new RegisterDepositDto(true, 30m, 100m, "EUR", null));
        pos.Dialogs = new FakeDialogs().Answer(ConfirmChoice.Confirmed, "30");
        var slow = new TaskCompletionSource();
        server.Api.Hold(ByCode("111"), slow.Task);
        var scan = Scan(pos, "111");
        await Arrived(server.Api, ByCode("111"));

        var deposit = pos.AddDepositAsync(SpaSample.Paying);
        slow.SetResult();
        await Task.WhenAll(scan, deposit);

        Assert.Equal(2, server.Bills.Count);
        Assert.All(server.Bills.Values, b => Assert.Single(b.Lines));
    }

    [Fact]
    public async Task Scheitert_ein_Scan_kommen_die_Teile_einer_Gruppe_trotzdem_auf_die_Rechnung()
    {
        var (pos, server) = await Open();
        await Scan(pos, "111");
        var slow = new TaskCompletionSource();
        server.Api.Hold(ByCode("999"), slow.Task);
        var scan = Scan(pos, "999");
        await Arrived(server.Api, ByCode("999"));

        var group = Task.WhenAll(pos.AddAppointmentAsync(SpaSample.Paying), pos.AddAppointmentAsync(SpaSample.Paying));
        slow.SetResult();
        await Task.WhenAll(scan, group);

        Assert.Equal(3, pos.Lines.Count);
        Assert.Contains("999", pos.Error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Mit_kassieren_bucht_den_Artikel_auch_wenn_der_Hinweis_noch_steht()
    {
        var server = new Server();
        var shell = new ShellViewModel(server.Api.Client(), TestData.Owner(), null, new SampleTime(), new ThemeController(new MemorySettingsStore()), "Test", () => Task.CompletedTask);
        await shell.Pos.InitializeAsync(SpaSample.LocationId);
        server.Api.Down = true;
        await Scan(shell.Pos, "222");
        server.Api.Down = false;

        await shell.CheckoutAsync(SpaSample.Paying, SpaSample.Articles[0].Id);

        Assert.Equal(2, shell.Pos.Lines.Count);
    }

    [Fact]
    public async Task An_einer_anderen_Kasse_wird_waehrend_der_Zahlung_normal_gebucht()
    {
        var (pos, server) = await Open();
        var (pay, gate, paid) = await Paying(pos, server);

        pos.Register = pos.Registers.First(r => r.Id == Second.Id);
        var scan = Scan(pos, "222");
        await Until(() => scan.IsCompleted);
        gate.SetResult();
        await pay;

        Assert.Null(pos.MissedText);
        var next = Assert.Single(server.Bills.Values, b => b.Id != paid);
        Assert.Equal((Second.Id, 1), (next.RegisterId, next.Lines.Count));
        Assert.Equal(next.Id, pos.Bill?.Id);
    }

    [Fact]
    public async Task Eine_Ausnahme_beim_Bezahlen_wird_gemeldet_und_die_Kassa_bleibt_bedienbar()
    {
        var (pos, server) = await Open();
        await Scan(pos, "111");
        server.Api.OnJson($"POST /api/pos/bills/{pos.Bill!.Id}/checkout", _ => throw new JsonException("kein JSON"));
        pos.FillRestCommand.Execute(pos.Payments.First(p => p.Method == PaymentMethod.Cash));

        await pos.PayCommand.ExecuteAsync(null);

        Assert.False(pos.Busy);
        Assert.False(string.IsNullOrEmpty(pos.Error));
        Assert.True(pos.PayCommand.CanExecute(null));
    }

    [Fact]
    public async Task Ein_zweiter_Klick_auf_dieselbe_Kachel_zaehlt()
    {
        var (pos, server) = await Open();
        var tile = pos.ArticlePanel.ArticleRows.First(r => r.Id == SpaSample.Articles[1].Id);
        var slow = new TaskCompletionSource();
        server.Api.Hold("POST /api/pos/bills", slow.Task);

        var first = Enter(tile.AddCommand);
        var second = Enter(tile.AddCommand);
        slow.SetResult();
        await Task.WhenAll(first, second);

        Assert.Equal(2, Assert.Single(server.Bills.Values).Lines.Count);
    }

    [Theory]
    [InlineData(true, "SETA")]
    [InlineData(false, "SETA")]
    [InlineData(false, "Anna ")]
    public async Task Ein_Code_hinter_Text_wird_ohne_Antwort_des_Servers_ganz_gemeldet(bool paying, string typed)
    {
        var (pos, server) = await Open();
        var whole = typed + Barcodes[0];
        if (paying)
        {
            var (pay, gate, _) = await Paying(pos, server);
            var scan = Scan(pos, whole);
            gate.SetResult();
            await Task.WhenAll(pay, scan);
        }
        else
        {
            server.Api.Down = true;
            await Scan(pos, whole);
        }

        Assert.Contains(whole, pos.MissedText, StringComparison.Ordinal);
        Assert.Equal("", pos.ScanText);

        // Hinter Text mit Leerzeichen ist es mit dem Code allein nachgeholt; „SETA…“ kann ein eigener Code sein.
        server.Api.Down = false;
        await Scan(pos, Barcodes[0]);
        Assert.Equal(typed.EndsWith(' '), pos.MissedText is null);

        // Derselbe Scan noch einmal: Der Server kennt den ganzen Text nicht, gebucht ist der Code am Ende.
        await Scan(pos, whole);
        Assert.Null(pos.MissedText);
    }

    [Fact]
    public async Task Einchecken_und_kassieren_bucht_den_Termin_auch_wenn_ein_Scan_scheitert()
    {
        var (pos, server) = await Open();
        var (pay, gate, _) = await Paying(pos, server);
        gate.SetResult();
        await pay;
        var booked = SpaSample.Paying with { Id = Guid.NewGuid(), Status = AppointmentStatus.Booked };
        var list = SpaSample.DayList();
        server.Api.On($"GET /api/pos/locations/{SpaSample.LocationId}/day-list?date=2026-10-19", list with { Later = [.. list.Later, SpaSample.DayEntry(booked)] })
            .On($"POST /api/appointments/{booked.Id}/status", booked with { Status = AppointmentStatus.CheckedIn });
        await pos.LoadDayAsync();
        var row = pos.Unbilled.First(r => r.Appointment?.Id == booked.Id);
        await pos.StartInvoiceCommand.ExecuteAsync(pos.Receipt);
        pos.RecipientName = "Firma Muster";

        // „Abbrechen“ beim Einchecken lässt die Eingaben zum Empfänger stehen.
        var dialogs = new FakeDialogs();
        pos.Dialogs = dialogs;
        await pos.AddUnbilledCommand.ExecuteAsync(row);
        Assert.Single(dialogs.Asked);
        Assert.Equal("Firma Muster", pos.RecipientName);

        dialogs.Answer(ConfirmChoice.Confirmed).Answer(ConfirmChoice.Confirmed);
        var slow = new TaskCompletionSource();
        server.Api.Hold(ByCode("999"), slow.Task);
        var scan = Scan(pos, "999");
        var checkIn = pos.AddUnbilledCommand.ExecuteAsync(row);
        slow.SetResult();
        await Task.WhenAll(scan, checkIn);

        Assert.Equal("Termin", Assert.Single(pos.Lines).Description);
        Assert.Contains("999", pos.Error, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Was_waehrend_der_Zahlung_geklickt_wird_steht_mit_Namen_im_Hinweis_und_der_Beleg_bleibt(bool changeRegister)
    {
        var (pos, server) = await Open();
        var (pay, gate, paid) = await Paying(pos, server);

        pos.VoucherValue = "50";
        var clicks = Task.WhenAll(pos.AddAppointmentAsync(SpaSample.Paying), pos.SellVoucherCommand.ExecuteAsync(null));
        if (changeRegister)
        {
            pos.Register = pos.Registers.First(r => r.Id != First.Id);
        }

        gate.SetResult();
        await Task.WhenAll(pay, clicks);

        // Nach einem Wechsel der Kassa gehört nichts in ihren Hinweis; die Meldung nennt, was fehlt.
        if (changeRegister)
        {
            Assert.Null(pos.MissedText);
            Assert.Contains(SpaSample.Paying.CustomerName, pos.Error, StringComparison.Ordinal);
            Assert.Contains("Gutschein", pos.Error, StringComparison.Ordinal);
            return;
        }

        Assert.NotNull(pos.Receipt);
        Assert.Null(pos.Bill);
        Assert.Equal(paid, Assert.Single(server.Bills.Keys));
        Assert.Contains($"{SpaSample.Paying.TreatmentName} ({SpaSample.Paying.CustomerName})", pos.MissedText, StringComparison.Ordinal);
        Assert.Contains("Gutschein", pos.MissedText, StringComparison.Ordinal);

        await pos.AddAppointmentAsync(SpaSample.Paying);
        await pos.SellVoucherCommand.ExecuteAsync(null);
        Assert.Null(pos.MissedText);
    }

    /// <summary>Bezahlt bar; der Server antwortet mit einem Fehler, der nichts über die Buchung sagt.</summary>
    private static async Task<Guid> PayWithoutAnswer(PosViewModel pos, Server server, string code, Action? meanwhile = null)
    {
        await Scan(pos, code);
        var bill = pos.Bill!.Id;
        var checkout = $"POST /api/pos/bills/{bill}/checkout";
        var gate = new TaskCompletionSource();
        server.Api.On(checkout, null, HttpStatusCode.ServiceUnavailable).Hold(checkout, gate.Task);
        pos.FillRestCommand.Execute(pos.Payments.First(p => p.Method == PaymentMethod.Cash));
        var pay = pos.PayCommand.ExecuteAsync(null);
        await Arrived(server.Api, checkout);
        meanwhile?.Invoke();
        gate.SetResult();
        await pay;
        return bill;
    }

    /// <summary>T-519: Eine offene Rechnung ist kein Ergebnis; der Vorgang bleibt stehen, bis ein neuer Beleg da ist.</summary>
    [Fact]
    public async Task Zahlung_ohne_Antwort_bleibt_stehen_bis_ein_neuer_Beleg_da_ist()
    {
        var (pos, server) = await Open();
        var bill = await PayWithoutAnswer(pos, server, "111");
        Assert.Contains("keine Antwort", pos.UnclearPayment, StringComparison.Ordinal);
        Assert.Null(pos.UnclearAction);
        await pos.ParkBillCommand.ExecuteAsync(null);
        Assert.Equal("Rechnung von Laufkundschaft öffnen", pos.UnclearAction);
        await pos.OpenPaymentBillCommand.ExecuteAsync(null);
        Assert.Equal(bill, pos.Bill!.Id);
        Assert.Null(pos.UnclearAction);

        pos.FillRestCommand.Execute(pos.Payments.First(p => p.Method == PaymentMethod.Cash));
        await pos.LoadDayAsync();
        await Until(() => pos.UnclearPayment!.Contains("noch nicht gebucht", StringComparison.Ordinal));
        pos.CloseUnclearPaymentCommand.Execute(null);
        Assert.Null(pos.UnclearPayment);
        await pos.LoadDayAsync();
        await Until(() => pos.UnclearPayment is not null);

        // Erneut an derselben Rechnung: Während die Anfrage läuft, wird nicht geprüft.
        var checkout = $"POST /api/pos/bills/{bill}/checkout";
        var gate = new TaskCompletionSource();
        server.Api.Hold(checkout, gate.Task);
        var again = pos.PayCommand.ExecuteAsync(null);
        await Until(() => server.Api.Calls.ToList().Count(c => c.Route == checkout) == 2);
        var checks = server.Api.Calls.ToList().Count(c => c.Route == $"GET /api/pos/bills/{bill}");
        await pos.LoadDayAsync();
        Assert.Equal(checks, server.Api.Calls.ToList().Count(c => c.Route == $"GET /api/pos/bills/{bill}"));
        Assert.Null(pos.UnclearPayment);

        // Der erste Versuch war doch gebucht: Der zweite wird abgelehnt, der neue Beleg nennt Nummer und Rückgeld.
        var receipt = SpaSample.Receipt();
        server.Bills[bill] = server.Bills[bill] with { Status = BillStatus.Settled, ReceiptIds = [receipt.Id] };
        server.Api.On($"GET /api/pos/receipts/{receipt.Id}", receipt).On(checkout, new { title = "Die Rechnung ist schon bezahlt." }, HttpStatusCode.BadRequest);
        gate.SetResult();
        await again;
        await Until(() => pos.PaidNotice is not null);

        Assert.Contains($"{receipt.Number}", pos.PaidNotice, StringComparison.Ordinal);
        Assert.Contains("11,20", pos.PaidNotice, StringComparison.Ordinal);
        Assert.Null(pos.UnclearPayment);
        Assert.Null(pos.Bill);
        Assert.Null(pos.Error);

        // Die nächste Zahlung nimmt die Meldung mit dem Rückgeld nicht weg.
        await PayWithoutAnswer(pos, server, "222");
        Assert.Contains("11,20", pos.PaidNotice, StringComparison.Ordinal);
    }

    /// <summary>T-519: Mehrere Zahlungen stehen nebeneinander, mit dem gesendeten Betrag, auch in der Kassa nach einem Personenwechsel.</summary>
    [Fact]
    public async Task Mehrere_offene_Zahlungen_ueberstehen_den_Personenwechsel_bis_die_Rechnung_weg_ist()
    {
        var server = new Server();
        var payments = new OpenPayments();
        async Task<PosViewModel> SignIn()
        {
            var model = new PosViewModel(server.Api.Client(), new SampleTime(), openPayments: payments);
            await model.InitializeAsync(SpaSample.LocationId);
            await model.LoadDayAsync();
            model.Register = model.Registers.First(r => r.Id == First.Id);
            return model;
        }

        var pos = await SignIn();
        pos.TipText = "5";
        var first = await PayWithoutAnswer(pos, server, "111", () => pos.Register = pos.Registers.First(r => r.Id == Second.Id));
        server.Guest = null;
        var second = await PayWithoutAnswer(pos, server, "222");

        var next = await SignIn();
        var lines = next.UnclearPayment!.Split(Environment.NewLine);
        Assert.Equal(2, lines.Length);
        Assert.Contains(Money.Format(SpaSample.Articles[0].Price + 5, "EUR"), lines[0], StringComparison.Ordinal);

        foreach (var (register, bill) in new[] { (First, first), (Second, second) })
        {
            Assert.Equal(bill == first ? "Rechnung von Laufkundschaft öffnen" : "Rechnung der Kassa WIEN-2 öffnen", next.UnclearAction);
            await next.OpenPaymentBillCommand.ExecuteAsync(null);
            Assert.Equal((register.Id, bill), (next.Register!.Id, next.Bill!.Id));
        }

        server.Api.On($"GET /api/pos/bills/{first}", null, HttpStatusCode.NotFound);
        server.Bills[second] = server.Bills[second] with { Status = BillStatus.Settled, Lines = [] };
        await next.LoadDayAsync();
        await Until(() => next.UnclearPayment!.Split("verworfen").Length == 3);

        Assert.Null(next.UnclearAction);
        Assert.Null(next.PaidNotice);
        next.CloseUnclearPaymentCommand.Execute(null);
        Assert.Null(next.UnclearPayment);
    }

    /// <summary>Der erste Versuch war doch gebucht: ab jetzt nennt die Rechnung einen neuen Beleg.</summary>
    private static void Book(Server server, Guid bill)
    {
        var receipt = SpaSample.Receipt();
        server.Bills[bill] = server.Bills[bill] with { Status = BillStatus.Settled, ReceiptIds = [receipt.Id] };
        server.Api.On($"GET /api/pos/receipts/{receipt.Id}", receipt);
    }

    /// <summary>T-519: Genehmigtes Geld am Terminal bleibt sichtbar, auch wenn inzwischen der Beleg des ersten Versuchs gefunden wird (ADR 0034).</summary>
    [Fact]
    public async Task Ein_gefundener_Beleg_laesst_die_Rechnung_mit_genehmigter_Karte_stehen()
    {
        var (pos, server) = await Open();
        var bill = await PayWithoutAnswer(pos, server, "111");
        pos.Payments.First(p => p.Method == PaymentMethod.Cash).Amount = "";
        var approved = new CardPaymentDto(Guid.NewGuid(), bill, Terminal.Id, pos.Bill!.Open, "EUR", CardPaymentStatus.Approved, null, null, null, null, "42", null, SpaSample.At(11, 40), null);
        server.Api.On($"POST /api/pos/bills/{bill}/card-payments", approved with { Status = CardPaymentStatus.Pending })
            .On($"GET /api/pos/card-payments/{approved.Id}", approved);
        var card = pos.Payments.First(p => p.IsCard);
        await pos.StartCardPaymentCommand.ExecuteAsync(card);
        Assert.True(card.IsApproved);

        Book(server, bill);
        server.Bills[bill] = server.Bills[bill] with { Cards = [approved] };
        await pos.LoadDayAsync();
        await Until(() => pos.PaidNotice is not null);

        Assert.Equal(bill, pos.Bill?.Id);
        Assert.Equal(approved.Id, card.CardPayment?.Id);
    }

    /// <summary>T-519: Wird der Beleg gefunden, während ein Scan derselben Rechnung läuft, geht kein Artikel still verloren.</summary>
    [Fact]
    public async Task Ein_gefundener_Beleg_waehrend_eines_Scans_verliert_keinen_Artikel()
    {
        var (pos, server) = await Open();
        var bill = await PayWithoutAnswer(pos, server, "111");
        var lines = $"POST /api/pos/bills/{bill}/lines";
        var gate = new TaskCompletionSource();
        server.Api.On(lines, new { title = "Die Rechnung ist schon bezahlt." }, HttpStatusCode.BadRequest).Hold(lines, gate.Task);
        var refused = Scan(pos, "222");
        await Arrived(server.Api, lines);
        var waiting = Scan(pos, "333");

        Book(server, bill);
        await pos.LoadDayAsync();
        await Until(() => pos.PaidNotice is not null && pos.Bill is null);
        gate.SetResult();
        await Task.WhenAll(refused, waiting);

        Assert.Contains(SpaSample.Articles[1].Name, pos.MissedText, StringComparison.Ordinal);
        Assert.NotEqual(bill, pos.Bill?.Id);
        Assert.Equal(SpaSample.Articles[2].Id, Assert.Single(pos.Bill!.Lines).ArticleId);
    }

    /// <summary>T-527: Scheitert das Verwerfen, bleibt die Rechnung gezeigt, und der wartende Scan gehört auf sie.</summary>
    [Theory]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.Conflict)]
    public async Task Nach_gescheitertem_Verwerfen_kommt_der_naechste_Artikel_nicht_auf_die_alte_Rechnung(HttpStatusCode status)
    {
        var (pos, server) = await Open();
        await Scan(pos, "111");
        var bill = pos.Bill!.Id;
        server.Api.On($"DELETE /api/pos/bills/{bill}", new { title = "Nicht verworfen." }, status);
        var slow = new TaskCompletionSource();
        server.Api.Hold(ByCode("222"), slow.Task);
        var before = Scan(pos, "222");
        await Arrived(server.Api, ByCode("222"));

        var discard = pos.DiscardBillCommand.ExecuteAsync(null);
        var after = Scan(pos, "333");
        slow.SetResult();
        await Task.WhenAll(before, discard, after);

        Assert.Equal(bill, pos.Bill?.Id);
        // „222“ war vor dem Klick gescannt und steht darauf; „333“ gehörte schon zum nächsten Gast.
        Assert.Equal(2, pos.Bill!.Lines.Count);
        Assert.Contains("333", pos.MissedText, StringComparison.Ordinal);
        Assert.NotNull(pos.Error);
    }

    /// <summary>T-527: Ein früherer Scan läuft noch; was nach „Verwerfen“ oder „Parken“ gescannt wird, gehört auf die nächste Rechnung.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Scan_nach_Verwerfen_oder_Parken_kommt_auf_die_naechste_Rechnung(bool discard)
    {
        var (pos, server) = await Open();
        await Scan(pos, "111");
        var bill = pos.Bill!.Id;
        server.Api.On($"DELETE /api/pos/bills/{bill}", null);
        var slow = new TaskCompletionSource();
        server.Api.Hold(ByCode("222"), slow.Task);
        var before = Scan(pos, "222");
        await Arrived(server.Api, ByCode("222"));

        var leave = discard ? pos.DiscardBillCommand.ExecuteAsync(null) : pos.ParkBillCommand.ExecuteAsync(null);
        var after = Scan(pos, "333");
        slow.SetResult();
        await Task.WhenAll(before, leave, after);

        Assert.NotEqual(bill, pos.Bill?.Id);
        Assert.Equal(SpaSample.Articles[2].Id, Assert.Single(pos.Bill!.Lines).ArticleId);
        Assert.Equal(2, server.Bills[bill].Lines.Count);
    }

    [Fact]
    public async Task Einchecken_und_kassieren_waehrend_der_Zahlung_beginnt_keine_naechste_Rechnung()
    {
        var (pos, server) = await Open();
        var booked = SpaSample.Paying with { Id = Guid.NewGuid(), Status = AppointmentStatus.Booked };
        var list = SpaSample.DayList();
        var checkIn = $"POST /api/appointments/{booked.Id}/status";
        server.Api.On($"GET /api/pos/locations/{SpaSample.LocationId}/day-list?date=2026-10-19", list with { Later = [.. list.Later, SpaSample.DayEntry(booked)] })
            .On(checkIn, booked with { Status = AppointmentStatus.CheckedIn });
        await pos.LoadDayAsync();
        var row = pos.Unbilled.First(r => r.Appointment?.Id == booked.Id);
        var (pay, gate, _) = await Paying(pos, server);
        pos.Dialogs = new FakeDialogs().Answer(ConfirmChoice.Confirmed);
        var slow = new TaskCompletionSource();
        server.Api.Hold(checkIn, slow.Task);
        var click = pos.AddUnbilledCommand.ExecuteAsync(row);
        await Arrived(server.Api, checkIn);

        // Die Antwort auf das Einchecken kommt erst nach dem Beleg.
        gate.SetResult();
        await pay;
        slow.SetResult();
        await click;

        Assert.NotNull(pos.Receipt);
        Assert.Null(pos.Bill);
        Assert.Single(server.Bills);
        Assert.Contains(booked.CustomerName, pos.MissedText, StringComparison.Ordinal);
    }
}
