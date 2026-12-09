using System.Net;
using AispaStudio.Contracts;
using AispaStudio.Desktop.ViewModels;

namespace AispaStudio.Desktop.Tests;

/// <summary>„Gutschein suchen“ an der Kassa (T-284): Zustände der Suche und das Übernehmen in die Zahlungszeile. Was die Suche findet, prüft die API (<c>VoucherSearchTests</c>).</summary>
public sealed class VoucherSearchViewModelTests
{
    private static readonly VoucherSearchHit Own = new(Guid.NewGuid(), "••••9RDT", VoucherKind.MultiPurpose, 37.40m, "EUR", null, "Markus Steiner", null,
        new DateOnly(2027, 6, 30), false, null, true);

    private static readonly VoucherSearchHit Old = new(Guid.NewGuid(), "••••B2CD", VoucherKind.SinglePurpose, 553m, "EUR", "Klassische Massage", null, "Anna Berger",
        new DateOnly(2020, 1, 1), true, 7, false);

    private static string GuestRoute => $"GET /api/pos/vouchers/search?q=&customerId={SpaSample.Paying.CustomerId}";

    private static VoucherSearchViewModel Search(StubApi api, Guid? customerId = null, TimeSpan? pause = null) =>
        new(api.Client(), customerId, _ => Task.CompletedTask, () => { }, typingPause: pause ?? TimeSpan.Zero);

    private sealed class SampleTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => SpaSample.At(11, 40);

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.FindSystemTimeZoneById("Europe/Vienna");
    }

    private static async Task WaitForAsync(Func<bool> done)
    {
        for (var i = 0; i < 100 && !done(); i++)
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public async Task Beim_Oeffnen_stehen_die_Gutscheine_des_Gasts_da_und_der_Zaehler_bittet_um_Eingrenzen()
    {
        var api = new StubApi().On(GuestRoute, new VoucherSearchResult([Own, Old], 30));
        var search = Search(api, SpaSample.Paying.CustomerId);

        await search.LoadAsync();

        Assert.True(search.HasHits);
        Assert.Equal((UiText.T("pos.voucherSearch.count", new { shown = 2, count = 30 }), true), (search.CountText, search.IsTruncated));
        var own = search.Rows[0];
        Assert.Equal(("••••9RDT", UiText.T("pos.voucherSearch.valueVoucher"), UiText.T("pos.voucherSearch.balance", new { amount = Money.Format(37.40m, "EUR") }),
                UiText.T("pos.voucherSearch.validUntil", new { date = "30.06.2027" }), false, true),
            (own.Code, own.Kind, own.Value, own.ValidUntil, own.IsExpired, own.IsGuest));
        var old = search.Rows[1];
        Assert.Equal(("Klassische Massage", UiText.T("pos.voucherSearch.units", new { count = 7 }), UiText.T("pos.voucherSearch.recipient", new { name = "Anna Berger" }), true),
            (old.Kind, old.Value, old.People, old.IsExpired));
        Assert.False(search.PickCommand.CanExecute(null));
    }

    [Fact]
    public async Task Unter_drei_Zeichen_sucht_nichts_und_nur_die_Antwort_zur_letzten_Eingabe_zaehlt()
    {
        var gate = new TaskCompletionSource();
        var api = new StubApi()
            .On("GET /api/pos/vouchers/search?q=abc", new VoucherSearchResult([Own], 1))
            .Hold("GET /api/pos/vouchers/search?q=abc", gate.Task)
            .On("GET /api/pos/vouchers/search?q=abcd", new VoucherSearchResult([], 0));
        var search = Search(api);

        await search.LoadAsync();
        search.Query = " ab ";
        Assert.True(search.ShowsHint);
        Assert.Empty(api.Calls);

        // Die ältere Antwort kommt nach der neueren und ändert nichts.
        search.Query = "abc";
        var slow = search.Pending;
        Assert.True(search.IsLoading);
        search.Query = "abcd";
        await search.Pending;
        gate.SetResult();
        await slow;
        Assert.True(search.IsEmpty);
        Assert.Empty(search.Rows);

        // Während der Tipp-Pause geht nichts an den Server; danach nur die letzte Eingabe.
        var offline = new StubApi().On("GET /api/pos/vouchers/search?q=berger", new VoucherSearchResult([Old], 1));
        var typing = Search(offline, pause: TimeSpan.FromMilliseconds(50));
        typing.Query = "ber";
        typing.Query = "berger";
        await typing.Pending;
        Assert.Equal("GET /api/pos/vouchers/search?q=berger", Assert.Single(offline.Calls).Route);

        offline.Down = true;
        await typing.LoadAsync();
        Assert.True(typing.HasFailed);
        Assert.False(string.IsNullOrEmpty(typing.Error));
    }

    [Fact]
    public async Task Uebernehmen_setzt_den_Code_in_die_Zeile_fragt_den_Rest_ab_und_schliesst_die_Leiste()
    {
        var voucher = new VoucherDto(Own.Id, "K7QM-2XPA-9RDT", VoucherKind.MultiPurpose, 50m, 37.40m, null, VoucherStatus.Active, null);
        var pickRoute = $"POST /api/pos/vouchers/{Own.Id}/pick";
        var api = new StubApi()
            .On("GET /api/locations", new List<LocationDto> { SpaSample.Vienna })
            .On("GET /api/pos/registers", new List<CashRegisterDto> { SpaSample.Register })
            .On("GET /api/pos/articles", SpaSample.Articles)
            .On($"GET /api/pos/locations/{SpaSample.LocationId}/day-list?date=2026-10-19", SpaSample.DayList())
            .On($"GET /api/pos/registers/{SpaSample.Register.Id}/bills", new List<BillDto>())
            .On("POST /api/pos/bills", SpaSample.Bill())
            .On(GuestRoute, new VoucherSearchResult([Own], 1))
            .On(pickRoute, null, HttpStatusCode.NotFound)
            .On($"GET /api/pos/vouchers/{voucher.Code}", voucher);
        var pos = new PosViewModel(api.Client(), new SampleTime());
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.AddAppointmentAsync(SpaSample.Paying);
        var entry = pos.Payments.Single(p => p.IsVoucher);

        pos.OpenVoucherSearchCommand.Execute(entry);
        var search = pos.VoucherSearch!;
        await WaitForAsync(() => search.HasHits);
        search.Selected = search.Rows[0];

        // Inzwischen aufgebraucht: die Leiste bleibt offen und sagt es.
        await search.PickCommand.ExecuteAsync(null);
        Assert.True(pos.IsVoucherSearchOpen);
        Assert.Equal(UiText.T("pos.voucherSearch.gone"), search.PickError);
        Assert.Equal("", entry.VoucherCode);

        api.On(pickRoute, voucher);
        await search.PickCommand.ExecuteAsync(null);

        Assert.False(pos.IsVoucherSearchOpen);
        Assert.Equal(voucher.Code, entry.VoucherCode);
        Assert.Contains("37,40", entry.VoucherHelp, StringComparison.Ordinal);
        Assert.Equal("37,40", entry.Amount);
    }
}
