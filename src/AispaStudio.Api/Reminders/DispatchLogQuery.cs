using AispaStudio.Api.Data;
using AispaStudio.Api.Retention;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Reminders;

/// <summary>Filter des Versandprotokolls; leer heißt „alle“.</summary>
internal sealed record DispatchLogFilter(DispatchKind? Kind, ReminderChannel? Channel, ReminderState? Result, int Days);

/// <summary>Das Versandprotokoll aus beiden Quellen: Terminerinnerungen und Wiederbuchungs-Hinweise.</summary>
internal interface IDispatchLogQuery
{
    /// <summary>Beide Quellen im Zeitraum mit den Filtern, neueste zuerst, höchstens <paramref name="size"/> Zeilen.</summary>
    Task<List<DispatchLogEntryDto>> ListAsync(DispatchLogFilter filter, DateTimeOffset now, int size, CancellationToken ct);

    /// <summary>Wie viele Einträge es mit denselben Filtern ohne Grenze sind.</summary>
    Task<int> CountAsync(DispatchLogFilter filter, DateTimeOffset now, CancellationToken ct);
}

internal sealed class DispatchLogQuery(AispaDbContext db) : IDispatchLogQuery
{
    public async Task<List<DispatchLogEntryDto>> ListAsync(DispatchLogFilter filter, DateTimeOffset now, int size, CancellationToken ct)
    {
        var since = now.AddDays(-filter.Days);
        var entries = new List<DispatchLogEntryDto>();
        if (WithReminders(filter))
        {
            entries.AddRange(await RemindersAsync(filter, since, size, ct));
        }

        if (WithRebooks(filter))
        {
            entries.AddRange(await RebooksAsync(filter, since, size, ct));
        }

        return [.. entries.OrderByDescending(e => e.At).Take(size)];
    }

    public async Task<int> CountAsync(DispatchLogFilter filter, DateTimeOffset now, CancellationToken ct)
    {
        var since = now.AddDays(-filter.Days);
        var reminders = WithReminders(filter) ? await Reminders(filter, since).CountAsync(ct) : 0;
        var rebooks = WithRebooks(filter) ? await Rebooks(filter, since).CountAsync(ct) : 0;
        return reminders + rebooks;
    }

    private static bool WithReminders(DispatchLogFilter filter) => filter.Kind is null or DispatchKind.Reminder;

    // Wiederbuchungs-Hinweise gehen immer per Mail.
    private static bool WithRebooks(DispatchLogFilter filter) =>
        filter.Kind is null or DispatchKind.Rebook && filter.Channel is null or ReminderChannel.Email;

    private IQueryable<AppointmentReminder> Reminders(DispatchLogFilter filter, DateTimeOffset since)
    {
        var query = db.AppointmentReminders.AsNoTracking().Where(r => r.BundledWithId == null && (r.SentAt ?? r.CreatedAt) >= since);
        if (filter.Channel is { } channel)
        {
            query = query.Where(r => r.Channel == channel);
        }

        if (filter.Result is { } state)
        {
            query = query.Where(r => r.State == state);
        }

        return query;
    }

    private async Task<List<DispatchLogEntryDto>> RemindersAsync(DispatchLogFilter filter, DateTimeOffset since, int size, CancellationToken ct)
    {
        var rows = await Reminders(filter, since).OrderByDescending(r => r.SentAt ?? r.CreatedAt).Take(size).ToListAsync(ct);
        var appointmentIds = rows.Select(r => r.AppointmentId).Distinct().ToList();
        var appointments = await db.Appointments.AsNoTracking().Where(a => appointmentIds.Contains(a.Id))
            .Select(a => new { a.Id, a.CustomerId, a.TreatmentId }).ToDictionaryAsync(a => a.Id, ct);
        var names = await NamesAsync(appointments.Values.Select(a => a.CustomerId).Distinct().ToList(), ct);
        var treatments = await TreatmentNamesAsync(appointments.Values.Select(a => a.TreatmentId).Distinct().ToList(), ct);
        return rows.Select(r =>
        {
            var appointment = appointments.GetValueOrDefault(r.AppointmentId);
            return new DispatchLogEntryDto(r.Id, DispatchKind.Reminder, appointment?.CustomerId ?? Guid.Empty,
                appointment is null ? "" : names.GetValueOrDefault(appointment.CustomerId, ""),
                appointment is null ? "" : treatments.GetValueOrDefault(appointment.TreatmentId, ""),
                r.Channel, r.State.ToString(), r.SentAt ?? r.CreatedAt, r.AppointmentStart, null, r.Error);
        }).ToList();
    }

    private IQueryable<RebookReminder> Rebooks(DispatchLogFilter filter, DateTimeOffset since)
    {
        var query = db.RebookReminders.AsNoTracking().Where(r => (r.SentAt ?? r.CreatedAt) >= since);
        if (filter.Result is { } state)
        {
            query = query.Where(r => r.State == state);
        }

        return query;
    }

    private async Task<List<DispatchLogEntryDto>> RebooksAsync(DispatchLogFilter filter, DateTimeOffset since, int size, CancellationToken ct)
    {
        var rows = await Rebooks(filter, since).OrderByDescending(r => r.SentAt ?? r.CreatedAt).Take(size).ToListAsync(ct);
        var names = await NamesAsync(rows.Select(r => r.CustomerId).Distinct().ToList(), ct);
        var treatments = await TreatmentNamesAsync(rows.Select(r => r.TreatmentId).Distinct().ToList(), ct);
        return rows.Select(r => new DispatchLogEntryDto(r.Id, DispatchKind.Rebook, r.CustomerId, names.GetValueOrDefault(r.CustomerId, ""),
            treatments.GetValueOrDefault(r.TreatmentId, ""), ReminderChannel.Email, r.State.ToString(), r.SentAt ?? r.CreatedAt, null, r.Text, r.Error)).ToList();
    }

    private Task<Dictionary<Guid, string>> NamesAsync(List<Guid> ids, CancellationToken ct) =>
        db.Customers.AsNoTracking().Where(c => ids.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.InHouseName, ct);

    private Task<Dictionary<Guid, string>> TreatmentNamesAsync(List<Guid> ids, CancellationToken ct) =>
        db.Treatments.AsNoTracking().Where(t => ids.Contains(t.Id)).ToDictionaryAsync(t => t.Id, t => t.Name, ct);
}
