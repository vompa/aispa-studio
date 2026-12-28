using System.Text.Json;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels;

namespace AispaStudio.Desktop.Tests;

/// <summary>T-508: Kasse, Öffnen, Stückzahl, verlorene Antwort und Ausnahmen in der Reihe der Kassa.</summary>
public sealed partial class PosScanTests
{
    private static void ToSecond(PosViewModel pos) => pos.Register = pos.Registers.First(r => r.Id == Second.Id);

    private static BillDto With(BillDto bill, ArticleDto article)
    {
        List<BillLineDto> lines = [.. bill.Lines, new(Guid.NewGuid(), BillLineKind.Article, article.Name, 1, article.Price, 0, article.Price, 0, article.TaxCategory, 20, Guid.Empty, null, ArticleId: article.Id)];
        return bill with { Lines = lines, Total = lines.Sum(l => l.Amount), Open = lines.Sum(l => l.Amount) };
    }

    [Theory]
    [InlineData("voucher")]
    [InlineData("appointment")]
    [InlineData("declined")]
    public async Task Was_an_einer_anderen_Kassa_ankaeme_wird_nicht_gebucht_sondern_genannt(string what)
    {
        var (pos, server) = await Open();
        Task work;
        Action release;
        if (what == "declined")
        {
            var (pay, gate, _) = await Paying(pos, server, succeeds: false);
            pos.VoucherValue = "50";
            work = Task.WhenAll(pay, pos.SellVoucherCommand.ExecuteAsync(null));
            release = gate.SetResult;
        }
        else
        {
            await Scan(pos, "111");
            var slow = new TaskCompletionSource();
            server.Api.Hold(ByCode("222"), slow.Task);
            var scan = Scan(pos, "222");
            await Arrived(server.Api, ByCode("222"));
            pos.VoucherValue = "50";
            work = Task.WhenAll(scan, what == "voucher" ? pos.SellVoucherCommand.ExecuteAsync(null) : pos.AddAppointmentAsync(SpaSample.Paying));
            release = slow.SetResult;
        }

        ToSecond(pos);
        release();
        await work;

        Assert.DoesNotContain(server.Bills.Values, b => b.RegisterId == Second.Id);
        Assert.Contains(what == "appointment" ? SpaSample.Paying.CustomerName : "Gutschein", pos.Error, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Hat_der_Server_gebucht_bittet_die_Kassa_nach_einem_Wechsel_nicht_um_neues_Erfassen(bool deposit)
    {
        var (pos, server) = await Open();
        var guest = SpaSample.Paying;
        var slow = new TaskCompletionSource();
        var route = "POST /api/pos/bills";
        if (deposit)
        {
            server.Api.On($"GET /api/appointments/{guest.Id}/deposit/register", new RegisterDepositDto(true, 30, 95, "EUR", null));
            pos.Dialogs = new FakeDialogs().Answer(ConfirmChoice.Confirmed, "30");
        }

        server.Api.Hold(route, slow.Task);
        var click = deposit ? pos.AddDepositAsync(guest) : pos.AddAppointmentAsync(guest);
        await Arrived(server.Api, route);
        ToSecond(pos);
        slow.SetResult();
        await click;

        Assert.Single(server.Bills);
        Assert.Null(pos.Error);
        Assert.Null(pos.MissedText);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Ein_Scan_nach_dem_Oeffnen_kommt_auf_die_geoeffnete_Rechnung(bool withBill)
    {
        var (pos, server) = await Open();
        var other = server.Add(Guid.NewGuid(), First.Id, "Anna Zweitgast");
        if (withBill)
        {
            await Scan(pos, "111");
        }

        var slow = new TaskCompletionSource();
        server.Api.Hold($"GET /api/pos/bills/{other.Id}", slow.Task);
        var open = pos.OpenBillByIdAsync(other.Id);
        await Arrived(server.Api, $"GET /api/pos/bills/{other.Id}");
        var scan = Scan(pos, "222");
        slow.SetResult();
        await Task.WhenAll(open, scan);

        Assert.Single(server.Bills[other.Id].Lines);
        Assert.Equal(withBill ? 2 : 1, server.Bills.Count);
        Assert.Equal(other.Id, pos.Bill?.Id);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public async Task Wer_waehrend_der_Zahlung_wegwechselt_sieht_dass_bezahlt_ist(bool openOther, bool scanThere)
    {
        var (pos, server) = await Open();
        var other = server.Add(Guid.NewGuid(), First.Id, "Anna Zweitgast");
        var (pay, gate, _) = await Paying(pos, server);
        Task open = Task.CompletedTask;
        if (openOther)
        {
            open = pos.OpenBillByIdAsync(other.Id);
        }
        else
        {
            ToSecond(pos);
        }

        // An der anderen Kassa läuft beim Ende der Zahlung gerade ein Scan.
        var slow = new TaskCompletionSource();
        if (scanThere)
        {
            server.Api.Hold(ByCode("222"), slow.Task);
            open = Scan(pos, "222");
            await Arrived(server.Api, ByCode("222"));
        }

        gate.SetResult();
        await pay;
        slow.SetResult();
        await open;

        if (openOther)
        {
            Assert.NotNull(pos.Receipt);
            Assert.Null(pos.Bill);
            Assert.Contains("noch einmal öffnen", pos.Error, StringComparison.Ordinal);
        }
        else
        {
            var receipt = SpaSample.Receipt();
            // T-519: ein Erfolg, also nicht bei den Fehlern.
            Assert.Contains($"{receipt.Number}", pos.PaidNotice, StringComparison.Ordinal);
            Assert.Contains("11,20", pos.PaidNotice, StringComparison.Ordinal);
            Assert.Null(pos.Error);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Jedes_fehlende_Stueck_zaehlt_und_jedes_Nachbuchen_zieht_eines_ab(bool firstFails)
    {
        var (pos, server) = await Open();
        var name = SpaSample.Articles[1].Name;
        if (firstFails)
        {
            // Zwei gleiche Scans in einer Reihe: nur die Antwort auf den ersten geht verloren, der Server hat ihn nicht gebucht.
            await Scan(pos, "111");
            var bill = pos.Bill!.Id;
            var calls = 0;
            var slow = new TaskCompletionSource();
            server.Api.OnJson($"POST /api/pos/bills/{bill}/lines", _ => ++calls == 1
                ? throw new HttpRequestException("WLAN kurz weg")
                : server.Bills[bill] = With(server.Bills[bill], SpaSample.Articles[1])).Hold($"POST /api/pos/bills/{bill}/lines", slow.Task);
            var both = Task.WhenAll(Scan(pos, Barcodes[1]), Scan(pos, Barcodes[1]));
            slow.SetResult();
            await both;
            Assert.Contains(name, pos.MissedText, StringComparison.Ordinal);
            return;
        }

        var (pay, gate, _) = await Paying(pos, server);
        var scans = Task.WhenAll(Scan(pos, Barcodes[1]), Scan(pos, Barcodes[1]));
        gate.SetResult();
        await Task.WhenAll(pay, scans);
        Assert.Contains($"2 × {name}", pos.MissedText, StringComparison.Ordinal);

        await Scan(pos, Barcodes[1]);
        Assert.Contains(name, pos.MissedText, StringComparison.Ordinal);
        Assert.DoesNotContain("2 ×", pos.MissedText, StringComparison.Ordinal);
        await Scan(pos, Barcodes[1]);
        Assert.Null(pos.MissedText);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Eine_verlorene_Antwort_entscheidet_erst_die_nachgeladene_Rechnung(bool reachable)
    {
        var (pos, server) = await Open();
        await Scan(pos, "111");
        var bill = pos.Bill!.Id;
        server.Api.OnJson($"POST /api/pos/bills/{bill}/lines", _ =>
        {
            server.Bills[bill] = With(server.Bills[bill], SpaSample.Articles[1]);
            server.Api.Down = !reachable;
            throw new HttpRequestException("Antwort verloren");
        });

        await Scan(pos, Barcodes[1]);

        if (reachable)
        {
            Assert.Null(pos.MissedText);
            Assert.Equal(2, pos.Lines.Count);
            return;
        }

        Assert.Equal("Nicht sicher gebucht", pos.MissedTitle);
        server.Api.Down = false;
        await pos.OpenBillByIdAsync(bill);
        Assert.Null(pos.MissedText);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Ein_Doppelklick_auf_Treffer_oder_Vorschlag_bucht_einmal(bool suggestion)
    {
        var (pos, server) = await Open();
        await Scan(pos, "111");
        var a = SpaSample.Articles[1];
        var hint = new RecommendationHint(new RecommendedArticleDto(a.Id, a.Name, a.Price, 4, "Stück"), a.Name, "");
        var article = pos.Articles.First(x => x.Id == a.Id);
        var slow = new TaskCompletionSource();
        server.Api.Hold($"POST /api/pos/bills/{pos.Bill!.Id}/lines", slow.Task);
        Task Click() => suggestion ? pos.AddRecommendationCommand.ExecuteAsync(hint) : pos.AddArticleCommand.ExecuteAsync(article);

        var clicks = Task.WhenAll(Click(), Click(), pos.AddArticleByIdAsync(SpaSample.Articles[2].Id));
        slow.SetResult();
        await clicks;

        Assert.Equal(3, pos.Lines.Count);
    }

    [Fact]
    public async Task Mit_kassieren_waehrend_der_Zahlung_nennt_auch_den_Artikel()
    {
        var server = new Server();
        var shell = new ShellViewModel(server.Api.Client(), TestData.Owner(), null, new SampleTime(), new ThemeController(new MemorySettingsStore()), "Test", () => Task.CompletedTask);
        await shell.Pos.InitializeAsync(SpaSample.LocationId);
        var (pay, gate, _) = await Paying(shell.Pos, server);
        var click = shell.CheckoutAsync(SpaSample.Paying, SpaSample.Articles[1].Id);
        gate.SetResult();
        await Task.WhenAll(pay, click);

        Assert.Contains(SpaSample.Articles[1].Name, shell.Pos.MissedText, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Eine_Ausnahme_nennt_was_fehlt_und_nur_das(bool dayList)
    {
        var (pos, server) = await Open();
        server.Api.OnJson(dayList ? $"GET /api/pos/locations/{SpaSample.LocationId}/day-list?date=2026-10-19" : "POST /api/pos/bills", _ => throw new JsonException("kein JSON"));

        if (dayList)
        {
            // Der Artikel ist gebucht; dass die Tagesliste danach nicht kommt, ändert daran nichts.
            await Scan(pos, Barcodes[0]);
            Assert.Single(pos.Lines);
            Assert.Null(pos.MissedText);
            Assert.Null(pos.Error);
            return;
        }

        await pos.AddAppointmentAsync(SpaSample.Paying);
        Assert.Contains(SpaSample.Paying.CustomerName, pos.Error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Ohne_Antwort_und_nach_dem_Kassenwechsel_entsteht_kein_Ersatzbeleg_an_der_neuen_Kassa()
    {
        var server = new Server();
        var pos = await OpenWith(server, new MemoryOfflineStore());
        var slow = new TaskCompletionSource();
        server.Api.OnJson("POST /api/pos/bills", _ => throw new HttpRequestException("weg")).Hold("POST /api/pos/bills", slow.Task);
        var scan = Scan(pos, "111");
        await Arrived(server.Api, "POST /api/pos/bills");
        ToSecond(pos);
        slow.SetResult();
        await scan;

        Assert.Null(pos.Bill);
        Assert.Contains("111", pos.Error, StringComparison.Ordinal);
    }

    private static async Task<PosViewModel> OpenWith(Server server, IOfflineStore store)
    {
        var cache = new OfflineCache(store, new SampleTime()) { Tenant = TestData.Owner().Access!.TenantId };
        var pos = new PosViewModel(server.Api.Client(cache), new SampleTime(), cardPoll: TimeSpan.FromMilliseconds(1));
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.LoadDayAsync();
        pos.Register = pos.Registers.First(r => r.Id == First.Id);
        return pos;
    }

    private sealed class FullDisk : IOfflineStore
    {
        private readonly MemoryOfflineStore _inner = new();

        public bool IsFull { get; set; }

        public OfflineState Load() => _inner.Load();

        public void Save(OfflineState state)
        {
            if (IsFull)
            {
                throw new IOException("Datenträger voll");
            }

            _inner.Save(state);
        }

        public void Clear() => _inner.Clear();
    }

    [Fact]
    public async Task Laesst_sich_der_Ersatzbeleg_nicht_speichern_wird_nicht_ein_zweites_Mal_bezahlt()
    {
        var server = new Server();
        var disk = new FullDisk();
        var pos = await OpenWith(server, disk);
        server.Api.Down = true;
        await pos.AddAppointmentAsync(SpaSample.Paying);
        pos.FillRestCommand.Execute(pos.Payments.First(p => p.Method == PaymentMethod.Cash));
        disk.IsFull = true;

        await Enter(pos.PayCommand);

        Assert.Null(pos.Bill);
        Assert.NotNull(pos.Receipt);
    }

    [Fact]
    public async Task Eine_Anzahlung_nach_der_Zahlung_eines_anderen_Gastes_laesst_den_Beleg_stehen()
    {
        var (pos, server) = await Open();
        var guest = SpaSample.Paying with { Id = Guid.NewGuid() };
        var route = $"GET /api/appointments/{guest.Id}/deposit/register";
        server.Api.On(route, new RegisterDepositDto(true, 30, 95, "EUR", null));
        var (pay, gate, _) = await Paying(pos, server);
        pos.Dialogs = new FakeDialogs().Answer(ConfirmChoice.Confirmed, "30");
        var slow = new TaskCompletionSource();
        server.Api.Hold(route, slow.Task);
        var deposit = pos.AddDepositAsync(guest);
        await Arrived(server.Api, route);
        gate.SetResult();
        await pay;
        slow.SetResult();
        await deposit;

        Assert.NotNull(pos.Receipt);
        Assert.Null(pos.Bill);
        Assert.Contains(guest.CustomerName, pos.MissedText, StringComparison.Ordinal);
    }
}
