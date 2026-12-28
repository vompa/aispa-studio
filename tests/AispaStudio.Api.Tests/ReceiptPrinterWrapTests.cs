using AispaStudio.Api.Pos;
using AispaStudio.Contracts;

namespace AispaStudio.Api.Tests;

/// <summary>Bon für den Bondrucker bei 32, 42 und 48 Zeichen: Umbruch statt Abschneiden, zentrierte Hinweise, Vermerk „Kopie“.</summary>
public sealed class ReceiptPrinterWrapTests
{
    private const string LongPosition = "Anzahlung Rückenmassage Express 19.12.2026 11:15";
    private const string LongReason = "Online rechtzeitig storniert; Anzahlung";

    private static TimeZoneInfo Vienna => TimeZoneInfo.FindSystemTimeZoneById("Europe/Vienna");

    private static ReceiptDto Void(bool practice = false, string description = LongPosition) => new(
        Guid.NewGuid(), Guid.NewGuid(), "KASSA1", 17, ReceiptKind.Void, new DateTimeOffset(2026, 12, 15, 10, 0, 0, TimeSpan.Zero),
        "Day Spa Wien", null, null,
        [new ReceiptLineDto(description, 1, -14.70m, TaxCategory.Normal, 20m, Guid.NewGuid(), "4000", null)],
        [new TaxLineDto(TaxCategory.Normal, 20m, -14.70m, -12.25m, -2.45m)],
        [new PaymentDto(PaymentMethod.Cash, -14.70m, null, null)],
        -14.70m, 0m, null, null, LongReason, "_R1-AT1_KASSA1_17", false, [], IsPractice: practice);

    [Theory]
    [InlineData(32)]
    [InlineData(42)]
    [InlineData(48)]
    public void Lange_Position_und_Stornogrund_brechen_um_und_der_Betrag_bleibt_in_der_ersten_Zeile(int width)
    {
        var rows = ReceiptPrinter.Text(Void(), Vienna, "EUR", width).Split('\n');

        Assert.All(rows, row => Assert.True(row.Length <= width, row));
        var first = Array.FindIndex(rows, r => r.StartsWith("Anzahlung", StringComparison.Ordinal) && r.EndsWith("-14,70", StringComparison.Ordinal));
        Assert.EndsWith("-14,70", rows[first], StringComparison.Ordinal);
        var position = new List<string> { rows[first][..^"-14,70".Length].Trim() };
        for (var i = first + 1; rows[i].Length > 0 && !rows[i].StartsWith('-') && !rows[i].StartsWith("Summe", StringComparison.Ordinal); i++)
        {
            Assert.DoesNotContain("-14,70", rows[i], StringComparison.Ordinal);
            position.Add(rows[i].Trim());
        }

        Assert.Equal(LongPosition, string.Join(' ', position));
        var reason = rows.Where(r => r.Length > 0).SkipWhile(r => !r.StartsWith("Storno:", StringComparison.Ordinal)).TakeWhile(r => !r.StartsWith('-'));
        Assert.Equal($"Storno: {LongReason}", string.Join(' ', reason));
    }

    [Fact]
    public void Ein_Wort_laenger_als_die_Zeile_wird_hart_geteilt_und_nicht_verworfen()
    {
        var word = new string('X', 70);

        var rows = ReceiptPrinter.Text(Void(description: word), Vienna, "EUR", 32).Split('\n');

        Assert.All(rows, row => Assert.True(row.Length <= 32, row));
        Assert.Equal(word, string.Concat(rows.Where(r => r.StartsWith('X')).Select(r => r.Split(' ')[0])));
    }

    [Fact]
    public void Uebungshinweis_und_Kopie_stehen_zentriert_auch_wenn_der_Hinweis_umbricht()
    {
        var rows = ReceiptPrinter.Text(Void(practice: true), Vienna, "EUR", 32, copy: true).Split('\n');

        Assert.Equal(["  ÜBUNGSKASSA – kein gültiger", "             Beleg"], rows[..2].Select(r => r.TrimEnd()));
        Assert.Equal(new string(' ', (32 - "Kopie".Length) / 2) + "Kopie", rows[2]);
        Assert.DoesNotContain("Kopie", ReceiptPrinter.Text(Void(), Vienna, "EUR", 32), StringComparison.Ordinal);
    }
}
