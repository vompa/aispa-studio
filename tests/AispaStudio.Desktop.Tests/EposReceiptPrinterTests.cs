using System.Net;
using System.Text;
using AispaStudio.Desktop.Services;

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

    [Fact]
    public void Die_Zertifikatsausnahme_gilt_nur_fuer_die_eingetragene_Druckeradresse()
    {
        Assert.True(EposReceiptPrinter.TrustsHost("192.168.192.168", new Uri("https://192.168.192.168/cgi-bin/epos/service.cgi")));
        Assert.False(EposReceiptPrinter.TrustsHost("192.168.192.168", new Uri("https://192.168.192.169/cgi-bin/epos/service.cgi")));
        Assert.False(EposReceiptPrinter.TrustsHost("192.168.192.168", new Uri("http://192.168.192.168/cgi-bin/epos/service.cgi")));
    }
}
