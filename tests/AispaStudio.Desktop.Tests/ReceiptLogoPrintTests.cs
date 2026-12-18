using AispaStudio.Contracts;
using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels;

namespace AispaStudio.Desktop.Tests;

/// <summary>Probedruck und Ersatzbeleg setzen den Logo-Block der API unverändert vor ihre Bytes (ADR 0120, T-337). Es wird nichts gedruckt.</summary>
public sealed class ReceiptLogoPrintTests
{
    private static readonly byte[] Block = [0x1B, 0x61, 1, 0x1D, 0x76, 0x30, 0, 1, 0, 1, 0, 0xFF, 0x0A, 0x1B, 0x61, 0];

    private sealed class RecordingPrinter : IReceiptPrinter
    {
        public List<byte[]> Printed { get; } = [];

        public Task<string?> PrintAsync(byte[] escPos, CancellationToken ct)
        {
            Printed.Add(escPos);
            return Task.FromResult<string?>(null);
        }
    }

    private static string LogoRoute => "GET /api/tenant/receipt-logo?width=42";

    private static async Task<byte[]> TestPrintAsync(StubApi stub)
    {
        var printer = new RecordingPrinter();
        await using var devices = new DevicesViewModel(stub.Client(), new MemorySettingsStore(), _ => printer);
        await devices.InitializeAsync();
        devices.PrinterAddress = "192.168.1.60";
        await devices.TestPrintCommand.ExecuteAsync(null);
        return Assert.Single(printer.Printed);
    }

    [Fact]
    public async Task Der_Probedruck_setzt_den_Logo_Block_vor_den_Text_und_druckt_ohne_Logo_wie_bisher()
    {
        var locations = new List<LocationDto> { TestData.Location };
        var plain = await TestPrintAsync(new StubApi().On("GET /api/locations", locations));
        var withLogo = await TestPrintAsync(new StubApi().On("GET /api/locations", locations).OnBytes(LogoRoute, Block));

        Assert.Equal(new byte[] { 0x1B, 0x40, 0x1B, 0x61, 1 }, plain.Take(5));
        Assert.Equal(plain.Length + Block.Length, withLogo.Length);
        Assert.Equal(new byte[] { 0x1B, 0x40 }.Concat(Block).Concat(new byte[] { 0x1B, 0x61, 1 }), withLogo.Take(2 + Block.Length + 3));
    }

    [Theory]
    [InlineData("online")]
    [InlineData("offline")]
    [InlineData("haengt")]
    public async Task Der_Ersatzbeleg_zeigt_das_Logo_nur_mit_Antwort_und_druckt_sonst_wie_bisher_ohne(string state)
    {
        var offline = state == "offline";
        var stub = new StubApi()
            .On("GET /api/locations", new List<LocationDto> { SpaSample.Vienna })
            .On("GET /api/pos/registers", new List<CashRegisterDto> { SpaSample.Register })
            .On("GET /api/pos/articles", SpaSample.Articles)
            .On($"GET /api/pos/locations/{SpaSample.LocationId}/day-list?date=2026-10-19", SpaSample.DayList(SpaSample.UnbilledVisits()))
            .On($"GET /api/pos/registers/{SpaSample.Register.Id}/bills", new List<BillDto>())
            .OnBytes($"GET /api/locations/{SpaSample.LocationId}/receipt-logo?width=42", Block);
        if (state == "haengt")
        {
            stub.Hold($"GET /api/locations/{SpaSample.LocationId}/receipt-logo?width=42", new TaskCompletionSource().Task);
        }

        var api = stub.Client(new OfflineCache(new MemoryOfflineStore()) { Tenant = TestData.Owner().Access!.TenantId });
        var settings = new MemorySettingsStore();
        settings.Save(new DesktopSettings(PrinterAddress: "192.168.1.60"));
        var printer = new RecordingPrinter();
        var pos = new PosViewModel(api, TimeProvider.System, settings, _ => printer);
        await pos.InitializeAsync(SpaSample.LocationId);
        stub.Down = offline;
        if (offline)
        {
            await api.GetAsync<List<LocationDto>>("api/locations", TestContext.Current.CancellationToken);
        }

        stub.Requests.Clear();
        await pos.PrintSubstituteAsync(SpaSample.Receipt());

        var bytes = Assert.Single(printer.Printed);
        Assert.Equal(new byte[] { 0x1B, 0x40, 0x1B, 0x74, 16 }, bytes.Take(5));
        Assert.Equal(state == "online", bytes.AsSpan(5).StartsWith(Block));
        Assert.Equal(offline, stub.Requests.Count == 0);
    }
}
