using AispaStudio.Api.Data;
using AispaStudio.Api.Pos;
using AispaStudio.Api.Scheduling;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Online;

internal interface ICancellationDepositQuery
{
    /// <summary>Bezahlte Anzahlungen dieses und aller folgenden Termine der Serie; <c>null</c>, wenn es den Termin nicht gibt oder er zu keiner Serie gehört.</summary>
    Task<PaidDepositSummary?> ForSeriesFromAsync(Guid appointmentId, bool canReturn, CancellationToken ct);

    /// <summary>Bezahlte Anzahlungen der offenen Termine einer gemeinsamen Buchung; <c>null</c>, wenn es die Buchung am Standort nicht gibt.</summary>
    Task<PaidDepositSummary?> ForGroupAsync(Guid locationId, Guid groupId, bool canReturn, CancellationToken ct);

    /// <summary>Bezahlte Anzahlungen je Termin; Termine ohne Anzahlung fehlen.</summary>
    Task<IReadOnlyDictionary<Guid, PaidDepositSummary>> ForAppointmentsAsync(IReadOnlyCollection<Guid> appointmentIds, CancellationToken ct, bool canReturn = false);

    /// <summary>
    /// Ist die Absage rechtzeitig laut Stornofrist des Termins (<see cref="ICancellationDeadlines"/>)? Bei einem stornierten Termin zählt der Zeitpunkt der Absage
    /// (letzte Änderung), sonst jetzt. <c>false</c>, wenn es den Termin nicht gibt.
    /// </summary>
    Task<bool> IsInTimeAsync(Guid appointmentId, CancellationToken ct);

    /// <summary>Stammt der Anzahlungsbeleg aus einer Online-Zahlung? Dann erstattet nach dem Storno der Zahlungsanbieter.</summary>
    Task<bool> IsPaidOnlineAsync(Guid receiptId, CancellationToken ct);
}

/// <summary>
/// Welche bezahlten Anzahlungen beim Absagen offen sind (T-274) und welche davon die Rückfrage mit zurückgeben kann. Nur zum Anzeigen und Prüfen; hier fließt
/// kein Geld, zurück geht es nur über <see cref="DepositReturns"/>.
/// </summary>
internal sealed class CancellationDepositQuery(AispaDbContext db, OnlineDbContext online, ICancellationDeadlines deadlines, TimeProvider time) : ICancellationDepositQuery
{
    public async Task<PaidDepositSummary?> ForSeriesFromAsync(Guid appointmentId, bool canReturn, CancellationToken ct)
    {
        var from = await db.Appointments.AsNoTracking().FirstOrDefaultAsync(a => a.Id == appointmentId, ct);
        if (from?.SeriesId is not { } seriesId)
        {
            return null;
        }

        var ids = await db.Appointments.AsNoTracking().Where(BookingService.CancelledWithSeriesFrom(seriesId, from.Id, from.Start)).Select(a => a.Id).ToListAsync(ct);
        return await SumAsync(from.LocationId, ids, canReturn, ct);
    }

    public async Task<PaidDepositSummary?> ForGroupAsync(Guid locationId, Guid groupId, bool canReturn, CancellationToken ct)
    {
        var parts = await db.Appointments.AsNoTracking().Where(a => a.GroupId == groupId && a.LocationId == locationId)
            .Select(a => new { a.Id, a.Status }).ToListAsync(ct);
        return parts.Count == 0
            ? null
            : await SumAsync(locationId, [.. parts.Where(a => a.Status is AppointmentStatus.Booked or AppointmentStatus.CheckedIn).Select(a => a.Id)], canReturn, ct);
    }

    public async Task<bool> IsInTimeAsync(Guid appointmentId, CancellationToken ct)
    {
        var appointment = await db.Appointments.AsNoTracking().Where(a => a.Id == appointmentId)
            .Select(a => new { a.LocationId, a.Start, a.Status, a.CancelledAt }).FirstOrDefaultAsync(ct);
        return appointment is not null
            && IsInTime(appointment.Status == AppointmentStatus.Cancelled ? appointment.CancelledAt ?? time.GetUtcNow() : time.GetUtcNow(), appointment.Start,
                (await deadlines.HoursForAsync([(appointmentId, appointment.LocationId)], ct))[appointmentId]);
    }

    public Task<bool> IsPaidOnlineAsync(Guid receiptId, CancellationToken ct) =>
        online.Deposits.AsNoTracking().AnyAsync(d => d.ReceiptId == receiptId && d.ProviderReference != null, ct);

    private static bool IsInTime(DateTimeOffset cancelledAt, DateTimeOffset start, int deadlineHours) => cancelledAt <= start.AddHours(-deadlineHours);

    // Nur was DepositReturns auch zurückgibt: die älteste offene Anzahlung je Termin, mit Beleg, allein auf dem Beleg.
    private async Task<IReadOnlyDictionary<Guid, ReturnableDeposit>> ReturnableAsync(IReadOnlyCollection<Guid> appointmentIds, CancellationToken ct)
    {
        var open = await db.AppointmentDeposits.AsNoTracking()
            .Where(d => appointmentIds.Contains(d.AppointmentId) && d.VoidedAt == null && d.SettledOnReceiptId == null)
            .OrderBy(d => d.CreatedAt).ThenBy(d => d.Id)
            .Select(d => new { d.AppointmentId, d.Amount, d.ReceiptId })
            .ToListAsync(ct);
        var mixed = await AppointmentDepositQueries.MixedReceiptsAsync(db, [.. open.Select(d => d.ReceiptId)], ct);
        var appointments = await db.Appointments.AsNoTracking().Where(a => appointmentIds.Contains(a.Id))
            .Select(a => new { a.Id, a.LocationId, a.Start }).ToDictionaryAsync(a => a.Id, ct);
        var hours = await deadlines.HoursForAsync([.. appointments.Values.Select(a => (a.Id, a.LocationId))], ct);
        var receiptIds = open.Select(d => d.ReceiptId).ToList();
        var paidOnline = (await online.Deposits.AsNoTracking().Where(d => d.ProviderReference != null && d.ReceiptId != null && receiptIds.Contains(d.ReceiptId.Value))
            .Select(d => d.ReceiptId!.Value).ToListAsync(ct)).ToHashSet();
        var atTerminal = (await db.CardPayments.AsNoTracking().Where(c => c.ReceiptId != null && receiptIds.Contains(c.ReceiptId.Value) && c.Status == CardPaymentStatus.Approved)
            .Select(c => c.ReceiptId!.Value).ToListAsync(ct)).ToHashSet();

        var now = time.GetUtcNow();
        return open.DistinctBy(d => d.AppointmentId)
            .Where(d => !mixed.Contains(d.ReceiptId))
            .Select(d => (Deposit: d, Appointment: appointments[d.AppointmentId]))
            .Where(x => IsInTime(now, x.Appointment.Start, hours[x.Appointment.Id]))
            .ToDictionary(x => x.Deposit.AppointmentId, x => new ReturnableDeposit(x.Deposit.AppointmentId, x.Appointment.Start, x.Deposit.Amount, x.Deposit.ReceiptId,
                paidOnline.Contains(x.Deposit.ReceiptId), atTerminal.Contains(x.Deposit.ReceiptId)));
    }

    public async Task<IReadOnlyDictionary<Guid, PaidDepositSummary>> ForAppointmentsAsync(IReadOnlyCollection<Guid> appointmentIds, CancellationToken ct,
        bool canReturn = false)
    {
        var receipted = await AppointmentDepositQueries.OpenAsync(db, appointmentIds, ct);
        // Online bezahlt, der Beleg entsteht noch oder fehlt: Das Geld ist schon da, die Kassa kennt es noch nicht.
        var withoutReceipt = (await online.Deposits.AsNoTracking()
            .Where(d => appointmentIds.Contains(d.AppointmentId) && d.Status == OnlineDepositStatus.Paid)
            .Select(d => new { d.AppointmentId, d.Amount }).ToListAsync(ct)).ToLookup(d => d.AppointmentId, d => d.Amount);
        var paid = appointmentIds.Distinct()
            .Select(id => (Id: id, Amounts: receipted[id].Select(d => d.Amount).Concat(withoutReceipt[id]).ToList()))
            .Where(p => p.Amounts.Count > 0).ToList();
        if (paid.Count == 0)
        {
            return new Dictionary<Guid, PaidDepositSummary>();
        }

        var currencies = await db.Appointments.AsNoTracking().Where(a => appointmentIds.Contains(a.Id))
            .Join(db.Locations, a => a.LocationId, l => l.Id, (a, l) => new { a.Id, l.Currency })
            .ToDictionaryAsync(a => a.Id, a => a.Currency, ct);
        var returnable = canReturn ? await ReturnableAsync(appointmentIds, ct) : null;
        return paid.ToDictionary(p => p.Id, p => new PaidDepositSummary(p.Amounts.Count, p.Amounts.Sum(), currencies[p.Id],
            returnable?.GetValueOrDefault(p.Id) is { } one ? [one] : null));
    }

    private async Task<PaidDepositSummary> SumAsync(Guid locationId, IReadOnlyCollection<Guid> appointmentIds, bool canReturn, CancellationToken ct)
    {
        var deposits = (await ForAppointmentsAsync(appointmentIds, ct, canReturn)).Values;
        var currency = await db.Locations.AsNoTracking().Where(l => l.Id == locationId).Select(l => l.Currency).FirstAsync(ct);
        List<ReturnableDeposit> returnable = [.. deposits.SelectMany(d => d.Returnable ?? []).OrderBy(d => d.Start)];
        return new PaidDepositSummary(deposits.Sum(d => d.Count), deposits.Sum(d => d.Amount), currency, returnable.Count == 0 ? null : returnable);
    }
}
