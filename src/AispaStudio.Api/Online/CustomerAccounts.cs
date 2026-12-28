using System.Security.Cryptography;
using System.Text;
using AispaStudio.Api.Data;
using AispaStudio.Api.Scheduling;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Online;

/// <summary>Kundenkonten anlegen, finden und mit dem gemeinsamen Kundenstamm verknüpfen.</summary>
internal sealed class CustomerAccounts(
    UserManager<CustomerAccount> users,
    OnlineDbContext online,
    AispaDbContext db,
    TimeProvider time)
{
    public static bool IsValidEmail(string? email) => EmailAddresses.IsValid(email);

    /// <summary>
    /// Schreibt über Identity. Lehnt Identity ab, weil gleichzeitig gespeichert wurde, folgt ein zweiter Versuch mit dem frischen Stand.
    /// </summary>
    /// <returns>Das gespeicherte Konto, sonst <c>null</c>.</returns>
    public async Task<CustomerAccount?> WriteAsync(CustomerAccount account, Func<CustomerAccount, Task<IdentityResult>> write)
    {
        for (var attempt = 0; attempt < 2; attempt++)
        {
            if ((await write(account)).Succeeded)
            {
                return account;
            }

            var id = account.Id.ToString();
            online.ChangeTracker.Clear();
            if (await users.FindByIdAsync(id) is not { } fresh)
            {
                return null;
            }

            account = fresh;
        }

        return null;
    }

    /// <summary>
    /// Hängt die Kundenkartei ans Konto, ohne dessen übrige Spalten anzufassen. Der neue <c>ConcurrencyStamp</c> sorgt dafür, dass ein
    /// gleichzeitiges Speichern über Identity die Verbindung nicht mit seinem alten Stand überschreibt.
    /// </summary>
    /// <returns>Die Kartei, die jetzt am Konto hängt: Hat ein anderer Weg seit dem Laden eine gesetzt, bleibt sie.</returns>
    public async Task<Guid> LinkCustomerAsync(CustomerAccount account, Guid customerId, CancellationToken ct)
    {
        var stamp = Guid.NewGuid().ToString();
        // Ersetzt wird nur, was der Aufrufer gesehen hat: nichts oder eine Kartei, die es nicht mehr gibt.
        var seen = account.CustomerId;
        var linked = await online.Users.Where(u => u.Id == account.Id && u.CustomerId == seen).ExecuteUpdateAsync(
            s => s.SetProperty(u => u.CustomerId, customerId).SetProperty(u => u.ConcurrencyStamp, stamp), ct);
        var entry = online.Entry(account);
        if (entry.State != EntityState.Detached)
        {
            await entry.ReloadAsync(ct);
        }
        else if (linked > 0)
        {
            account.CustomerId = customerId;
            account.ConcurrencyStamp = stamp;
        }
        else
        {
            account.CustomerId = await online.Users.Where(u => u.Id == account.Id).Select(u => u.CustomerId).SingleAsync(ct);
        }

        return account.CustomerId ?? customerId;
    }

    /// <summary>Verknüpft; <c>false</c>, wenn die Kennung an einem anderen Konto hängt.</summary>
    public async Task<bool> AddLoginAsync(CustomerAccount account, string provider, string key)
    {
        try
        {
            if (await WriteAsync(account, a => users.AddLoginAsync(a, new UserLoginInfo(provider, key, provider))) is not null)
            {
                return true;
            }
        }
        catch (DbUpdateException)
        {
            // Gleichzeitig verknüpft: Unten entscheidet, an wem die Kennung jetzt hängt.
        }

        // Ein zweites Gerät kann dieselbe Kennung schon mit demselben Konto verknüpft haben. Ohne Tracking: Sonst antwortete die
        // gescheiterte eigene Verknüpfung statt der Zeile in der Datenbank.
        return await online.UserLogins.AsNoTracking()
            .AnyAsync(l => l.LoginProvider == provider && l.ProviderKey == key && l.UserId == account.Id);
    }

    public string Normalize(string email) => users.NormalizeEmail(email.Trim());

    /// <summary>Apples Weiterleitungsadresse („E-Mail-Adresse verbergen“).</summary>
    /// <remarks>Apple vergibt auch Adressen auf <c>@icloud.com</c>; die lassen sich an der Adresse nicht von eigenen unterscheiden.</remarks>
    public static bool IsHiddenByApple(string? email) =>
        email?.Trim() is { } address
        && (address.EndsWith("@privaterelay.appleid.com", StringComparison.OrdinalIgnoreCase)
            || address.EndsWith("@private.icloud.com", StringComparison.OrdinalIgnoreCase));

    /// <summary>Ohne Kundenkartei und mit verborgener Adresse fragt die Seite freiwillig nach der eigenen Adresse.</summary>
    public static bool NeedsContactAddress(CustomerAccount? account) => account is { CustomerId: null } && IsHiddenByApple(account.Email);

    /// <summary>
    /// Der eine Vergleich für Adressen: Groß- und Kleinschreibung zählt nicht, sonst jedes Zeichen. Identity setzt beim Normalisieren
    /// auch verschiedene Zeichen gleich (ſ und S); deshalb wird ein Fund zusätzlich so verglichen.
    /// </summary>
    private static bool SameAddress(string? one, string other) =>
        string.Equals(one?.Trim().ToLowerInvariant(), other.Trim().ToLowerInvariant(), StringComparison.Ordinal);

    /// <summary>
    /// Konto zu einer bestätigten E-Mail-Adresse (Code); legt es beim ersten Mal an. <c>null</c>, wenn unter demselben Schlüssel
    /// schon ein Konto mit einer anderen Adresse steht.
    /// </summary>
    public async Task<CustomerAccount?> FindOrCreateAsync(string email, CancellationToken ct)
    {
        email = email.Trim();
        var account = await users.FindByEmailAsync(email);
        if (account is null)
        {
            account = new CustomerAccount { UserName = UserNameFor(email), Email = email, EmailConfirmed = true, CreatedAt = time.GetUtcNow() };
            var created = await users.CreateAsync(account);
            if (!created.Succeeded)
            {
                // Gleichzeitige erste Anmeldung mit derselben Adresse: das andere Konto verwenden.
                account = await users.FindByEmailAsync(email)
                    ?? throw new InvalidOperationException(string.Join(" ", created.Errors.Select(e => e.Description)));
            }
        }

        if (!SameAddress(account.Email, email))
        {
            return null;
        }

        if (!account.EmailConfirmed)
        {
            if (await WriteAsync(account, a =>
                {
                    a.EmailConfirmed = true;
                    return users.UpdateAsync(a);
                }) is not { } confirmed)
            {
                return null;
            }

            account = confirmed;
        }

        await LinkExistingCustomerAsync(account, ct);
        return account;
    }

    /// <summary>
    /// Die bestätigte eigene Adresse ersetzt Apples verborgene, solange am Konto keine Kundenkartei hängt. Gibt es zur neuen Adresse
    /// schon ein Konto, bleibt alles, wie es ist. Liefert das geänderte Konto oder <c>null</c>.
    /// </summary>
    public async Task<CustomerAccount?> UseContactAddressAsync(CustomerAccount account, string email, CancellationToken ct)
    {
        email = email.Trim();
        if (await users.FindByEmailAsync(email) is { } existing && existing.Id != account.Id)
        {
            return null;
        }

        CustomerAccount? changed;
        try
        {
            changed = await WriteAsync(account, a =>
            {
                if (!NeedsContactAddress(a))
                {
                    return Task.FromResult(IdentityResult.Failed());
                }

                a.Email = email;
                a.UserName = UserNameFor(email);
                a.EmailConfirmed = true;
                // Im selben Schreiben: Die anderen Sitzungen enden mit dem Wechsel.
                a.SecurityStamp = Guid.NewGuid().ToString();
                return users.UpdateAsync(a);
            });
        }
        catch (DbUpdateException)
        {
            // Gleichzeitig ist ein Konto zu dieser Adresse entstanden.
            return null;
        }

        if (changed is not null)
        {
            await LinkExistingCustomerAsync(changed, ct);
        }

        return changed;
    }

    /// <summary>
    /// Der Benutzername muss nur eindeutig sein (er verhindert zwei Konten bei gleichzeitiger erster Anmeldung) und erlaubt weniger
    /// Zeichen als eine Adresse; deshalb ein Hash der normalisierten Adresse.
    /// </summary>
    private string UserNameFor(string email) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Normalize(email))));

    /// <summary>
    /// Die gespeicherte Schreibweise zur eingetippten Adresse: die des Kontos, sonst die der Kundenkartei, sonst die Eingabe. Manche
    /// Zeichen gelten beim Vergleich als gleich; der Code geht deshalb nie an die Eingabe, wenn es schon eine Adresse gibt.
    /// </summary>
    public async Task<string> StoredAddressAsync(string email, CancellationToken ct)
    {
        email = email.Trim();
        return (await users.FindByEmailAsync(email))?.Email
            ?? (await FindCustomerByEmailAsync(email, ct) is { } id
                ? await db.Customers.AsNoTracking().Where(c => c.Id == id).Select(c => c.Email).FirstAsync(ct)
                : null)
            ?? email;
    }

    /// <summary>
    /// Verknüpft das Konto mit dem Kunden, den die Rezeption unter dieser E-Mail-Adresse schon angelegt hat (der älteste, falls
    /// es mehrere gibt). Die Adresse ist bestätigt, deshalb darf das Konto dessen Termine sehen.
    /// </summary>
    public async Task LinkExistingCustomerAsync(CustomerAccount account, CancellationToken ct)
    {
        if (account.CustomerId is not null || account.Email is null)
        {
            return;
        }

        var customerId = await FindCustomerByEmailAsync(account.Email, ct);
        if (customerId is not null)
        {
            await LinkCustomerAsync(account, customerId.Value, ct);
        }
    }

    public async Task<Guid?> FindCustomerByEmailAsync(string email, CancellationToken ct)
    {
        var lower = email.Trim().ToLowerInvariant();
#pragma warning disable CA1304, CA1311, CA1862 // Wird zu lower() in der Datenbank.
        return await db.Customers.AsNoTracking()
            .Where(c => c.DeletedAt == null && c.Email != null && c.Email.ToLower() == lower)
            .OrderBy(c => c.CreatedAt)
            .Select(c => (Guid?)c.Id)
            .FirstOrDefaultAsync(ct);
#pragma warning restore CA1304, CA1311, CA1862
    }

    /// <summary>Legt einen Kunden im gemeinsamen Kundenstamm an (erste Online-Buchung, Profil).</summary>
    public async Task<Customer> CreateCustomerAsync(string firstName, string lastName, string email, string? phone, CancellationToken ct)
    {
        var customer = new Customer
        {
            FirstName = firstName.Trim(),
            LastName = lastName.Trim(),
            Email = email.Trim(),
            Phone = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim(),
            CreatedAt = time.GetUtcNow(),
        };
        db.Customers.Add(customer);
        await db.SaveChangesAsync(ct);
        return customer;
    }

    /// <summary>
    /// Kunde für eine Online-Buchung oder einen Wartelisten-Eintrag. Mit Konto: der verknüpfte Kunde, sonst wird er aus
    /// <paramref name="contact"/> angelegt und verknüpft. Gast: die bestehende Kundenkartei mit dieser Adresse, damit die
    /// Rezeption eine Kundin nicht doppelt führt; der Gast sieht von dieser Kartei nichts.
    /// </summary>
    public async Task<(Guid CustomerId, string Email)> ResolveCustomerAsync(CustomerAccount? account, OnlineContact? contact, CancellationToken ct)
    {
        if (account is not null)
        {
            if (account.CustomerId is { } linked)
            {
                return (linked, account.Email!);
            }

            var address = account.Email!;
            var created = (await CreateCustomerAsync(contact!.FirstName, contact.LastName, address, contact.Phone, ct)).Id;
            return (await LinkCustomerAsync(account, created, ct), address);
        }

        var email = contact!.Email.Trim();
        var customerId = await FindCustomerByEmailAsync(email, ct)
            ?? (await CreateCustomerAsync(contact.FirstName, contact.LastName, email, contact.Phone, ct)).Id;
        return (customerId, email);
    }

    public async Task<CustomerSession?> SessionAsync(Guid accountId, CancellationToken ct)
    {
        var account = await online.Users.AsNoTracking().FirstOrDefaultAsync(a => a.Id == accountId, ct);
        if (account is null)
        {
            return null;
        }

        var customer = account.CustomerId is { } id
            ? await db.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id && c.DeletedAt == null, ct)
            : null;
        var passkeys = await online.UserPasskeys.CountAsync(p => p.UserId == accountId, ct);
        return new CustomerSession(account.Email ?? "", customer?.FirstName, customer?.LastName, customer?.Phone, customer is not null, passkeys,
            customer is null && NeedsContactAddress(account));
    }

    public static void ValidateContact(Errors errors, OnlineContact? contact, bool requireEmail)
    {
        if (contact is null)
        {
            errors.Add(nameof(OnlineBookingRequest.Contact), "Bitte Name und E-Mail-Adresse angeben.");
            return;
        }

        errors.Require("contact.firstName", contact.FirstName);
        errors.Require("contact.lastName", contact.LastName);
        errors.Check((contact.FirstName?.Length ?? 0) <= 100 && (contact.LastName?.Length ?? 0) <= 100, "contact.lastName", "Höchstens 100 Zeichen.");
        if (requireEmail)
        {
            errors.Check(IsValidEmail(contact.Email), "contact.email", "Keine gültige E-Mail-Adresse.");
        }

        errors.Check((contact.Phone?.Length ?? 0) <= 40, "contact.phone", "Höchstens 40 Zeichen.");
    }
}
