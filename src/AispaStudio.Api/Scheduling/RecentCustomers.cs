using AispaStudio.Api.Data;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Scheduling;

/// <summary>Eine zuletzt geöffnete Kundenkarte eines Benutzers; je Benutzer und Gast gibt es eine Zeile.</summary>
public sealed class RecentCustomer
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public required string UserId { get; init; }

    public required Guid CustomerId { get; init; }

    public DateTimeOffset OpenedAt { get; set; }
}

internal static class RecentCustomerModel
{
    public const int UserIdLength = 450;

    public static void Configure(ModelBuilder builder) =>
        builder.Entity<RecentCustomer>(e =>
        {
            e.Property(r => r.Id).ValueGeneratedNever();
            e.Property(r => r.UserId).HasMaxLength(UserIdLength);
            e.HasIndex(r => new { r.UserId, r.CustomerId }).IsUnique();
            e.HasIndex(r => new { r.UserId, r.OpenedAt });
        });
}

/// <summary>Die zuletzt geöffneten Kundenkarten je Benutzer, für die leere Suche der Kundenliste.</summary>
internal interface IRecentCustomers
{
    /// <summary>Merkt, dass <paramref name="userId"/> die Karte des Gastes geöffnet hat; false, wenn es den Gast nicht (mehr) gibt.</summary>
    Task<bool> NoteOpenedAsync(string userId, Guid customerId, CancellationToken ct);

    /// <summary>Die letzten Gäste des Benutzers, der zuletzt geöffnete zuerst; anonymisierte fehlen.</summary>
    Task<IReadOnlyList<CustomerDto>> LatestAsync(string userId, int take, CancellationToken ct);
}

internal sealed class RecentCustomers(AispaDbContext db, TimeProvider time) : IRecentCustomers
{
    /// <summary>So viele Karten merkt sich der Server je Benutzer; ältere fallen weg.</summary>
    internal const int Kept = 20;

    public async Task<bool> NoteOpenedAsync(string userId, Guid customerId, CancellationToken ct)
    {
        if (!await db.Customers.AnyAsync(c => c.Id == customerId && c.DeletedAt == null, ct))
        {
            return false;
        }

        var now = time.GetUtcNow();
        if (await db.RecentCustomers.FirstOrDefaultAsync(r => r.UserId == userId && r.CustomerId == customerId, ct) is { } known)
        {
            known.OpenedAt = now;
        }
        else
        {
            db.RecentCustomers.Add(new RecentCustomer { UserId = userId, CustomerId = customerId, OpenedAt = now });
        }

        await db.SaveChangesAsync(ct);
        var old = await db.RecentCustomers.Where(r => r.UserId == userId).OrderByDescending(r => r.OpenedAt).Skip(Kept).ToListAsync(ct);
        if (old.Count > 0)
        {
            db.RecentCustomers.RemoveRange(old);
            await db.SaveChangesAsync(ct);
        }

        return true;
    }

    public async Task<IReadOnlyList<CustomerDto>> LatestAsync(string userId, int take, CancellationToken ct)
    {
        var latest = await (
            from recent in db.RecentCustomers.AsNoTracking()
            join customer in db.Customers.AsNoTracking() on recent.CustomerId equals customer.Id
            where recent.UserId == userId && customer.DeletedAt == null
            orderby recent.OpenedAt descending
            select customer).Take(take).ToListAsync(ct);
        return [.. latest.Select(CustomerEndpoints.ToDto)];
    }
}
