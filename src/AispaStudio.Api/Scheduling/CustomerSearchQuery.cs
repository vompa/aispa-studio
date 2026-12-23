using AispaStudio.Api.Data;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Scheduling;

/// <summary>Die Kundensuche der Rezeption in der Reihenfolge der Relevanz, nicht im Alphabet.</summary>
internal interface ICustomerSearchQuery
{
    /// <summary>
    /// Gäste, die zum Suchtext passen (<see cref="CustomerEndpoints.Search"/>), eine Seite ab <paramref name="skip"/>. Reihenfolge: erstens der Nachname beginnt mit
    /// einem Suchwort, zweitens Telefon (ohne Formatzeichen) oder E-Mail passen genau, drittens Teiltreffer; innerhalb eines Rangs der zuletzt besuchte Gast zuerst,
    /// dann Nachname und Vorname. Ohne Suchtext gibt es nur die Reihenfolge nach letztem Besuch.
    /// </summary>
    Task<CustomerSearchPage> SearchAsync(string? search, int skip, int take, CancellationToken ct);

    /// <summary>Alle Kunden des Unternehmens, ohne die anonymisierten.</summary>
    Task<int> CountAllAsync(CancellationToken ct);

    /// <summary>
    /// Die Gäste aus <paramref name="customerIds"/>, die zum Suchtext passen (<see cref="CustomerEndpoints.Search"/>). Der Kalender fragt so nach den Gästen des
    /// angezeigten Tages, ohne dass die Seitengröße der Suche einen von ihnen abschneidet.
    /// </summary>
    Task<List<Guid>> MatchingAmongAsync(string? search, IReadOnlyCollection<Guid> customerIds, CancellationToken ct);
}

internal sealed class CustomerSearchQuery(AispaDbContext db, TimeProvider time) : ICustomerSearchQuery
{
    /// <summary>Höchstzahl der Suchwörter, die den Rang bestimmen; weitere filtern nur.</summary>
    private const int RankedTerms = 3;

    /// <summary>Eine Nummer gilt erst ab so vielen Ziffern als genauer Treffer („12“ ist keine Nummer).</summary>
    private const int MinimumPhoneDigits = 6;

    public async Task<CustomerSearchPage> SearchAsync(string? search, int skip, int take, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        var matching = CustomerEndpoints.Search(db.Customers.AsNoTracking().Where(c => c.DeletedAt == null), db, search);
        var terms = PersonNames.WithoutTitles(search).Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var prefixes = terms.Length == 0
            ? [""]
            : terms.Take(RankedTerms).SelectMany(CustomerEndpoints.SpellingVariants).Select(term => $"{Escaped(term)}%").ToArray();
        var exacts = Padded(terms, Escaped);
        var phoneEnding = PhoneEnding(search);

        var ranked = matching.Select(c => new
        {
            Customer = c,
            Rank = prefixes.Any(p => EF.Functions.ILike(c.LastName, p)) ? 1
                : (c.Email != null && (EF.Functions.ILike(c.Email, exacts[0]) || EF.Functions.ILike(c.Email, exacts[1]) || EF.Functions.ILike(c.Email, exacts[2])))
                    || db.CustomerEmails.Any(e => e.CustomerId == c.Id
                        && (EF.Functions.ILike(e.Address, exacts[0]) || EF.Functions.ILike(e.Address, exacts[1]) || EF.Functions.ILike(e.Address, exacts[2])))
                    || (phoneEnding != null && c.Phone != null
                        && c.Phone.Replace(" ", "").Replace("-", "").Replace("/", "").Replace("(", "").Replace(")", "").Replace("+", "").EndsWith(phoneEnding)) ? 2
                : 3,
            LastVisit = db.Appointments.Where(a => a.CustomerId == c.Id && a.Start <= now
                    && (a.Status == AppointmentStatus.Completed || a.Status == AppointmentStatus.CheckedIn))
                .Max(a => (DateTimeOffset?)a.Start),
        });

        var total = await matching.CountAsync(ct);
        var rows = await ranked
            .OrderBy(r => r.Rank)
            .ThenByDescending(r => r.LastVisit != null ? 1 : 0)
            .ThenByDescending(r => r.LastVisit)
            .ThenBy(r => r.Customer.LastName)
            .ThenBy(r => r.Customer.FirstName)
            .ThenBy(r => r.Customer.Id)
            .Skip(skip)
            .Take(take)
            .ToListAsync(ct);
        return new CustomerSearchPage([.. rows.Select(r => CustomerEndpoints.ToDto(r.Customer) with { LastVisit = r.LastVisit })], total);
    }

    public Task<int> CountAllAsync(CancellationToken ct) => db.Customers.AsNoTracking().CountAsync(c => c.DeletedAt == null, ct);

    public Task<List<Guid>> MatchingAmongAsync(string? search, IReadOnlyCollection<Guid> customerIds, CancellationToken ct) =>
        CustomerEndpoints.Search(db.Customers.AsNoTracking().Where(c => c.DeletedAt == null && customerIds.Contains(c.Id)), db, search)
            .Select(c => c.Id)
            .ToListAsync(ct);

    private static string Escaped(string term) =>
        term.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("%", "\\%", StringComparison.Ordinal).Replace("_", "\\_", StringComparison.Ordinal);

    /// <summary>
    /// Genau <see cref="RankedTerms"/> Muster; fehlende wiederholen das erste (doppelt gezählt schadet nicht). Ohne Suchwort stehen Muster da, die nur ein leeres Feld träfen:
    /// alle Gäste bekommen dann Rang 1 und die Reihenfolge entscheidet allein der letzte Besuch.
    /// </summary>
    private static string[] Padded(string[] terms, Func<string, string> pattern) =>
        [.. Enumerable.Range(0, RankedTerms).Select(i => terms.Length == 0 ? "" : pattern(i < terms.Length ? terms[i] : terms[0]))];

    /// <summary>
    /// Die Ziffern des Suchtexts ohne führende Nullen („0664 1234567“ und „+43 664 1234567“ enden beide auf „6641234567“), wenn es genug sind und der Text sonst
    /// nur Formatzeichen enthält; sonst null.
    /// </summary>
    private static string? PhoneEnding(string? search)
    {
        var text = search?.Trim() ?? "";
        if (text.Length == 0 || text.Any(ch => !char.IsAsciiDigit(ch) && ch is not (' ' or '-' or '/' or '(' or ')' or '+')))
        {
            return null;
        }

        var digits = new string([.. text.Where(char.IsAsciiDigit)]);
        if (digits.StartsWith("00", StringComparison.Ordinal))
        {
            digits = digits[2..];
        }
        else if (!text.StartsWith('+'))
        {
            digits = digits.TrimStart('0');
        }

        return digits.Length >= MinimumPhoneDigits ? digits : null;
    }
}
