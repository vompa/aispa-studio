using AispaStudio.Api.Data;
using AispaStudio.Api.MailIntake;
using AispaStudio.Api.Scheduling;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace AispaStudio.Api.Pos;

/// <summary>
/// Aussteller fremder Gutscheine, gilt für alle Standorte (ADR 0133). Stillgelegt statt gelöscht, weil spätere Zahlungen auf ihn verweisen. Die Kassa nimmt fremde Gutscheine noch nicht an.
/// </summary>
public sealed class ThirdPartyVoucherIssuer
{
    public const int NameMaxLength = 120;
    public const int ReceptionNoteMaxLength = 300;

    /// <summary>Name des festen Eintrags, den jedes Spa hat.</summary>
    public const string OtherName = "Sonstiger Aussteller";

    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required string Name
    {
        get;
        set
        {
            field = value;
            NormalizedName = Normalize(value);
        }
    }

    /// <summary>Der Name zum Vergleichen und für den eindeutigen Index, wie bei <see cref="ChannelMapping.NormalizedName"/>.</summary>
    public string NormalizedName { get; private set; } = "";
    public string? ReceptionNote { get; set; }
    public bool NumberRequired { get; set; }
    public bool BalanceStaysWithIssuer { get; set; }
    public bool IsServiceVoucher { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsOther { get; init; }

    public static string Normalize(string name) => MailIntakeProcessor.Normalize(name);
}

internal interface IThirdPartyVoucherIssuerRepository
{
    /// <summary>Alle Aussteller, auch stillgelegte (ohne Tracking).</summary>
    Task<IReadOnlyList<ThirdPartyVoucherIssuer>> ListIncludingInactiveAsync(CancellationToken ct);

    /// <summary>Der Aussteller zum Ändern (verfolgt), oder <c>null</c>.</summary>
    Task<ThirdPartyVoucherIssuer?> FindAsync(Guid id, CancellationToken ct);

    void Add(ThirdPartyVoucherIssuer issuer);

    /// <summary><c>false</c>, wenn inzwischen ein anderer aktiver Aussteller denselben Namen hat.</summary>
    Task<bool> TrySaveChangesAsync(CancellationToken ct);
}

internal sealed class ThirdPartyVoucherIssuerRepository(AispaDbContext db) : IThirdPartyVoucherIssuerRepository
{
    public async Task<IReadOnlyList<ThirdPartyVoucherIssuer>> ListIncludingInactiveAsync(CancellationToken ct) =>
        await db.ThirdPartyVoucherIssuers.AsNoTracking().ToListAsync(ct);

    public Task<ThirdPartyVoucherIssuer?> FindAsync(Guid id, CancellationToken ct) => db.ThirdPartyVoucherIssuers.FirstOrDefaultAsync(i => i.Id == id, ct);

    public void Add(ThirdPartyVoucherIssuer issuer) => db.ThirdPartyVoucherIssuers.Add(issuer);

    public async Task<bool> TrySaveChangesAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return false;
        }
    }
}

/// <summary>Aussteller anlegen, ändern und stilllegen. Unter den aktiven ist der Name eindeutig, Groß- und Kleinschreibung zählen nicht.</summary>
internal sealed class ThirdPartyVoucherIssuers(IThirdPartyVoucherIssuerRepository issuers)
{
    private const string Taken = "Diesen Aussteller gibt es schon.";

    /// <summary>Nach Name; der feste Eintrag steht am Ende.</summary>
    public async Task<List<ThirdPartyVoucherIssuerDto>> ListAsync(CancellationToken ct) =>
        [.. (await issuers.ListIncludingInactiveAsync(ct)).OrderBy(i => i.IsOther).ThenBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(i => i.Id).Select(ToDto)];

    public async Task<(ThirdPartyVoucherIssuerDto? Issuer, Errors? Errors)> CreateAsync(ThirdPartyVoucherIssuerInput input, CancellationToken ct)
    {
        if (await ValidateAsync(input, null, ct) is { } errors)
        {
            return (null, errors);
        }

        var issuer = new ThirdPartyVoucherIssuer { Name = input.Name.Trim() };
        issuers.Add(issuer);
        return await SaveAsync(issuer, input, ct);
    }

    public async Task<(ThirdPartyVoucherIssuerDto? Issuer, Errors? Errors)> UpdateAsync(ThirdPartyVoucherIssuer issuer, ThirdPartyVoucherIssuerInput input, CancellationToken ct) =>
        await ValidateAsync(input, issuer, ct) is { } errors ? (null, errors) : await SaveAsync(issuer, input, ct);

    private async Task<(ThirdPartyVoucherIssuerDto? Issuer, Errors? Errors)> SaveAsync(ThirdPartyVoucherIssuer issuer, ThirdPartyVoucherIssuerInput input, CancellationToken ct)
    {
        issuer.Name = input.Name.Trim();
        issuer.ReceptionNote = string.IsNullOrWhiteSpace(input.ReceptionNote) ? null : input.ReceptionNote.Trim();
        issuer.NumberRequired = input.NumberRequired;
        issuer.BalanceStaysWithIssuer = input.BalanceStaysWithIssuer;
        issuer.IsServiceVoucher = input.IsServiceVoucher;
        issuer.IsActive = input.IsActive;
        if (await issuers.TrySaveChangesAsync(ct))
        {
            return (ToDto(issuer), null);
        }

        var errors = new Errors();
        errors.Add(nameof(input.Name), Taken);
        return (null, errors);
    }

    private async Task<Errors?> ValidateAsync(ThirdPartyVoucherIssuerInput input, ThirdPartyVoucherIssuer? known, CancellationToken ct)
    {
        var errors = new Errors();
        var name = input.Name?.Trim() ?? "";
        errors.Check(name.Length is > 0 and <= ThirdPartyVoucherIssuer.NameMaxLength, nameof(input.Name), $"Den Namen des Ausstellers eintragen, höchstens {ThirdPartyVoucherIssuer.NameMaxLength} Zeichen.");
        errors.Check((input.ReceptionNote?.Trim().Length ?? 0) <= ThirdPartyVoucherIssuer.ReceptionNoteMaxLength, nameof(input.ReceptionNote), $"Höchstens {ThirdPartyVoucherIssuer.ReceptionNoteMaxLength} Zeichen.");
        if (known is { IsOther: true })
        {
            errors.Check(name == known.Name, nameof(input.Name), "Dieser Eintrag lässt sich nicht umbenennen.");
        }
        else
        {
            // Der Name des festen Eintrags bleibt ihm vorbehalten, auch wenn er abgeschaltet ist.
            var others = await issuers.ListIncludingInactiveAsync(ct);
            errors.Check(!others.Any(i => i.Id != known?.Id && i.NormalizedName == ThirdPartyVoucherIssuer.Normalize(name) && (i.IsOther || (i.IsActive && input.IsActive))),
                nameof(input.Name), Taken);
        }

        return errors.Any ? errors : null;
    }

    private static ThirdPartyVoucherIssuerDto ToDto(ThirdPartyVoucherIssuer i) =>
        new(i.Id, i.Name, i.ReceptionNote, i.NumberRequired, i.BalanceStaysWithIssuer, i.IsServiceVoucher, i.IsActive, i.IsOther);
}

internal static class ThirdPartyVoucherIssuerModel
{
    public static void Configure(ModelBuilder builder) =>
        builder.Entity<ThirdPartyVoucherIssuer>(e =>
        {
            e.Property(i => i.Id).ValueGeneratedNever();
            e.Property(i => i.Name).HasMaxLength(ThirdPartyVoucherIssuer.NameMaxLength);
            e.Property(i => i.NormalizedName).HasMaxLength(ThirdPartyVoucherIssuer.NameMaxLength);
            e.Property(i => i.ReceptionNote).HasMaxLength(ThirdPartyVoucherIssuer.ReceptionNoteMaxLength);
        });
}
