using AispaStudio.Api.Data;
using AispaStudio.Api.Pos;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Online;

internal interface IRegisterDepositQuery
{
    /// <summary>Stand der Anzahlung an der Kassa zu einem Termin; <c>null</c>, wenn es den Termin (im eigenen Spa) nicht gibt.</summary>
    Task<RegisterDepositDto?> ForAsync(Guid appointmentId, CancellationToken ct);
}

/// <summary>
/// Ob sich zu einem Termin an der Kassa eine Anzahlung kassieren lässt (T-265). Die Regel gilt nur für das Angebot in der Oberfläche; die Kassa selbst
/// nimmt weiterhin auch Anzahlungen auf stornierte Termine an (<see cref="PosService"/>). Ein Zahlungskonto braucht es dafür nicht.
/// </summary>
internal sealed class RegisterDepositQuery(AispaDbContext db, OnlineDbContext online, OnlineRules rules, TimeProvider time) : IRegisterDepositQuery
{
    public async Task<RegisterDepositDto?> ForAsync(Guid appointmentId, CancellationToken ct)
    {
        var appointment = await db.Appointments.AsNoTracking().Include(a => a.Treatment).FirstOrDefaultAsync(a => a.Id == appointmentId, ct);
        if (appointment is null)
        {
            return null;
        }

        var currency = await db.Locations.AsNoTracking().Where(l => l.Id == appointment.LocationId).Select(l => l.Currency).FirstAsync(ct);
        var percent = Deposits.EffectivePercent(await rules.ForAsync(appointment.LocationId, ct), appointment.Treatment);
        var suggested = CardGuarantees.Fee(appointment.Price, percent);
        return new RegisterDepositDto(
            await CanCollectAsync(appointment, ct),
            suggested > 0 ? suggested : null,
            appointment.Price,
            currency,
            await PaidAsync(appointmentId, ct));
    }

    private async Task<bool> CanCollectAsync(Scheduling.Appointment appointment, CancellationToken ct)
    {
        if (appointment.Status != AppointmentStatus.Booked || appointment.Start <= time.GetUtcNow() || appointment.Price <= 0
            || appointment is { PlatformPayment: PlatformPayment.Prepaid, PrepaidAmount: > 0 })
        {
            return false;
        }

        // Online bezahlt, der Beleg entsteht noch: das Geld ist schon da.
        if (await online.Deposits.AnyAsync(d => d.AppointmentId == appointment.Id && d.Status == OnlineDepositStatus.Paid, ct)
            || await online.CardGuarantees.AnyAsync(g => g.AppointmentId == appointment.Id
                && (g.Status == CardGuaranteeStatus.Saved || g.Status == CardGuaranteeStatus.Pending || g.Status == CardGuaranteeStatus.AwaitingConsent), ct))
        {
            return false;
        }

        return !await db.BillLines.AnyAsync(l => l.AppointmentId == appointment.Id && l.Kind == BillLineKind.Appointment && l.PaidAmount > 0, ct)
            && !await AppointmentDepositQueries.HasDepositAsync(db, appointment.Id, ct);
    }

    /// <summary>Nur an der Kassa bezahlt: den Stand einer Online-Anzahlung zeigt schon der Online-Auftrag.</summary>
    private async Task<RegisterDepositPayment?> PaidAsync(Guid appointmentId, CancellationToken ct)
    {
        var paid = await db.AppointmentDeposits.AsNoTracking()
            .Where(d => d.AppointmentId == appointmentId && d.VoidedAt == null)
            .Join(db.Receipts.AsNoTracking(), d => d.ReceiptId, r => r.Id, (d, r) => new { d.Amount, Receipt = r })
            .Where(x => x.Receipt.CreatedByUserId != ReceiptOnlineDepositHandler.OnlineUser)
            .Join(db.CashRegisters.AsNoTracking(), x => x.Receipt.RegisterId, c => c.Id,
                (x, c) => new { x.Amount, x.Receipt.IssuedAt, x.Receipt.Number, c.Code })
            .FirstOrDefaultAsync(ct);
        return paid is null ? null : new RegisterDepositPayment(paid.Amount, paid.IssuedAt, $"{paid.Code} Nr. {paid.Number}");
    }
}
