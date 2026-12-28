using System.Text.RegularExpressions;
using AispaStudio.Api.Access;
using AispaStudio.Api.Data;
using AispaStudio.Api.Scheduling;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.MailIntake;

/// <summary>
/// Absender-Regel eines Spas (ADR 0062): welche Absender Buchungsplattformen sind und was mit ihren Mails geschieht.
/// <see cref="Pattern"/> ist klein geschrieben: eine genaue Mailadresse (mit „@“), eine Domain, die auch für Unterdomains gilt, oder ein
/// Muster mit <c>*</c>: vor dem „@“ beliebig viele Zeichen, in der Domain nur innerhalb eines Teils zwischen Punkten.
/// </summary>
public sealed class SenderRule
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required string Pattern { get; set; }
    public SenderPlatform Platform { get; set; }
    public SenderHandling Handling { get; set; }
    public bool Active { get; set; } = true;
    public string? Note { get; set; }
    public DateTimeOffset CreatedAt { get; init; }
}

/// <summary>Muster, Abgleich mit dem Absender und die vorbelegten Regeln.</summary>
internal static partial class SenderRules
{
    /// <summary>Domains, die jedes Spa anfangs für Treatwell eingetragen hat (die Unterdomain <c>partner.treatwell.com</c> ist mit <c>treatwell.com</c> gemeint).</summary>
    public static readonly string[] DefaultTreatwellDomains = ["treatwell.de", "treatwell.at", "treatwell.ch", "treatwell.com", "treatwell.co.uk"];

    private static readonly string[] FreemailDomains =
    [
        "gmail.com", "googlemail.com", "aol.com", "icloud.com", "me.com", "mac.com", "msn.com", "proton.me", "protonmail.com", "mail.com",
        "web.de", "t-online.de", "freenet.de", "posteo.de", "mailbox.org", "a1.net", "aon.at", "chello.at", "bluewin.ch",
    ];

    /// <summary>Marken, die es mit vielen Länderendungen gibt (<c>hotmail.de</c>, <c>yahoo.co.uk</c>).</summary>
    private static readonly string[] FreemailBrands = ["hotmail", "outlook", "live", "yahoo", "gmx"];

    /// <summary>Zweite Ebenen, die vor einer Länderendung selbst zur Endung gehören (<c>co.at</c>, <c>com.au</c>).</summary>
    private static readonly string[] SecondLevels = ["co", "com", "or", "ac", "gv", "gov", "org", "net", "edu"];

    /// <summary>Höchstens so viele <c>*</c> in einem Muster.</summary>
    private const int MaxWildcards = 4;

    /// <summary>So viele Buchstaben oder Ziffern muss ein Muster mit <c>*</c> vor dem „@“ oder in der Domain (ohne Endung) festlegen.</summary>
    private const int MinFixed = 3;

    /// <summary>Genaue Adresse, Domain oder Muster in einheitlicher Schreibweise; <c>null</c>, wenn es keines davon ist oder fast alles trifft.</summary>
    public static string? NormalizePattern(string? input)
    {
        var text = input?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        text = text.TrimStart('@');
        if (!text.Contains('@', StringComparison.Ordinal) && text.StartsWith("*.", StringComparison.Ordinal))
        {
            text = text[2..];
        }

        if (text.Contains('*', StringComparison.Ordinal))
        {
            return IsNarrowWildcard(text) ? text : null;
        }

        return text.Contains('@', StringComparison.Ordinal)
            ? AddressPattern().IsMatch(text) ? text : null
            : DomainPattern().IsMatch(text) && !IsOnlyEnding(text) ? text : null;
    }

    /// <summary>Ob hinter dem „@“ (bzw. im Domain-Muster) ein <c>*</c> steht.</summary>
    /// <param name="pattern">Ergebnis von <see cref="NormalizePattern"/>.</param>
    public static bool HasDomainWildcard(string pattern) => pattern.IndexOf('*', pattern.IndexOf('@', StringComparison.Ordinal) + 1) >= 0;

    /// <summary>
    /// Bei einem Freemail-Anbieter kann jeder eine Adresse anlegen: dort gilt nur die genaue Adresse, weder ein Muster noch die Domain.
    /// </summary>
    /// <param name="pattern">Ergebnis von <see cref="NormalizePattern"/>.</param>
    public static string? FreemailError(string pattern)
    {
        var split = pattern.IndexOf('@', StringComparison.Ordinal);
        var domainPart = pattern[(split + 1)..];
        var hit = pattern.Contains('*', StringComparison.Ordinal)
            ? FreemailCandidates(domainPart).FirstOrDefault(domain => MatchesDomain(domainPart, domain, subdomains: split < 0))
            : split < 0 && IsFreemail(pattern) ? pattern : null;
        return hit is null ? null : $"Für Adressen bei {hit} bitte die genaue Adresse eintragen.";
    }

    private static bool IsFreemail(string domain)
    {
        var labels = domain.Split('.');
        return FreemailDomains.Contains(domain) || (FreemailBrands.Contains(labels[0])
            && (labels.Length == 2 || (labels.Length == 3 && SecondLevels.Contains(labels[1]))));
    }

    // Die festen Anbieter und jede Marke mit „.com“ und mit der Endung des Musters, damit auch „*@hot*.fr“ auffällt.
    private static IEnumerable<string> FreemailCandidates(string domainPattern)
    {
        var labels = domainPattern.Split('.');
        List<string> endings = ["com", labels[^1]];
        if (labels.Length > 2 && SecondLevels.Contains(labels[^2]))
        {
            endings.Add($"{labels[^2]}.{labels[^1]}");
        }

        return FreemailDomains.Concat(FreemailBrands.SelectMany(brand => endings.Select(ending => $"{brand}.{ending}")));
    }

    /// <summary>Ob der feste Teil nur eine Endung ist (<c>*.eu</c>, <c>com.au</c>, <c>com.*</c>): das träfe fremde Domains aller Art.</summary>
    private static bool IsOnlyEnding(string domain)
    {
        var labels = domain.Split('.');
        var end = labels.Length - 1;
        if (end > 0 && (labels[^1].Length == 2 || labels[^1] == "*") && SecondLevels.Contains(labels[end - 1]))
        {
            end--;
        }

        return !labels.Take(end).Any(label => label.Any(char.IsAsciiLetterOrDigit));
    }

    /// <summary>Die Mailadresse aus einem Absender wie <c>Treatwell &lt;bookings@partner.treatwell.com&gt;</c>, klein geschrieben.</summary>
    public static string AddressOf(string from)
    {
        var open = from.LastIndexOf('<');
        var close = from.LastIndexOf('>');
        var address = open >= 0 && close > open ? from[(open + 1)..close] : from;
        return address.Trim().ToLowerInvariant();
    }

    /// <summary>
    /// Wie genau das Muster auf den Absender passt: 0 = gar nicht, sonst größer bei genauerem Treffer. Die genaue Adresse steht vor allem;
    /// sonst zählen die festen Zeichen (bei einer Domain ihre Länge).
    /// </summary>
    public static int Specificity(string pattern, string from)
    {
        var address = AddressOf(from);
        var at = address.LastIndexOf('@');
        var domain = at < 0 ? "" : address[(at + 1)..];
        var wildcard = pattern.Contains('*', StringComparison.Ordinal);
        var split = pattern.IndexOf('@', StringComparison.Ordinal);
        if (split >= 0 && !wildcard)
        {
            return address == pattern ? int.MaxValue : 0;
        }

        // Lokaler Teil und Domain getrennt: ein „*“ reicht nie über das „@“.
        var matches = split >= 0
            ? at >= 0 && Glob(pattern.AsSpan(0, split), address.AsSpan(0, at)) && MatchesDomain(pattern[(split + 1)..], domain, subdomains: false)
            : wildcard
                ? MatchesDomain(pattern, domain, subdomains: true)
                : domain == pattern || domain.EndsWith($".{pattern}", StringComparison.Ordinal);
        return matches ? pattern.Count(c => c != '*') : 0;
    }

    /// <summary>Die genaueste aktive Regel, die zum Absender passt, bei Gleichstand die ältere; <c>null</c>, wenn keine passt.</summary>
    public static SenderRule? Best(IEnumerable<SenderRule> rules, string from) =>
        rules.Where(r => r.Active).Select(r => (Rule: r, Score: Specificity(r.Pattern, from))).Where(x => x.Score > 0)
            .OrderByDescending(x => x.Score).ThenBy(x => x.Rule.CreatedAt).ThenBy(x => x.Rule.Id).Select(x => x.Rule).FirstOrDefault();

    private static bool IsNarrowWildcard(string pattern)
    {
        if (!WildcardPattern().IsMatch(pattern) || pattern.Count(c => c == '*') > MaxWildcards)
        {
            return false;
        }

        var split = pattern.IndexOf('@', StringComparison.Ordinal);
        var labels = pattern[(split + 1)..].Split('.');
        // Ohne Punkt träfe das Muster nach der Regel „* nur innerhalb eines Teils“ keine echte Domain.
        if (labels.Length < 2 || IsOnlyEnding(pattern[(split + 1)..]))
        {
            return false;
        }

        // Die Endung zählt nicht: „*@*.com“ und „*@*com“ träfen fast alles.
        var domainFixed = labels.SkipLast(1).Sum(Fixed);
        return domainFixed >= MinFixed || (split > 0 && Fixed(pattern[..split]) >= MinFixed);

        static int Fixed(string part) => part.Count(char.IsAsciiLetterOrDigit);
    }

    /// <summary>
    /// Domain Teil für Teil: ein führendes <c>*.</c> steht für beliebige Unterdomains (mindestens eine), ein <c>*</c> als letzter Teil
    /// für eine Endung wie <c>de</c> oder <c>co.uk</c>, sonst reicht <c>*</c> nie über einen Punkt.
    /// </summary>
    private static bool MatchesDomain(string pattern, string domain, bool subdomains)
    {
        var expected = pattern.Split('.');
        var first = 0;
        if (expected.Length > 1 && expected[0] == "*")
        {
            (expected, first, subdomains) = (expected[1..], 1, true);
        }

        var labels = domain.Split('.');
        for (var start = first; start < labels.Length && (subdomains || start == 0); start++)
        {
            if (MatchesLabels(expected, labels.AsSpan(start)))
            {
                return true;
            }
        }

        return false;
    }

    private static bool MatchesLabels(string[] expected, ReadOnlySpan<string> labels)
    {
        var fixedCount = expected.Length;
        if (expected[^1] == "*")
        {
            fixedCount--;
            var ending = labels.Length - fixedCount;
            if (ending != 1 && !(ending == 2 && labels[^1].Length <= 3 && labels[^2].Length <= 3))
            {
                return false;
            }
        }
        else if (labels.Length != fixedCount)
        {
            return false;
        }

        for (var i = 0; i < fixedCount; i++)
        {
            if (!Glob(expected[i], labels[i]))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Vergleich mit <c>*</c> ohne reguläre Ausdrücke: geht höchstens bis zum letzten <c>*</c> zurück, also ohne exponentiellen Aufwand.</summary>
    private static bool Glob(ReadOnlySpan<char> pattern, ReadOnlySpan<char> text)
    {
        int p = 0, t = 0, star = -1, resume = 0;
        while (t < text.Length)
        {
            if (p < pattern.Length && pattern[p] == '*')
            {
                (star, resume) = (p++, t);
            }
            else if (p < pattern.Length && pattern[p] == text[t])
            {
                p++;
                t++;
            }
            else if (star >= 0)
            {
                (p, t) = (star + 1, ++resume);
            }
            else
            {
                return false;
            }
        }

        return pattern[p..].Trim('*').IsEmpty;
    }

    [GeneratedRegex(@"^[a-z0-9._%+\-]+@[a-z0-9\-]+(\.[a-z0-9\-]+)+$")]
    private static partial Regex AddressPattern();

    [GeneratedRegex(@"^[a-z0-9\-]+(\.[a-z0-9\-]+)+$")]
    private static partial Regex DomainPattern();

    [GeneratedRegex(@"^([a-z0-9._%+\-*]+@)?[a-z0-9\-*]+(\.[a-z0-9\-*]+)*$")]
    private static partial Regex WildcardPattern();
}

/// <summary>
/// Absender-Regeln des laufenden Spas. Beim ersten Zugriff legt der Dienst die Standardregeln für Treatwell an (jedes Spa, auch ältere
/// und per Demo oder Registrierung neu angelegte); danach gehören die Regeln dem Spa und werden nie wieder ergänzt oder überschrieben.
/// </summary>
internal sealed class SenderRuleStore(AispaDbContext db, TenantContext tenants, TimeProvider time)
{
    public async Task<List<SenderRule>> ListAsync(CancellationToken ct)
    {
        await EnsureDefaultsAsync(ct);
        return await db.SenderRules.AsNoTracking().OrderBy(r => r.Platform).ThenBy(r => r.Pattern).ToListAsync(ct);
    }

    public async Task<SenderRule?> FindAsync(string from, CancellationToken ct) => SenderRules.Best(await ListAsync(ct), from);

    private async Task EnsureDefaultsAsync(CancellationToken ct)
    {
        var tenantId = tenants.TenantId ?? throw new InvalidOperationException("Ohne Mandant gibt es keine Absender-Regeln.");
        if (await db.Tenants.AnyAsync(t => t.Id == tenantId && t.SenderRulesSeeded, ct))
        {
            return;
        }

        var now = time.GetUtcNow();
        foreach (var domain in SenderRules.DefaultTreatwellDomains)
        {
            // Unabhängig vom Change-Tracker und gegen gleichzeitige Aufrufe sicher: gibt es das Muster schon, passiert nichts.
            await db.Database.ExecuteSqlAsync($"""
                INSERT INTO aispa."SenderRules" ("Id","TenantId","Pattern","Platform","Handling","Active","Note","CreatedAt")
                VALUES ({Guid.CreateVersion7()}, {tenantId}, {domain}, {nameof(SenderPlatform.Treatwell)}, {nameof(SenderHandling.Automatic)},
                        TRUE, {"Voreingestellt"}, {now})
                ON CONFLICT ("TenantId","Pattern") DO NOTHING
                """, ct);
        }

        await db.Tenants.Where(t => t.Id == tenantId).ExecuteUpdateAsync(s => s.SetProperty(t => t.SenderRulesSeeded, true), ct);
    }
}

/// <summary>Absender-Regeln verwalten (Verwaltung › Postfach &amp; Nummern).</summary>
internal static class SenderRuleEndpoints
{
    public static IEndpointRouteBuilder MapSenderRuleEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/intake/sender-rules").WithTags("Terminannahme").RequirePermission(AccessRight.ManageOrganization);

        group.MapGet("/", async (SenderRuleStore store, CancellationToken ct) => (await store.ListAsync(ct)).Select(ToDto).ToList())
            .WithName("ListSenderRules")
            .WithSummary("Absender-Regeln des Spas: welche Absender Buchungsplattformen sind und was mit ihren Mails geschieht. Beim ersten Aufruf mit den Standardregeln für Treatwell.");

        group.MapPost("/", async Task<Results<Created<SenderRuleDto>, ValidationProblem>> (
                SenderRuleInput input, SenderRuleStore store, AispaDbContext db, TimeProvider time, CancellationToken ct) =>
            {
                var rules = await store.ListAsync(ct);
                var (pattern, errors) = Validate(input, null, rules);
                if (errors.Any || pattern is null)
                {
                    return errors.Problem();
                }

                var rule = new SenderRule
                {
                    Pattern = pattern,
                    Platform = input.Platform,
                    Handling = input.Handling,
                    Active = input.Active,
                    Note = Note(input.Note),
                    CreatedAt = time.GetUtcNow(),
                };
                db.SenderRules.Add(rule);
                await db.SaveChangesAsync(ct);
                return TypedResults.Created($"/api/intake/sender-rules/{rule.Id}", ToDto(rule));
            })
            .WithName("CreateSenderRule")
            .WithSummary("Neue Absender-Regel für eine Mailadresse, eine Domain (gilt auch für Unterdomains) oder ein Muster mit *.");

        group.MapPut("/{ruleId:guid}", async Task<Results<Ok<SenderRuleDto>, NotFound, ValidationProblem>> (
                Guid ruleId, SenderRuleInput input, SenderRuleStore store, AispaDbContext db, CancellationToken ct) =>
            {
                var rules = await store.ListAsync(ct);
                if (await db.SenderRules.FirstOrDefaultAsync(r => r.Id == ruleId, ct) is not { } rule)
                {
                    return TypedResults.NotFound();
                }

                var (pattern, errors) = Validate(input, ruleId, rules);
                if (errors.Any || pattern is null)
                {
                    return errors.Problem();
                }

                rule.Pattern = pattern;
                rule.Platform = input.Platform;
                rule.Handling = input.Handling;
                rule.Active = input.Active;
                rule.Note = Note(input.Note);
                await db.SaveChangesAsync(ct);
                return TypedResults.Ok(ToDto(rule));
            })
            .WithName("UpdateSenderRule")
            .WithSummary("Ändert eine Absender-Regel.");

        group.MapDelete("/{ruleId:guid}", async Task<Results<NoContent, NotFound>> (Guid ruleId, AispaDbContext db, CancellationToken ct) =>
                await db.SenderRules.Where(r => r.Id == ruleId).ExecuteDeleteAsync(ct) > 0 ? TypedResults.NoContent() : TypedResults.NotFound())
            .WithName("DeleteSenderRule")
            .WithSummary("Löscht eine Absender-Regel; Mails dieses Absenders bearbeitet die Terminannahme danach wie jede andere Anfrage.");

        return routes;
    }

    private static (string? Pattern, Errors Errors) Validate(SenderRuleInput input, Guid? ownId, IReadOnlyList<SenderRule> rules)
    {
        var errors = new Errors();
        var pattern = SenderRules.NormalizePattern(input.Pattern);
        errors.Check(pattern is not null, nameof(input.Pattern), input.Pattern?.Contains('*', StringComparison.Ordinal) == true
            ? "Dieses Muster ist ungültig oder trifft zu viel. Erlaubt sind höchstens vier *, mindestens drei feste Zeichen vor dem @ oder in der Domain "
                + "und mehr als nur die Endung als Domain, z. B. buchung*@plattform.example."
            : "Bitte eine Mailadresse (name@domain.at) oder eine Domain (domain.at) angeben.");
        errors.Check(pattern is null || !rules.Any(r => r.Pattern == pattern && r.Id != ownId), nameof(input.Pattern), "Für dieses Muster gibt es schon eine Regel.");
        var freemail = pattern is null ? null : SenderRules.FreemailError(pattern);
        errors.Check(freemail is null, nameof(input.Pattern), freemail ?? "");
        // Wer eine ähnliche Domain registriert, besteht SPF, DKIM und DMARC regulär: von selbst bucht nur eine genau genannte.
        errors.Check(input.Handling != SenderHandling.Automatic || pattern is null || !SenderRules.HasDomainWildcard(pattern), nameof(input.Handling),
            "Mit Platzhalter in der Domain geht nur Vormerken oder Vorschlag. Für automatisches Übernehmen die genaue Domain eintragen.");
        errors.Check((input.Note?.Length ?? 0) <= 200, nameof(input.Note), "Höchstens 200 Zeichen.");
        return (pattern, errors);
    }

    private static string? Note(string? note) => string.IsNullOrWhiteSpace(note) ? null : note.Trim();

    private static SenderRuleDto ToDto(SenderRule r) => new(r.Id, r.Pattern, r.Platform, r.Handling, r.Active, r.Note);
}

internal static class SenderRuleModel
{
    public static void Configure(ModelBuilder builder) =>
        builder.Entity<SenderRule>(e =>
        {
            e.Property(r => r.Id).ValueGeneratedNever();
            e.Property(r => r.Pattern).HasMaxLength(320);
            e.Property(r => r.Platform).HasConversion<string>().HasMaxLength(16);
            e.Property(r => r.Handling).HasConversion<string>().HasMaxLength(16);
            e.Property(r => r.Note).HasMaxLength(200);
            e.HasIndex(r => r.Pattern).IsUnique();
        });
}
