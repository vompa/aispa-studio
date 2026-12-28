using AispaStudio.Api.Data;
using AispaStudio.Api.System;
using AispaStudio.Api.Tenancy;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace AispaStudio.Api.MailIntake;

/// <summary>Was beim Speichern eines Postfachs schon ein anderes Postfach desselben Spas hat.</summary>
internal enum SpaMailboxConflict
{
    None,
    Name,
    Address,
}

/// <summary>Die Postfächer des aktuellen Spas.</summary>
internal interface ISpaMailboxRepository
{
    /// <summary>Alle Postfächer des Spas nach Bezeichnung, ohne Änderungsverfolgung.</summary>
    Task<List<SpaMailbox>> AllByNameAsync(CancellationToken ct);

    /// <summary>Ein Postfach zum Ändern; null, wenn das Spa keines mit dieser Id hat.</summary>
    Task<SpaMailbox?> FindAsync(Guid id, CancellationToken ct);

    Task<bool> IsNameTakenAsync(string name, Guid exceptId, CancellationToken ct);

    Task<bool> IsAddressTakenAsync(string address, Guid exceptId, CancellationToken ct);

    Task<bool> HasLocationAsync(Guid locationId, CancellationToken ct);

    /// <summary>Standort, den das Postfach vorgibt.</summary>
    Task<Guid?> LocationOfAsync(Guid mailboxId, CancellationToken ct);

    /// <summary>Neues oder mit <see cref="FindAsync"/> geladenes Postfach speichern.</summary>
    Task<SpaMailboxConflict> SaveAsync(SpaMailbox box, CancellationToken ct);

    /// <summary>Ergebnis eines Versands: ein Fehler zählt weiter, ohne Fehler beginnt die Zählung neu.</summary>
    Task SetSendErrorAsync(Guid id, string? error, CancellationToken ct);

    /// <summary>Nur den Abruf ein- oder ausschalten; false, wenn das Spa das Postfach nicht hat.</summary>
    Task<bool> SetEnabledAsync(Guid id, bool enabled, DateTimeOffset now, CancellationToken ct);

    /// <summary>Bis wohin der Abruf gelesen hat; gilt nur für den Stand <paramref name="updatedAt"/>, danach kann es ein anderer Ordner sein.</summary>
    Task SetReadThroughAsync(Guid id, DateTimeOffset updatedAt, DateTimeOffset? readThrough, CancellationToken ct);

    Task SetTestMailResultAsync(Guid id, Guid testId, DateTimeOffset? sentAt, string? error, CancellationToken ct);

    /// <summary>
    /// Vermerkt den Empfang und merkt sich den Server, den die Testmail nennt, wenn noch keiner gelernt ist und die Testmail höchstens
    /// eine Stunde unterwegs war. <c>Confirmed</c> ist false, wenn die Kennung nicht die der Testmail dieses Postfachs ist;
    /// <c>Learned</c> ist der eben gemerkte Server.
    /// </summary>
    Task<(bool Confirmed, string? Learned)> ConfirmTestMailAsync(Guid id, Guid testId, DateTimeOffset receivedAt, string? authServerId, CancellationToken ct);

    Task<string?> SpaNameAsync(CancellationToken ct);

    /// <summary>Ob der Abruf die Postfächer des Spas bedient: nicht gesperrt und Terminannahme in der Abo-Stufe.</summary>
    Task<bool> IsSpaPolledAsync(CancellationToken ct);

    Task<bool> DeleteAsync(Guid id, CancellationToken ct);
}

internal sealed class SpaMailboxRepository(AispaDbContext db, TenantContext tenants) : ISpaMailboxRepository
{
    private const string UniqueViolation = "23505";

    public Task<List<SpaMailbox>> AllByNameAsync(CancellationToken ct) =>
        db.SpaMailboxes.AsNoTracking().OrderBy(b => b.Name).ThenBy(b => b.Id).ToListAsync(ct);

    public Task<SpaMailbox?> FindAsync(Guid id, CancellationToken ct) => db.SpaMailboxes.FirstOrDefaultAsync(b => b.Id == id, ct);

    public Task<bool> IsNameTakenAsync(string name, Guid exceptId, CancellationToken ct)
    {
        var lower = name.ToLowerInvariant();
#pragma warning disable CA1304, CA1311, CA1862 // wird in SQL zu lower()
        return db.SpaMailboxes.AnyAsync(b => b.Id != exceptId && b.Name.ToLower() == lower, ct);
#pragma warning restore CA1304, CA1311, CA1862
    }

    public Task<bool> IsAddressTakenAsync(string address, Guid exceptId, CancellationToken ct) =>
        db.SpaMailboxes.AnyAsync(b => b.Id != exceptId && b.Address == address, ct);

    public Task<bool> HasLocationAsync(Guid locationId, CancellationToken ct) => db.Locations.AnyAsync(l => l.Id == locationId, ct);

    public Task<Guid?> LocationOfAsync(Guid mailboxId, CancellationToken ct) =>
        db.SpaMailboxes.Where(b => b.Id == mailboxId).Select(b => b.LocationId).FirstOrDefaultAsync(ct);

    public async Task<SpaMailboxConflict> SaveAsync(SpaMailbox box, CancellationToken ct)
    {
        if (db.Entry(box).State == EntityState.Detached)
        {
            db.SpaMailboxes.Add(box);
        }

        try
        {
            await db.SaveChangesAsync(ct);
            return SpaMailboxConflict.None;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: UniqueViolation } violation)
        {
            // Gleichzeitig von jemand anderem angelegt; der Name des Index nennt die Spalte.
            db.ChangeTracker.Clear();
            return violation.ConstraintName?.EndsWith(nameof(SpaMailbox.Name), StringComparison.Ordinal) == true
                ? SpaMailboxConflict.Name
                : SpaMailboxConflict.Address;
        }
    }

    public Task SetSendErrorAsync(Guid id, string? error, CancellationToken ct) =>
        db.SpaMailboxes.Where(b => b.Id == id).ExecuteUpdateAsync(u => u.SetProperty(b => b.LastSendError, error)
            .SetProperty(b => b.SendFailures, b => error == null ? 0 : b.SendFailures + 1), ct);

    public async Task<bool> SetEnabledAsync(Guid id, bool enabled, DateTimeOffset now, CancellationToken ct) =>
        await db.SpaMailboxes.Where(b => b.Id == id).ExecuteUpdateAsync(u => u
            .SetProperty(b => b.EnabledAt, b => enabled && !b.Enabled ? now : b.EnabledAt)
            .SetProperty(b => b.Enabled, enabled), ct) > 0;

    public Task SetReadThroughAsync(Guid id, DateTimeOffset updatedAt, DateTimeOffset? readThrough, CancellationToken ct) =>
        db.SpaMailboxes.Where(b => b.Id == id && b.UpdatedAt == updatedAt)
            .ExecuteUpdateAsync(u => u.SetProperty(b => b.ReadThrough, readThrough), ct);

    public Task SetTestMailResultAsync(Guid id, Guid testId, DateTimeOffset? sentAt, string? error, CancellationToken ct) =>
        db.SpaMailboxes.Where(b => b.Id == id && b.TestMailId == testId)
            .ExecuteUpdateAsync(u => u.SetProperty(b => b.TestMailSentAt, sentAt).SetProperty(b => b.TestMailError, error), ct);

    public async Task<(bool Confirmed, string? Learned)> ConfirmTestMailAsync(
        Guid id, Guid testId, DateTimeOffset receivedAt, string? authServerId, CancellationToken ct)
    {
        var test = db.SpaMailboxes.Where(b => b.Id == id && b.TestMailId == testId);
        if (await test.ExecuteUpdateAsync(u => u.SetProperty(b => b.TestMailReceivedAt, b => b.TestMailReceivedAt ?? receivedAt), ct) == 0)
        {
            return (false, null);
        }

        if (authServerId is null)
        {
            return (true, null);
        }

        // Ohne Sendezeit ist der Versand noch nicht vermerkt: die Mail war schneller als die Queue.
        var since = receivedAt.AddHours(-1);
        // Mit neuem UpdatedAt baut der Abruf die Verbindung neu auf und kennt dann den Server.
        var learned = await test
            .Where(b => b.AuthServerId == null && (b.TestMailSentAt == null ? b.TestMailError == null : b.TestMailSentAt > since))
            .ExecuteUpdateAsync(u => u.SetProperty(b => b.AuthServerId, authServerId).SetProperty(b => b.UpdatedAt, receivedAt), ct);
        return (true, learned > 0 ? authServerId : null);
    }

    public Task<string?> SpaNameAsync(CancellationToken ct) =>
        db.Tenants.Where(t => t.Id == tenants.TenantId).Select(t => (string?)t.Name).FirstOrDefaultAsync(ct);

    public Task<bool> IsSpaPolledAsync(CancellationToken ct)
    {
        var plans = Plans.With(AppModule.BookingIntake);
        return db.Tenants.AnyAsync(t => t.Id == tenants.TenantId && t.LockedAt == null && plans.Contains(t.Plan), ct);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct) =>
        await db.SpaMailboxes.Where(b => b.Id == id).ExecuteDeleteAsync(ct) > 0;
}
