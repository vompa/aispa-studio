using AispaStudio.Api.Data;
using AispaStudio.Api.Scheduling;
using AispaStudio.Contracts;

namespace AispaStudio.Api.Demo.Cases;

/// <summary>
/// Ein abgelaufener und ein bald ablaufender Gutschein. Die Kassa verlangt beim Verkauf ein Ablaufdatum in der Zukunft, deshalb verkauft sie
/// schon der Verlauf (<see cref="DemoHistory"/>, am ersten Öffnungstag in Wien) und nicht erst die Beispiel-Fälle. Ohne Zufall, damit der übrige
/// Verlauf gleich bleibt.
/// </summary>
internal sealed record DatedVoucher(string Name, Guid CustomerId, decimal Value, DateOnly ValidUntil)
{
    /// <summary>
    /// Legt die zwei Käufer an. Erst aufrufen, nachdem der Verlauf seine Gäste geladen hat: sonst würfelt er sie mit aus.
    /// </summary>
    public static async Task<List<DatedVoucher>> AddBuyersAsync(AispaDbContext db, DateTimeOffset now, TimeZoneInfo zone, CancellationToken ct)
    {
        var today = LocalTime.LocalDate(now, zone);
        var expired = Buyer("Elke", "Gutschein-Abgelaufen", "Gutschein seit drei Tagen abgelaufen");
        var expiring = Buyer("Bernd", "Gutschein-Baldablauf", "Gutschein läuft in zehn Tagen ab");
        db.Customers.AddRange(expired, expiring);
        await db.SaveChangesAsync(ct);
        return
        [
            new("Abgelaufener Gutschein", expired.Id, 35m, today.AddDays(-3)),
            new("Bald ablaufender Gutschein", expiring.Id, 45m, today.AddDays(10)),
        ];

        Customer Buyer(string firstName, string lastName, string note) =>
            new() { FirstName = firstName, LastName = lastName, Note = DemoCaseContext.NotePrefix + note, CreatedAt = now };
    }

    /// <summary>Verkauf an der Kassa, mit Karte bezahlt (so bleibt der Bargeldbestand des Verlaufs unverändert).</summary>
    public async Task SellAsync(IDemoOps pos, Guid registerId, string? userId, DateOnly soldOn, CancellationToken ct)
    {
        // Vor der Rechnung prüfen, sonst bliebe sie leer offen.
        if (ValidUntil <= soldOn)
        {
            throw new InvalidOperationException($"Verkauf am {soldOn:d} mit Ablaufdatum {ValidUntil:d}: der Verlauf reicht nicht weit genug zurück.");
        }

        var bill = DemoCaseContext.Require(await pos.CreateBillAsync(new BillInput(registerId, CustomerId, []), ct));
        var line = new BillLineInput(BillLineKind.Voucher, null, null, 1, Value, 0, null, null, null, VoucherKind.MultiPurpose, null,
            ValidUntil: ValidUntil);
        DemoCaseContext.Require(await pos.AddLineAsync(bill.Id, line, supervisor: false, ct));
        DemoCaseContext.Require(await pos.CheckoutAsync(bill.Id, new CheckoutRequest(null, [DemoCaseContext.Card(Value)]), userId, ct));
    }
}
