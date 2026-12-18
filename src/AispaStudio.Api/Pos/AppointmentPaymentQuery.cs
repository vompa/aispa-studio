using AispaStudio.Api.Data;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Pos;

/// <summary>Womit ein Termin bezahlt wurde („bar“, „Karte“, „Gutschein“, eine andere Zahlart, „gemischt“) und auf welchen Belegen.</summary>
internal sealed record AppointmentPayment(string PaidWith, string ReceiptNumbers);

/// <summary>Zahlungsart und Belegnummer je Termin, z. B. für die Terminliste.</summary>
internal interface IAppointmentPaymentQuery
{
    /// <summary>
    /// Nur bezahlte Termine stehen im Ergebnis: die Behandlung ist auf der Rechnung ganz bezahlt. Anzahlungen allein und stornierte Belege zählen nicht;
    /// eine verrechnete Anzahlung zählt mit ihrer Zahlungsart mit.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, AppointmentPayment>> ForAppointmentsAsync(IReadOnlyCollection<Guid> appointmentIds, CancellationToken ct);
}

internal sealed class AppointmentPaymentQuery(AispaDbContext db) : IAppointmentPaymentQuery
{
    public async Task<IReadOnlyDictionary<Guid, AppointmentPayment>> ForAppointmentsAsync(IReadOnlyCollection<Guid> appointmentIds, CancellationToken ct)
    {
        var paidLines = await db.BillLines.AsNoTracking()
            .Where(l => l.Kind == BillLineKind.Appointment && l.AppointmentId != null && appointmentIds.Contains(l.AppointmentId.Value))
            .Join(db.Bills, l => l.BillId, b => b.Id, (l, b) => new { l.Id, l.AppointmentId, l.Amount, l.PaidAmount, b.Status })
            .Where(x => x.Status == BillStatus.Settled || (x.PaidAmount > 0 && x.PaidAmount >= x.Amount))
            .ToDictionaryAsync(x => x.Id, x => x.AppointmentId!.Value, ct);
        var lineIds = paidLines.Keys.ToList();

        var receipts = await db.Receipts.AsNoTracking()
            .Where(r => r.Kind == ReceiptKind.Sale
                && !db.Receipts.Any(v => v.VoidsReceiptId == r.Id)
                && r.Lines.Any(l => l.BillLineId != null && lineIds.Contains(l.BillLineId.Value)))
            .OrderBy(r => r.IssuedAt)
            .Select(r => new
            {
                r.RegisterId,
                r.Number,
                Methods = r.Payments.Select(p => p.Method).ToList(),
                Lines = r.Lines.Where(l => l.BillLineId != null).Select(l => new { BillLineId = l.BillLineId!.Value, l.Amount, l.VoucherId, l.DepositId }).ToList(),
            })
            .AsSplitQuery()
            .ToListAsync(ct);

        var registerIds = receipts.Select(r => r.RegisterId).Distinct().ToList();
        var registers = await db.CashRegisters.AsNoTracking().Where(c => registerIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.Code, ct);
        var depositIds = receipts.SelectMany(r => r.Lines).Select(l => l.DepositId).OfType<Guid>().Distinct().ToList();
        var depositMethods = (await db.AppointmentDeposits.AsNoTracking().Where(d => depositIds.Contains(d.Id))
                .Join(db.Receipts, d => d.ReceiptId, r => r.Id, (d, r) => new { d.Id, Methods = r.Payments.Select(p => p.Method).ToList() })
                .ToListAsync(ct))
            .ToDictionary(x => x.Id, x => x.Methods);

        return receipts
            .SelectMany(r => r.Lines.Where(l => paidLines.ContainsKey(l.BillLineId)).GroupBy(l => paidLines[l.BillLineId]).Select(lines => new
            {
                AppointmentId = lines.Key,
                Number = $"{registers.GetValueOrDefault(r.RegisterId, "–")} Nr. {r.Number}",
                // Einzweck- und Paketgutscheine stehen nicht bei den Zahlungen, sondern als Abzugszeile auf dem Beleg.
                Methods = r.Methods
                    .Concat(lines.Any(l => l.VoucherId != null && l.Amount < 0) ? [PaymentMethod.Voucher] : [])
                    .Concat(lines.Where(l => l.DepositId != null).SelectMany(l => depositMethods[l.DepositId!.Value])),
            }))
            .GroupBy(x => x.AppointmentId)
            .ToDictionary(
                g => g.Key,
                g => new AppointmentPayment(PaidWith(g.SelectMany(x => x.Methods)), string.Join(", ", g.Select(x => x.Number).Distinct())));
    }

    private static string PaidWith(IEnumerable<PaymentMethod> methods) => methods.Distinct().ToList() switch
    {
        [] => "ohne Zahlung",
        [PaymentMethod.Cash] => "bar",
        [var only] => PaymentMethods.Label(only),
        _ => "gemischt",
    };
}
