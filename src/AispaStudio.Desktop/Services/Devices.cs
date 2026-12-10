using System.Globalization;
using System.Net.Security;
using System.Net.Sockets;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services.Opi;
using AispaStudio.Desktop.Services.Zvt;

namespace AispaStudio.Desktop.Services;

/// <summary>Kartenterminal am Empfang, angesteuert von dieser App (per ZVT oder OPI).</summary>
public interface ICardTerminalDriver
{
    Task<CardTerminalResult> PayAsync(decimal amount, CancellationToken ct);

    /// <param name="reference">Belegnummer des Terminals aus der genehmigten Zahlung.</param>
    Task<CardTerminalResult> ReverseAsync(string? reference, CancellationToken ct);

    /// <summary>Gutschrift des Betrags auf die Karte, die der Gast am Terminal vorlegt (nach dem Storno eines Belegs).</summary>
    Task<CardTerminalResult> RefundAsync(decimal amount, CancellationToken ct);
}

/// <summary>Wählt den Treiber nach dem Protokoll, das am Terminal eingerichtet ist.</summary>
public static class CardTerminalDrivers
{
    /// <param name="currency">ISO-Code der Währung am Standort des Terminals (EUR oder CHF).</param>
    public static ICardTerminalDriver Create(PaymentTerminalDto terminal, string currency) => terminal.Protocol switch
    {
        TerminalProtocol.Opi => new OpiClient(terminal.Address ?? "", new OpiOptions(Currency: currency)),
        _ => new ZvtClient(terminal.Address ?? "", new ZvtOptions(CurrencyCode: currency == "CHF" ? 756 : 978)),
    };

    public static string ProtocolName(TerminalProtocol protocol) => protocol == TerminalProtocol.Opi ? "OPI" : "ZVT";
}

/// <summary>Das Terminal war nicht erreichbar; es wurde nichts an das Gerät geschickt.</summary>
public sealed class TerminalUnreachableException(string message) : Exception(message);

/// <summary>Bondrucker am Empfang.</summary>
public interface IReceiptPrinter
{
    /// <summary>Schickt fertige ESC/POS-Befehle; gibt eine Fehlermeldung zurück oder null.</summary>
    Task<string?> PrintAsync(byte[] escPos, CancellationToken ct);
}

/// <summary>
/// Bondrucker im Netz (Port 9100, „RAW“), wie ihn die üblichen Geräte von Epson, Star und Bixolon anbieten.
/// So braucht es keinen Windows-Druckertreiber; den Beleg samt QR-Code und Schnitt erzeugt der Server.
/// </summary>
public sealed class NetworkReceiptPrinter(string address, ITranslator? translator = null) : IReceiptPrinter
{
    public async Task<string?> PrintAsync(byte[] escPos, CancellationToken ct)
    {
        var (host, port) = NetworkAddress.Parse(address, 9100);
        try
        {
            using var client = new TcpClient();
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(10));
            await client.ConnectAsync(host, port, timeout.Token).ConfigureAwait(false);
            await using var stream = client.GetStream();
            await stream.WriteAsync(escPos, timeout.Token).ConfigureAwait(false);
            await stream.FlushAsync(timeout.Token).ConfigureAwait(false);
            return null;
        }
        catch (Exception ex) when (ex is SocketException or IOException or OperationCanceledException)
        {
            return (translator ?? Translations.German).Translate(TextKeys.Keys.Devices.Printer.Unreachable, new { address });
        }
    }
}

/// <summary>Wie dieser PC den Bondrucker anspricht (T-210, ADR 0114).</summary>
public enum ReceiptPrinterConnection
{
    /// <summary>ESC/POS roh über TCP, Port 9100.</summary>
    Raw,

    /// <summary>Epson ePOS-Print per HTTPS; nötig bei Epson-Druckern mit „Secure Printing“ (in der EU ab Werk seit 2025).</summary>
    EposHttps,
}

public static class ReceiptPrinters
{
    public static IReceiptPrinter Create(string address, ReceiptPrinterConnection connection, ITranslator? translator = null) => connection switch
    {
        ReceiptPrinterConnection.EposHttps => new EposReceiptPrinter(address, translator: translator),
        _ => new NetworkReceiptPrinter(address, translator),
    };
}

/// <summary>
/// Bondrucker von Epson über ePOS-Print (HTTPS, Port 443). Schickt dieselben ESC/POS-Befehle wie über Port 9100, als Hex im Element
/// <c>command</c>; der Drucker meldet zurück, ob gedruckt wurde. Das selbst signierte Zertifikat des Druckers gilt nur für die
/// eingetragene Adresse (ADR 0114): verschlüsselt, aber ohne Prüfung der Echtheit.
/// </summary>
public sealed class EposReceiptPrinter(string address, HttpMessageHandler? handler = null, ITranslator? translator = null) : IReceiptPrinter
{
    private const string Namespace = "http://www.epson-pos.com/schemas/2011/03/epos-print";
    private readonly ITranslator _translator = translator ?? Translations.Current;

    public async Task<string?> PrintAsync(byte[] escPos, CancellationToken ct)
    {
        var (host, port) = NetworkAddress.Parse(address, 443);
        using var client = new HttpClient(handler ?? TrustingHandler(host), disposeHandler: handler is null) { Timeout = TimeSpan.FromSeconds(20) };
        var body = $"""<?xml version="1.0" encoding="utf-8"?><s:Envelope xmlns:s="http://schemas.xmlsoap.org/soap/envelope/"><s:Body><epos-print xmlns="{Namespace}"><command>{Convert.ToHexStringLower(escPos)}</command></epos-print></s:Body></s:Envelope>""";
        using var content = new StringContent(body, Encoding.UTF8, "text/xml");
        content.Headers.Add("SOAPAction", "\"\"");
        try
        {
            using var response = await client.PostAsync(new UriBuilder("https", host, port, "cgi-bin/epos/service.cgi", "?devid=local_printer&timeout=10000").Uri, content, ct)
                .ConfigureAwait(false);
            var answer = XDocument.Parse(await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false))
                .Descendants(XName.Get("response", Namespace)).FirstOrDefault();
            if (answer is null)
            {
                return _translator.Translate(TextKeys.Keys.Devices.Printer.Failed, new { code = (int)response.StatusCode });
            }

            var code = (string?)answer.Attribute("code") ?? "";
            return (string?)answer.Attribute("success") == "true" ? null
                : code == "EX_TIMEOUT" ? _translator.Translate(TextKeys.Keys.Devices.Printer.NoResponse, new { address = host })
                : _translator.Translate(TextKeys.Keys.Devices.Printer.Failed, new { code });
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            // Die Zeit der App ist um; der Auftrag kann trotzdem schon beim Drucker liegen.
            return _translator.Translate(TextKeys.Keys.Devices.Printer.Timeout, new { address = host });
        }
        // UriBuilder meldet einen unlesbaren Rechnernamen seit .NET 11 als ArgumentException.
        catch (Exception ex) when (ex is UriFormatException or ArgumentException)
        {
            return _translator.Translate(TextKeys.Keys.Devices.Printer.InvalidAddress, new { address = address.Trim() });
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or OperationCanceledException or XmlException)
        {
            return _translator.Translate(TextKeys.Keys.Devices.Printer.Unreachable, new { address = host });
        }
    }

    /// <summary>Die Ausnahme vom Zertifikat gilt nur per HTTPS und nur für den eingetragenen Drucker.</summary>
    public static bool TrustsHost(string printerHost, Uri? request) =>
        request is { Scheme: "https" } && string.Equals(request.Host, printerHost.Trim(), StringComparison.OrdinalIgnoreCase);

    private static HttpClientHandler TrustingHandler(string host) => new()
    {
        ServerCertificateCustomValidationCallback = (request, _, _, errors) => errors == SslPolicyErrors.None || TrustsHost(host, request.RequestUri),
    };
}

public static class NetworkAddress
{
    /// <summary>„192.168.1.50:20007“ oder nur „192.168.1.50“ (dann der übliche Port).</summary>
    public static (string Host, int Port) Parse(string address, int defaultPort)
    {
        var text = address.Trim();
        var colon = text.LastIndexOf(':');
        return colon > 0 && int.TryParse(text[(colon + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out var port) && port is > 0 and < 65536
            ? (text[..colon], port)
            : (text, defaultPort);
    }
}
