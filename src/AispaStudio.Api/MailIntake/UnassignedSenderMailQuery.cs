using AispaStudio.Api.Data;
using AispaStudio.Api.Scheduling;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.MailIntake;

/// <summary>Nachrichten ohne zugeordneten Gast, die trotzdem zu einem Gast gehören (ADR 0132).</summary>
internal interface IUnassignedSenderMailQuery
{
    /// <summary>
    /// Nachrichten ohne Gast, deren Absender eine Mailadresse (Haupt-, weitere oder Online-Konto) oder die Telefonnummer des Gastes ist.
    /// Eine Adresse oder Nummer, die auch ein anderer Gast trägt, zählt nicht.
    /// </summary>
    Task<List<Guid>> IdsFromSenderAsync(Customer customer, CancellationToken ct);
}

internal sealed class UnassignedSenderMailQuery(AispaDbContext db) : IUnassignedSenderMailQuery
{
    private sealed record OwnedAddress(Guid CustomerId, string Address);

    public async Task<List<Guid>> IdsFromSenderAsync(Customer customer, CancellationToken ct)
    {
        var country = await db.Tenants.AsNoTracking().Where(t => t.Id == db.CurrentTenantId).Select(t => t.Country).FirstOrDefaultAsync(ct);
        var others = await db.Customers.AsNoTracking().Where(c => c.Id != customer.Id && c.DeletedAt == null)
            .Select(c => new { c.Id, c.Email, c.Phone }).ToListAsync(ct);
        var addresses = await OwnAddressesAsync(customer, others.Select(o => o.Id).ToHashSet(), ct);
        addresses.ExceptWith(others.Where(o => !string.IsNullOrWhiteSpace(o.Email)).Select(o => CustomerEmail.Normalize(o.Email!)));
        var phone = PhoneNumbers.ToE164(customer.Phone, country);
        if (others.Any(o => PhoneNumbers.ToE164(o.Phone, country) == phone))
        {
            phone = "";
        }

        if (addresses.Count == 0 && phone.Length == 0)
        {
            return [];
        }

        // Schreibweisen von Nummern lassen sich in SQL nicht zuverlässig vereinheitlichen (wie CustomerMatcher): im Speicher vergleichen.
        var senders = await db.InboundMails.AsNoTracking().Where(m => m.CustomerId == null && m.From != "").Select(m => new { m.Id, m.From }).ToListAsync(ct);
        return [.. senders
            .Where(s => s.From.Contains('@', StringComparison.Ordinal)
                ? addresses.Contains(CustomerEmail.Normalize(s.From))
                : phone.Length > 0 && PhoneNumbers.ToE164(s.From, country) == phone)
            .Select(s => s.Id)];
    }

    /// <summary>Die Adressen des Gastes ohne die, die ein anderer Gast als weitere oder Konto-Adresse trägt.</summary>
    private async Task<HashSet<string>> OwnAddressesAsync(Customer customer, HashSet<Guid> otherCustomers, CancellationToken ct)
    {
        var extra = await db.CustomerEmails.AsNoTracking().Select(e => new OwnedAddress(e.CustomerId, e.NormalizedAddress)).ToListAsync(ct);
        // Die Konten liegen im Schema „online“ ohne Mandantenfilter: fremde Spas fallen über die Gast-Ids heraus.
        var accounts = await db.Database.SqlQuery<OwnedAddress>(
            $"""SELECT "CustomerId", lower("Email") AS "Address" FROM online."CustomerAccounts" WHERE "CustomerId" IS NOT NULL AND "Email" IS NOT NULL""").ToListAsync(ct);
        List<OwnedAddress> all = [.. extra, .. accounts];
        var own = all.Where(a => a.CustomerId == customer.Id).Select(a => CustomerEmail.Normalize(a.Address)).ToHashSet();
        if (!string.IsNullOrWhiteSpace(customer.Email))
        {
            own.Add(CustomerEmail.Normalize(customer.Email));
        }

        own.ExceptWith(all.Where(a => otherCustomers.Contains(a.CustomerId)).Select(a => CustomerEmail.Normalize(a.Address)));
        return own;
    }
}
