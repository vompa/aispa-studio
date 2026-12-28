using AispaStudio.Api.Data;
using AispaStudio.Api.MailIntake;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Online;

internal interface IUnsecuredAppointmentQuery
{
    /// <summary>Kommende Termine des Standorts mit abgelaufener Frist, die ohne Mailversand nicht freigegeben wurden, nach Beginn; mit Mailversand leer.</summary>
    Task<IReadOnlyList<UnsecuredAppointment>> OverdueAsync(Guid locationId, CancellationToken ct);
}

/// <summary>Welche Gäste das Team wegen fehlender Karte oder Anzahlung selbst ansprechen muss (T-467), das Gegenstück zu <see cref="UnsecuredBookingRelease"/>.</summary>
internal sealed class UnsecuredAppointmentQuery(AispaDbContext db, OnlineDbContext online, Deposits deposits, SpaMailSender mails, TimeProvider time) : IUnsecuredAppointmentQuery
{
    public async Task<IReadOnlyList<UnsecuredAppointment>> OverdueAsync(Guid locationId, CancellationToken ct)
    {
        // Der Kalender fragt oft und hat fast immer einen Mailversand; dann bleibt es bei dieser einen Abfrage.
        if (await mails.CanDeliverAsync(ct))
        {
            return [];
        }

        var now = time.GetUtcNow();
        var holds = (await online.CardGuarantees.AsNoTracking()
                .Where(g => g.LocationId == locationId && g.ReleaseAt != null && g.ReleaseAt <= now
                    && (g.Status == CardGuaranteeStatus.Pending || g.Status == CardGuaranteeStatus.Failed))
                .Select(g => new { g.AppointmentId, Deposit = false, ReleaseAt = g.ReleaseAt!.Value }).ToListAsync(ct))
            .Concat(await online.Deposits.AsNoTracking()
                .Where(d => d.LocationId == locationId && d.ReleaseAt != null && d.ReleaseAt <= now
                    && (d.Status == OnlineDepositStatus.Pending || d.Status == OnlineDepositStatus.Failed))
                .Select(d => new { d.AppointmentId, Deposit = true, ReleaseAt = d.ReleaseAt!.Value }).ToListAsync(ct))
            .ToList();
        if (holds.Count == 0)
        {
            return [];
        }

        var ids = holds.Select(h => h.AppointmentId).ToList();
        var appointments = await db.Appointments.AsNoTracking().Include(a => a.Customer).Include(a => a.Treatment)
            .Where(a => ids.Contains(a.Id) && a.Status == AppointmentStatus.Booked && a.Start > now)
            .ToDictionaryAsync(a => a.Id, ct);
        var paid = await deposits.PaidAtRegisterAsync(ids, ct);
        return [.. holds.Where(h => appointments.ContainsKey(h.AppointmentId) && !(h.Deposit && paid.Contains(h.AppointmentId)))
            .Select(h => (Hold: h, Appointment: appointments[h.AppointmentId]))
            .OrderBy(x => x.Appointment.Start)
            .Select(x => new UnsecuredAppointment(x.Appointment.Id, x.Appointment.Start, x.Appointment.CustomerId, x.Appointment.Customer.InHouseName,
                x.Appointment.Treatment.Name, x.Hold.Deposit, x.Hold.ReleaseAt))];
    }
}
