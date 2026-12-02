using AispaStudio.Api.Access;
using AispaStudio.Api.Data;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace AispaStudio.Api.Closures;

/// <summary>
/// Das Zurücknehmen einer Absage des Betriebs ist gescheitert (T-156). Eigene Zeile statt einer Spalte am Termin: so ändert das Festhalten die Version des Termins nicht,
/// und ein folgendes Zurücknehmen zu neuer Zeit mit dem Stand des Kalenders gilt nicht als veraltet.
/// </summary>
public sealed class RestoreFailure
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid AppointmentId { get; init; }
    public DateTimeOffset FailedAt { get; set; }

    /// <summary>„Kein Ersatz gewünscht“ (T-180): wann und von wem; die Zeile bleibt als Vermerk stehen, ein erneutes Scheitern legt eine neue an.</summary>
    public DateTimeOffset? DismissedAt { get; init; }
    public string? DismissedByUserId { get; init; }
    public string? DismissedByName { get; init; }
}

/// <summary>Offene Fälle „Absage zugestellt, Zurücknehmen gescheitert, kein Ersatztermin“ (T-156): festhalten, nach dem Wiederherstellen löschen, ohne Ersatz schließen (T-180), je Standort abfragen.</summary>
public interface IFailedRestores
{
    /// <summary>Hält fest, dass das Zurücknehmen gescheitert ist; nur bei einer Absage des Betriebs, denn nur sie hat eine Nachricht an den Gast.</summary>
    Task RecordAsync(Guid appointmentId, CancellationToken ct);

    /// <summary>Der Termin ist wieder gebucht: der offene Fall ist erledigt. Vermerke „Kein Ersatz gewünscht“ bleiben.</summary>
    Task ClearAsync(Guid appointmentId, CancellationToken ct);

    /// <summary>
    /// „Kein Ersatz gewünscht“ (T-180): schließt den offenen Fall mit der angemeldeten Person und der Zeit. Ist nichts mehr offen, bleibt alles, wie es ist.
    /// <c>false</c>, wenn es zu dem Termin (für diesen Mandanten) nie einen Fall gab.
    /// </summary>
    Task<bool> DismissAsync(Guid appointmentId, CancellationToken ct);

    /// <summary>
    /// Offene Fälle des Standorts: nicht ohne Ersatz geschlossen, der Termin ist weiter vom Betrieb storniert, der Gast ist nicht anonymisiert,
    /// die Absage ist beim Gast (gesendet oder fällig), und dem Fall ist kein Ersatztermin zugeordnet (<see cref="ReplacementMatching"/>).
    /// </summary>
    Task<List<FailedRestoreDto>> OpenAtAsync(Guid locationId, CancellationToken ct);
}

internal sealed class FailedRestores(AispaDbContext db, AccessService access, TimeProvider time) : IFailedRestores
{
    public async Task RecordAsync(Guid appointmentId, CancellationToken ct)
    {
        if (!await db.Appointments.AsNoTracking().AnyAsync(a => a.Id == appointmentId && a.Status == AppointmentStatus.Cancelled && a.CancelledByBusiness, ct))
        {
            return;
        }

        // Solange ein Fall offen ist, zählt das erste Scheitern: ein späterer Versuch darf einen inzwischen gebuchten Ersatztermin nicht wieder „älter“ machen.
        // Nach „Kein Ersatz gewünscht“ (T-180) ist ein erneutes Scheitern ein neuer Fall: jemand wollte den Termin doch wieder.
        if (await db.RestoreFailures.AnyAsync(f => f.AppointmentId == appointmentId && f.DismissedAt == null, ct))
        {
            return;
        }

        var failure = new RestoreFailure { AppointmentId = appointmentId, FailedAt = time.GetUtcNow() };
        db.RestoreFailures.Add(failure);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: UniqueViolation })
        {
            // Ein anderer Rechner hat denselben Fall im selben Augenblick festgehalten: dann ist er schon da.
            db.Entry(failure).State = EntityState.Detached;
        }
    }

    public Task ClearAsync(Guid appointmentId, CancellationToken ct) =>
        db.RestoreFailures.Where(f => f.AppointmentId == appointmentId && f.DismissedAt == null).ExecuteDeleteAsync(ct);

    public async Task<bool> DismissAsync(Guid appointmentId, CancellationToken ct)
    {
        var cases = await (
                from failure in db.RestoreFailures.AsNoTracking()
                join appointment in db.Appointments.AsNoTracking() on failure.AppointmentId equals appointment.Id
                where failure.AppointmentId == appointmentId
                select new { failure.Id, failure.DismissedAt, appointment.LocationId })
            .ToListAsync(ct);
        if (cases.Count == 0)
        {
            return false;
        }

        // Nur was in den Meldungen steht, lässt sich schließen: ein durch eine Buchung erledigter Fall behält seinen Ersatztermin,
        // sonst ginge dieser an einen anderen Fall desselben Gastes über und dessen Warnung verschwände.
        if (cases.FirstOrDefault(c => c.DismissedAt is null) is not { } open || (await OpenAtAsync(open.LocationId, ct)).All(f => f.AppointmentId != appointmentId))
        {
            return true;
        }

        var userId = (await access.CurrentAsync(ct))?.UserId;
        var name = await db.Users.AsNoTracking().Where(u => u.Id == userId).Select(u => u.DisplayName).FirstOrDefaultAsync(ct) is { Length: > 0 } display ? display : "Unbekannt";
        var now = time.GetUtcNow();
        // Die Bedingung auf „offen“ lässt bei zwei Rechnern im selben Augenblick den ersten Vermerk stehen.
        await db.RestoreFailures.Where(f => f.Id == open.Id && f.DismissedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(f => f.DismissedAt, now).SetProperty(f => f.DismissedByUserId, userId).SetProperty(f => f.DismissedByName, name), ct);
        return true;
    }

    public async Task<List<FailedRestoreDto>> OpenAtAsync(Guid locationId, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        var cases = await (
                from failure in db.RestoreFailures.AsNoTracking()
                join appointment in db.Appointments.AsNoTracking() on failure.AppointmentId equals appointment.Id
                where failure.DismissedAt == null && appointment.LocationId == locationId && appointment.Status == AppointmentStatus.Cancelled && appointment.CancelledByBusiness
                    && appointment.Customer.DeletedAt == null
                    && db.ClosureNotices.Any(n => n.AppointmentId == appointment.Id && !n.IsCorrection
                        && (n.State == ClosureNoticeState.Sent || n.State == ClosureNoticeState.Queued && n.ScheduledFor <= now))
                orderby failure.FailedAt, appointment.Id
                select new OpenCase(appointment.CustomerId, appointment.TreatmentId,
                    new FailedRestoreDto(appointment.Id, appointment.Customer.InHouseName, appointment.Treatment.Name, appointment.Start, failure.FailedAt)))
            .ToListAsync(ct);
        if (cases.Count == 0)
        {
            return [];
        }

        var customers = cases.Select(c => c.CustomerId).Distinct().ToList();
        var caseIds = cases.Select(c => c.Failure.AppointmentId).ToList();
        var since = cases.Min(c => c.Failure.FailedAt);
        // Auch ein später wieder stornierter Ersatztermin zählt: der Fall ist mit der Buchung erledigt. Ausgenommen ist ein ohne Ersatz geschlossener, weiter vom
        // Betrieb stornierter Termin (T-180): er ist so wenig ein Ersatz wie ein offener Fall, sonst schlösse sein Schließen still den Fall, den er vorher offen ließ.
        var replacements = await db.Appointments.AsNoTracking()
            .Where(b => customers.Contains(b.CustomerId) && !caseIds.Contains(b.Id) && b.CreatedAt > since
                && !(b.Status == AppointmentStatus.Cancelled && b.CancelledByBusiness && db.RestoreFailures.Any(f => f.AppointmentId == b.Id && f.DismissedAt != null)))
            .OrderBy(b => b.CreatedAt).ThenBy(b => b.Id)
            .Select(b => new Replacement(b.CustomerId, b.TreatmentId, b.CreatedAt))
            .ToListAsync(ct);
        return ReplacementMatching.Unmatched(cases, replacements);
    }

    private const string UniqueViolation = "23505";
}

/// <summary>Ein offener Fall mit Gast und Behandlung, für die Zuordnung der Ersatztermine.</summary>
internal sealed record OpenCase(Guid CustomerId, Guid TreatmentId, FailedRestoreDto Failure);

/// <summary>Ein Termin, der als Ersatz in Frage kommt: Gast, Behandlung und wann er angelegt wurde.</summary>
internal sealed record Replacement(Guid CustomerId, Guid TreatmentId, DateTimeOffset CreatedAt);

/// <summary>
/// Ordnet jedem Ersatztermin genau einen Fall zu (T-156): derselbe Gast, dieselbe Behandlung, angelegt nach dem Scheitern; der älteste offene Fall zuerst.
/// So schließt ein einziger Ersatztermin nicht zwei Fälle desselben Gastes.
/// </summary>
internal static class ReplacementMatching
{
    public static List<FailedRestoreDto> Unmatched(IReadOnlyList<OpenCase> cases, IReadOnlyList<Replacement> replacements)
    {
        var open = cases.OrderBy(c => c.Failure.FailedAt).ToList();
        foreach (var replacement in replacements.OrderBy(r => r.CreatedAt))
        {
            var match = open.FindIndex(c => c.CustomerId == replacement.CustomerId && c.TreatmentId == replacement.TreatmentId && c.Failure.FailedAt < replacement.CreatedAt);
            if (match >= 0)
            {
                open.RemoveAt(match);
            }
        }

        return [.. open.Select(c => c.Failure)];
    }
}
