using System.Net;
using System.Text;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels;

namespace AispaStudio.Desktop.Tests;

/// <summary>Bondrucker über Epson ePOS-Print per HTTPS (T-210, ADR 0114): dieselben ESC/POS-Bytes wie über Port 9100, verpackt als <c>command</c>.</summary>
public sealed class EposReceiptPrinterTests
{
    private const string Success = """<?xml version="1.0" encoding="UTF-8"?><soapenv:Envelope xmlns:soapenv="http://schemas.xmlsoap.org/soap/envelope/"><soapenv:Body><response success="true" code="" status="251658262" battery="0" xmlns="http://www.epson-pos.com/schemas/2011/03/epos-print"/></soapenv:Body></soapenv:Envelope>""";

    private const string Timeout = """<?xml version="1.0" encoding="UTF-8"?><soapenv:Envelope xmlns:soapenv="http://schemas.xmlsoap.org/soap/envelope/"><soapenv:Body><response success="false" code="EX_TIMEOUT" status="1" battery="0" xmlns="http://www.epson-pos.com/schemas/2011/03/epos-print"/></soapenv:Body></soapenv:Envelope>""";

    private sealed class Stub(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
    {
        public List<(Uri Uri, string Body)> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add((request.RequestUri!, await request.Content!.ReadAsStringAsync(cancellationToken)));
            return answer(request);
        }
    }

    private static HttpResponseMessage Reply(string body) => new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "text/xml") };

    [Fact]
    public async Task Schickt_die_Bytes_als_Hex_im_ePOS_Befehl_an_den_Drucker_und_meldet_Erfolg()
    {
        var stub = new Stub(_ => Reply(Success));

        var error = await new EposReceiptPrinter("192.168.192.168", stub).PrintAsync([0x1B, 0x40, 0xC4, 0x80], TestContext.Current.CancellationToken);

        Assert.Null(error);
        var (uri, body) = Assert.Single(stub.Requests);
        Assert.Equal("https://192.168.192.168/cgi-bin/epos/service.cgi?devid=local_printer&timeout=10000", uri.ToString());
        Assert.Contains("<epos-print xmlns=\"http://www.epson-pos.com/schemas/2011/03/epos-print\"><command>1b40c480</command></epos-print>", body);
    }

    [Fact]
    public async Task Antwortet_das_Druckwerk_nicht_steht_das_mit_Abhilfe_da()
    {
        var error = await new EposReceiptPrinter("192.168.192.168", new Stub(_ => Reply(Timeout))).PrintAsync([0x1B, 0x40], TestContext.Current.CancellationToken);

        Assert.NotNull(error);
        Assert.Contains("antwortet nicht", error);
        Assert.Contains("192.168.192.168", error);
    }

    [Fact]
    public async Task Ist_der_Drucker_nicht_erreichbar_steht_die_Adresse_in_der_Meldung()
    {
        var error = await new EposReceiptPrinter("192.168.192.168", new Stub(_ => throw new HttpRequestException("keine Verbindung")))
            .PrintAsync([0x1B, 0x40], TestContext.Current.CancellationToken);

        Assert.Equal("Bondrucker unter 192.168.192.168 nicht erreichbar.", error);
    }

    [Fact]
    public async Task Laeuft_die_Zeit_ab_soll_vor_erneutem_Drucken_am_Drucker_nachgesehen_werden()
    {
        var error = await new EposReceiptPrinter("192.168.192.168", new Stub(_ => throw new TaskCanceledException()))
            .PrintAsync([0x1B, 0x40], TestContext.Current.CancellationToken);

        Assert.NotNull(error);
        Assert.Contains("nicht rechtzeitig geantwortet", error);
        Assert.Contains("am Drucker nachsehen", error);
    }

    [Fact]
    public async Task Eine_falsch_eingegebene_Adresse_wird_verstaendlich_gemeldet()
    {
        var stub = new Stub(_ => Reply(Success));

        var error = await new EposReceiptPrinter("https://192.168.192.168", stub).PrintAsync([0x1B, 0x40], TestContext.Current.CancellationToken);

        Assert.NotNull(error);
        Assert.Contains("ist ungültig", error);
        Assert.Empty(stub.Requests);
    }

    [Theory]
    [InlineData("EPTR_COVER_OPEN", "Der Deckel des Bondruckers ist offen. Deckel schließen und erneut drucken.")]
    [InlineData("EPTR_REC_EMPTY", "Der Bondrucker hat kein Papier. Neue Rolle einlegen und erneut drucken.")]
    public async Task Offener_Deckel_und_leeres_Papier_stehen_im_Klartext_da(string code, string expected)
    {
        var error = await new EposReceiptPrinter("192.168.192.168", new Stub(_ => Reply(Timeout.Replace("EX_TIMEOUT", code, StringComparison.Ordinal))))
            .PrintAsync([0x1B, 0x40], TestContext.Current.CancellationToken);

        Assert.Equal(expected, error);
    }

    [Fact]
    public async Task Der_erste_Druck_merkt_das_Zertifikat_und_danach_bekommt_nur_dieser_Drucker_Belege()
    {
        var ct = TestContext.Current.CancellationToken;
        using var own = NetworkShare.CreateCertificate("DRUCKER", DateTimeOffset.UtcNow);
        using var foreign = NetworkShare.CreateCertificate("FREMD", DateTimeOffset.UtcNow);
        await using var host = NetworkShareTests.TlsHost.Start(own, Success);
        var address = host.Address.Authority;
        var file = Path.Combine(Path.GetTempPath(), $"aispa-drucker-{Guid.NewGuid():N}.json");
        using var cleanup = new TemporaryFile(file);
        var settings = new FileSettingsStore(file);
        settings.Save(new DesktopSettings(PrinterAddress: address, PrinterWidth: 48));

        Assert.Null(await new EposReceiptPrinter(address, settings: settings).PrintAsync([0x1B, 0x40], ct));
        var remembered = Assert.Single(settings.Load().PrinterCertificates!);
        Assert.Equal((address, NetworkShare.Code(own)), (remembered.Key, remembered.Value));
        Assert.Equal((address, 48), (settings.Load().PrinterAddress, settings.Load().PrinterWidth));
        Assert.Null(await new EposReceiptPrinter(address, settings: settings).PrintAsync([0x1B, 0x40], ct));
        Assert.Equal(2, host.Requests);

        // Ab hier erwartet der PC an derselben Adresse ein anderes Gerät.
        ReceiptPrinters.Trust(settings, address, NetworkShare.Code(foreign));
        var printer = new EposReceiptPrinter(address, settings: settings);
        var error = await printer.PrintAsync([0x1B, 0x40], ct);

        Assert.Contains("antwortet ein anderer Bondrucker als bisher. Es wurde nichts gedruckt.", error);
        Assert.Equal(NetworkShare.Code(own), printer.RejectedCertificate);
        Assert.Equal(2, host.Requests);
        Assert.Equal(NetworkShare.Code(foreign), settings.Load().PrinterCertificates![address]);

        // Eine unlesbare Datei wird nicht mit der Voreinstellung überschrieben.
        await File.WriteAllTextAsync(file, "{ halb", ct);
        ReceiptPrinters.Trust(settings, address, NetworkShare.Code(own));
        Assert.Equal("{ halb", await File.ReadAllTextAsync(file, ct));
    }

    private sealed class TemporaryFile(string path) : IDisposable
    {
        public void Dispose() => File.Delete(path);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Nach_einem_Tausch_bestaetigt_nur_die_Leitung_den_neuen_Drucker_und_dann_druckt_er(bool manages)
    {
        using var replaced = NetworkShare.CreateCertificate("NEU", DateTimeOffset.UtcNow);
        await using var host = NetworkShareTests.TlsHost.Start(replaced, Success);
        var address = host.Address.Authority;
        var settings = new MemorySettingsStore();
        ReceiptPrinters.Trust(settings, address, "0000-0000-0000-0000-0000");
        await using var devices = new DevicesViewModel(new StubApi().On("GET /api/locations", new List<LocationDto> { TestData.Location }).Client(), settings)
        {
            CanManageDevice = manages,
            PrinterAddress = address,
            PrinterConnection = ReceiptPrinterConnection.EposHttps,
        };

        await devices.TestPrintCommand.ExecuteAsync(null);
        Assert.Equal((manages, 0), (devices.CanTrustPrinter, host.Requests));

        devices.TrustPrinterCommand.Execute(null);
        Assert.False(devices.CanTrustPrinter);
        await devices.TestPrintCommand.ExecuteAsync(null);

        Assert.Equal(manages ? 1 : 0, host.Requests);
        Assert.Equal(manages, devices.PrinterText == "Probedruck geschickt.");
    }

    [Fact]
    public void Die_Zertifikatsausnahme_gilt_nur_fuer_die_eingetragene_Druckeradresse()
    {
        Assert.True(EposReceiptPrinter.TrustsHost("192.168.192.168", new Uri("https://192.168.192.168/cgi-bin/epos/service.cgi")));
        Assert.False(EposReceiptPrinter.TrustsHost("192.168.192.168", new Uri("https://192.168.192.169/cgi-bin/epos/service.cgi")));
        Assert.False(EposReceiptPrinter.TrustsHost("192.168.192.168", new Uri("http://192.168.192.168/cgi-bin/epos/service.cgi")));
    }
}
