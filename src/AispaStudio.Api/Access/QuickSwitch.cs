using System.Security.Claims;
using System.Security.Cryptography;
using AispaStudio.Api.Data;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Access;

/// <summary>PIN einer Person für den Schnellwechsel am Empfangsgerät. Gespeichert wie ein Passwort (PBKDF2 über Identity).</summary>
public sealed class StaffPin
{
    public required string UserId { get; init; }
    public required string PinHash { get; set; }

    /// <summary>Anzahl der Ziffern, damit sich das PIN-Feld nach der letzten selbst abschickt; <c>null</c> bei PINs von früher.</summary>
    public int? Length { get; set; }

    /// <summary>Fehlversuche seit dem letzten Erfolg; nach <see cref="QuickSwitch.MaxAttempts"/> ist die PIN eine Viertelstunde gesperrt.</summary>
    public int FailedAttempts { get; set; }

    public DateTimeOffset? LockedUntil { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>
/// Ein Browser oder Gerät, das die Leitung als Empfangsgerät eines Standorts angemeldet hat. Nur dort gilt die PIN;
/// gespeichert ist der Hash des Geräte-Cookies.
/// </summary>
public sealed class SharedDevice
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required byte[] TokenHash { get; init; }
    public required string Name { get; set; }
    public Guid LocationId { get; init; }
    public required string RegisteredByUserId { get; init; }

    /// <summary>Nach so vielen Minuten ohne Eingabe meldet das Gerät die per PIN angemeldete Person ab (Server und Oberfläche).</summary>
    public int IdleMinutes { get; set; } = SharedDeviceInput.DefaultIdleMinutes;

    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset? LastUsedAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
}

/// <summary>
/// Schnellwechsel am Empfang: Am gemeinsamen Gerät wechselt das Team mit Name und PIN die angemeldete Person, ohne Passkey.
/// Die PIN allein meldet nirgends an: sie gilt nur auf einem Gerät, das jemand mit Verwaltungsrecht als Empfangsgerät
/// angemeldet hat, nur für Personen mit Zugang an dessen Standort, und nach fünf Fehlversuchen ist sie 15 Minuten gesperrt.
/// Die Anmeldung per PIN ist nicht dauerhaft: sie endet mit dem Browser und nach der am Gerät eingestellten Zeit ohne Eingabe
/// (Cookie mit gleitendem Ablauf, die Oberfläche warnt vorher). Rolle, Standorte, Sperren und Befristung gelten wie sonst.
/// Damit daraus keine dauerhafte Anmeldung wird, trägt das Cookie den Claim <see cref="SessionClaimType"/>; in dieser Sitzung sind
/// Einmal-Code für die Windows-App, Passkey hinzufügen, PIN ändern oder entfernen, das Ändern der Zugänge (<c>/api/staff</c>, Lesen bleibt) und das Neuanmelden des Empfangsgeräts gesperrt (<see cref="DenyInQuickSwitchSession"/>).
/// </summary>
internal static class QuickSwitch
{
    public const int MaxAttempts = 5;

    /// <summary>So viele Ziffern braucht die PIN von Inhaber und Manager.</summary>
    public const int OwnerLevelDigits = 6;
    public const string CookieName = "aispa.device";
    public const string SessionClaimType = "aispa:session";
    public const string SessionClaimValue = "quick-switch";

    public static readonly TimeSpan Lockout = TimeSpan.FromMinutes(15);
    public static readonly TimeSpan DeviceLifetime = TimeSpan.FromDays(365);

    public static void Configure(ModelBuilder builder)
    {
        builder.Entity<StaffPin>(e =>
        {
            e.ToTable("StaffPins");
            e.HasKey(p => p.UserId);
            e.Property(p => p.UserId).HasMaxLength(450);
            e.Property(p => p.PinHash).HasMaxLength(200);
            e.HasOne<AispaUser>().WithMany().HasForeignKey(p => p.UserId).OnDelete(DeleteBehavior.Cascade);
        });
        builder.Entity<SharedDevice>(e =>
        {
            e.ToTable("SharedDevices");
            e.Property(d => d.Id).ValueGeneratedNever();
            e.Property(d => d.Name).HasMaxLength(100);
            e.Property(d => d.RegisteredByUserId).HasMaxLength(450);
            e.HasIndex(d => d.TokenHash).IsUnique();
            e.HasIndex(d => d.LocationId);
        });
    }

    public static IEndpointRouteBuilder MapQuickSwitch(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/auth").WithTags("Anmeldung");

        group.MapPut("/pin", async Task<Results<NoContent, ValidationProblem, ForbidHttpResult, UnauthorizedHttpResult>> (
                QuickSwitchPin input, ClaimsPrincipal principal, AccessService accessService, UserManager<AispaUser> users,
                AispaDbContext db, TimeProvider time, CancellationToken ct) =>
            {
                var access = await accessService.GetAsync(principal, ct);
                var user = await users.GetUserAsync(principal);
                if (access is null || user is null)
                {
                    return TypedResults.Forbid();
                }

                if (PinError(input.Pin, access.Role) is { } error)
                {
                    return TypedResults.ValidationProblem(new Dictionary<string, string[]> { [nameof(input.Pin)] = [error] });
                }

                var now = time.GetUtcNow();
                var saved = await SessionStamp.UnderSessionAsync(db, principal, async () =>
                {
                    var pin = await db.Set<StaffPin>().FirstOrDefaultAsync(p => p.UserId == user.Id, ct);
                    if (pin is null)
                    {
                        db.Add(new StaffPin { UserId = user.Id, PinHash = users.PasswordHasher.HashPassword(user, input.Pin), Length = input.Pin.Length, UpdatedAt = now });
                    }
                    else
                    {
                        pin.PinHash = users.PasswordHasher.HashPassword(user, input.Pin);
                        pin.Length = input.Pin.Length;
                        pin.FailedAttempts = 0;
                        pin.LockedUntil = null;
                        pin.UpdatedAt = now;
                    }

                    await db.SaveChangesAsync(ct);
                    return true;
                }, false, ct);
                return saved ? TypedResults.NoContent() : TypedResults.Unauthorized();
            })
            .RequireAuthorization()
            .DenyInQuickSwitchSession()
            .WithName("SetQuickSwitchPin")
            .WithSummary("Legt die eigene PIN fest oder ändert sie (4 bis 6 Ziffern, Inhaber und Manager genau 6).");

        // Ohne DenyInQuickSwitchSession: Auch wer per PIN angemeldet ist, hebt damit die Sperre der App auf.
        group.MapPost("/pin/verify", async Task<Results<NoContent, UnauthorizedHttpResult, ForbidHttpResult, ProblemHttpResult>> (
                QuickSwitchPin input, ClaimsPrincipal principal, AccessService accessService, UserManager<AispaUser> users,
                AispaDbContext db, TimeProvider time, CancellationToken ct) =>
            {
                var access = await accessService.GetAsync(principal, ct);
                var user = await users.GetUserAsync(principal);
                if (access is null || user is null)
                {
                    return TypedResults.Forbid();
                }

                var pin = await db.Set<StaffPin>().AsNoTracking().FirstOrDefaultAsync(p => p.UserId == user.Id, ct);
                if (pin is null || !IsUsable(pin.Length, access.Role))
                {
                    return NoPin();
                }

                if (await ReserveAttemptAsync(db, user.Id, time.GetUtcNow(), ct) is { } minutes)
                {
                    return LockedProblem(minutes);
                }

                switch (await CheckAsync(db, users, user, pin, input.Pin, access.Role))
                {
                    case PinMatch.Wrong:
                        return TypedResults.Unauthorized();
                    case PinMatch.TooShort:
                        return NoPin();
                }

                await ResetAttemptsAsync(db, user.Id);
                return TypedResults.NoContent();

                static ProblemHttpResult NoPin() => TypedResults.Problem(statusCode: StatusCodes.Status409Conflict, title: "Keine PIN.",
                    detail: "Für dieses Konto ist keine PIN festgelegt. Bitte zuerst eine PIN festlegen.");
            })
            .RequireAuthorization()
            .WithName("VerifyQuickSwitchPin")
            .WithSummary("Prüft die eigene PIN an jedem Gerät, ohne die Anmeldung zu ändern (401 bei falscher PIN, 409 ohne PIN). Nach fünf Fehlversuchen 15 Minuten gesperrt (423). "
                + "Bei Inhaber und Manager zählt eine PIN mit weniger als 6 Ziffern wie keine PIN.");

        group.MapDelete("/pin", async (ClaimsPrincipal principal, AispaDbContext db, CancellationToken ct) =>
            {
                var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
                await db.Set<StaffPin>().Where(p => p.UserId == userId).ExecuteDeleteAsync(ct);
                return TypedResults.NoContent();
            })
            .RequireAuthorization()
            .DenyInQuickSwitchSession()
            .WithName("RemoveQuickSwitchPin")
            .WithSummary("Eigene PIN entfernen; danach ist am Empfangsgerät nur noch die Anmeldung mit Passkey möglich.");

        group.MapGet("/quick-switch", async (HttpContext http, AispaDbContext db, TenantContext tenants, TimeProvider time, CancellationToken ct) =>
            {
                var device = await DeviceAsync(http, db, ct);
                if (device is null)
                {
                    return new QuickSwitchState(null, []);
                }

                tenants.Use(db.TenantOf(device));
                var now = time.GetUtcNow();
                var people = await (
                        from a in db.StaffAccess.AsNoTracking()
                        join u in db.Users.AsNoTracking() on a.UserId equals u.Id
                        join p in db.Set<StaffPin>().AsNoTracking() on a.UserId equals p.UserId
                        where a.IsActive && (a.ExpiresAt == null || a.ExpiresAt > now)
                            && (a.AllLocations || a.LocationIds.Contains(device.LocationId))
                        orderby u.DisplayName
                        select new QuickSwitchPerson(u.Id, u.DisplayName, a.Role, p.Length,
                            db.Employees.Where(e => e.UserId == u.Id).Select(e => e.Color).FirstOrDefault()))
                    .ToListAsync(ct);
                return new QuickSwitchState(await ToDtoAsync(device, db, ct), [.. people.Where(p => IsUsable(p.PinLength, p.Role))]);
            })
            .WithName("GetQuickSwitch")
            .WithSummary("Ob dieser Browser ein Empfangsgerät ist und wer dort per PIN wechseln kann. Ohne Anmeldung aufrufbar; ohne Gerät leer.");

        group.MapPost("/quick-switch", async Task<Results<Ok<CurrentUser>, UnauthorizedHttpResult, ProblemHttpResult>> (
                QuickSwitchRequest input, HttpContext http, AispaDbContext db, UserManager<AispaUser> users, SignInManager<AispaUser> signIn,
                AccessService access, TenantContext tenants, TimeProvider time, CancellationToken ct) =>
            {
                var device = await DeviceAsync(http, db, ct);
                if (device is null)
                {
                    return TypedResults.Unauthorized();
                }

                tenants.Use(db.TenantOf(device));
                var now = time.GetUtcNow();
                var pin = await db.Set<StaffPin>().AsNoTracking().FirstOrDefaultAsync(p => p.UserId == input.UserId, ct);
                var user = pin is null ? null : await users.FindByIdAsync(input.UserId);
                if (pin is null || user is null)
                {
                    return TypedResults.Unauthorized();
                }

                // Vor dem gezählten Versuch: Zwischen Prüfung und Zurücksetzen darf nichts mehr abbrechen.
                var staff = await db.StaffAccess.AsNoTracking().FirstOrDefaultAsync(a => a.UserId == user.Id && a.IsActive
                    && (a.ExpiresAt == null || a.ExpiresAt > now), ct);
                if (staff is not null && !IsUsable(pin.Length, staff.Role))
                {
                    return TypedResults.Unauthorized();
                }

                var covers = staff is not null && (staff.AllLocations || staff.LocationIds.Contains(device.LocationId));
                if (await ReserveAttemptAsync(db, user.Id, now, ct) is { } minutes)
                {
                    return LockedProblem(minutes);
                }

                if (await CheckAsync(db, users, user, pin, input.Pin, staff?.Role) != PinMatch.Correct || !covers)
                {
                    return TypedResults.Unauthorized();
                }

                await ResetAttemptsAsync(db, user.Id);
                device.LastUsedAt = now;
                await db.SaveChangesAsync(ct);
                // Gleitender Ablauf: jede Anfrage verlängert, ohne Anfragen endet die Anmeldung nach der Leerlaufzeit des Geräts.
                await signIn.SignInWithClaimsAsync(user, new AuthenticationProperties
                {
                    IsPersistent = false,
                    AllowRefresh = true,
                    IssuedUtc = now,
                    ExpiresUtc = now.AddMinutes(device.IdleMinutes),
                }, [new Claim(SessionClaimType, SessionClaimValue)]);
                return TypedResults.Ok(await access.ToCurrentUserAsync(user, users, ct));
            })
            .RequireSameOrigin()
            .WithName("QuickSwitch")
            .WithSummary("Am Empfangsgerät zu einer Person wechseln: Name wählen, PIN eingeben. Nach fünf Fehlversuchen 15 Minuten gesperrt (423).");

        group.MapPost("/shared-device", async Task<Results<Ok<SharedDeviceDto>, ValidationProblem, NotFound, UnauthorizedHttpResult>> (
                SharedDeviceInput input, HttpContext http, ClaimsPrincipal principal, AispaDbContext db, TimeProvider time, CancellationToken ct) =>
            {
                var name = (input.Name ?? "").Trim();
                if (name.Length is 0 or > 100)
                {
                    return TypedResults.ValidationProblem(new Dictionary<string, string[]> { [nameof(input.Name)] = ["Bitte einen Namen für das Gerät angeben (höchstens 100 Zeichen)."] });
                }

                if (input.IdleMinutes is < 1 or > SharedDeviceInput.MaxIdleMinutes)
                {
                    return TypedResults.ValidationProblem(new Dictionary<string, string[]> { [nameof(input.IdleMinutes)] = [$"Die Zeit bis zum Abmelden liegt zwischen 1 und {SharedDeviceInput.MaxIdleMinutes} Minuten."] });
                }

                if (!await db.Locations.AnyAsync(l => l.Id == input.LocationId, ct))
                {
                    return TypedResults.NotFound();
                }

                var now = time.GetUtcNow();

                var token = RandomNumberGenerator.GetBytes(32);
                var device = new SharedDevice
                {
                    TokenHash = SHA256.HashData(token),
                    Name = name,
                    LocationId = input.LocationId,
                    IdleMinutes = input.IdleMinutes,
                    RegisteredByUserId = principal.FindFirstValue(ClaimTypes.NameIdentifier)!,
                    CreatedAt = now,
                };
                var saved = await SessionStamp.UnderSessionAsync(db, principal, async () =>
                {
                    if (await DeviceAsync(http, db, ct) is { } previous)
                    {
                        // Dasselbe Gerät neu anmelden: das alte Cookie gilt nicht mehr.
                        previous.RevokedAt = now;
                    }

                    db.Add(device);
                    await db.SaveChangesAsync(ct);
                    return true;
                }, false, ct);
                if (!saved)
                {
                    return TypedResults.Unauthorized();
                }

                http.Response.Cookies.Append(CookieName, Convert.ToBase64String(token), new CookieOptions
                {
                    HttpOnly = true,
                    Secure = http.Request.IsHttps,
                    SameSite = SameSiteMode.Strict,
                    Expires = now + DeviceLifetime,
                    Path = "/",
                });
                return TypedResults.Ok(await ToDtoAsync(device, db, ct));
            })
            .RequirePermission(AccessRight.ManageStaff)
            .DenyInQuickSwitchSession()
            .WithName("RegisterSharedDevice")
            .WithSummary("Diesen Browser als Empfangsgerät eines Standorts anmelden (Cookie, ein Jahr). Danach wechselt das Team dort per PIN; nach IdleMinutes ohne Eingabe wird abgemeldet.");

        group.MapDelete("/shared-device", async (HttpContext http, AispaDbContext db, TimeProvider time, CancellationToken ct) =>
            {
                if (await DeviceAsync(http, db, ct) is { } device)
                {
                    device.RevokedAt = time.GetUtcNow();
                    await db.SaveChangesAsync(ct);
                }

                http.Response.Cookies.Delete(CookieName, new CookieOptions { Path = "/" });
                return TypedResults.NoContent();
            })
            .RequirePermission(AccessRight.ManageStaff)
            .DenyInQuickSwitchSession()
            .WithName("RevokeSharedDevice")
            .WithSummary("Dieses Gerät ist kein Empfangsgerät mehr; der Schnellwechsel per PIN geht dort nicht mehr.");

        return routes;
    }

    public static bool IsQuickSwitchSession(ClaimsPrincipal principal) =>
        principal.FindFirstValue(SessionClaimType) == SessionClaimValue;

    /// <summary>Sperrt den Endpunkt in einer per PIN am Empfangsgerät angemeldeten Sitzung (403); dort wären sonst dauerhafte Zugänge möglich.</summary>
    public static TBuilder DenyInQuickSwitchSession<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder =>
        builder.AddEndpointFilter(async (context, next) =>
            IsQuickSwitchSession(context.HttpContext.User)
                ? PermissionExtensions.Forbidden("Am Empfangsgerät nicht möglich. Bitte mit Passkey oder Passwort anmelden.")
                : await next(context));

    /// <summary>Das Empfangsgerät zum Cookie dieser Anfrage, ohne Mandantenfilter (die Anfrage kommt ohne Anmeldung).</summary>
    private static async Task<SharedDevice?> DeviceAsync(HttpContext http, AispaDbContext db, CancellationToken ct)
    {
        if (!http.Request.Cookies.TryGetValue(CookieName, out var cookie) || string.IsNullOrEmpty(cookie))
        {
            return null;
        }

        byte[] token;
        try
        {
            token = Convert.FromBase64String(cookie);
        }
        catch (FormatException)
        {
            return null;
        }

        var hash = SHA256.HashData(token);
        return await db.Set<SharedDevice>().IgnoreQueryFilters().FirstOrDefaultAsync(d => d.TokenHash == hash && d.RevokedAt == null, ct);
    }

    private static async Task<SharedDeviceDto> ToDtoAsync(SharedDevice device, AispaDbContext db, CancellationToken ct) =>
        new(device.Id, device.Name, device.LocationId,
            await db.Locations.IgnoreQueryFilters().Where(l => l.Id == device.LocationId).Select(l => l.Name).FirstOrDefaultAsync(ct) ?? "",
            device.CreatedAt, device.IdleMinutes);

    private static ProblemHttpResult LockedProblem(int minutes) => LockedProblem(
        $"Zu viele Fehlversuche. Die PIN ist noch {minutes} Minuten gesperrt; bis dahin mit Passkey anmelden.", minutes, StatusCodes.Status423Locked);

    /// <summary>Gesperrte PIN: <c>lockedMinutes</c> nennt die restlichen Minuten, nach denen die Oberfläche herunterzählt.</summary>
    private static ProblemHttpResult LockedProblem(string detail, int minutes, int status) => TypedResults.Problem(detail, statusCode: status,
        extensions: new Dictionary<string, object?> { ["lockedMinutes"] = minutes });

    /// <summary>
    /// Zählt einen Versuch, bevor die PIN geprüft wird, und sperrt die PIN mit dem fünften; null, wenn geprüft werden darf, sonst die restlichen Minuten der Sperre.
    /// Ein einziges UPDATE: Gleichzeitige Anfragen warten auf dieselbe Zeile und sehen den Stand der vorigen, es werden also nie mehr als <see cref="MaxAttempts"/> geprüft.
    /// </summary>
    private static async Task<int?> ReserveAttemptAsync(AispaDbContext db, string userId, DateTimeOffset now, CancellationToken ct)
    {
        var pin = db.Set<StaffPin>().Where(p => p.UserId == userId);
        DateTimeOffset? lockout = now + Lockout;
        var reserved = await pin.Where(p => p.LockedUntil == null || p.LockedUntil <= now).ExecuteUpdateAsync(s => s
            .SetProperty(p => p.LockedUntil, p => p.FailedAttempts + 1 >= MaxAttempts ? lockout : null)
            .SetProperty(p => p.FailedAttempts, p => p.FailedAttempts + 1 >= MaxAttempts ? 0 : p.FailedAttempts + 1), ct);
        if (reserved > 0)
        {
            return null;
        }

        // Hat eine richtige PIN die Sperre gerade aufgehoben, steht hier keine Zeit mehr; der nächste Versuch geht wieder.
        var until = await pin.Select(p => p.LockedUntil).FirstOrDefaultAsync(ct) ?? now;
        return Math.Max(1, (int)Math.Ceiling((until - now).TotalMinutes));
    }

    /// <summary>Die PIN war richtig: Fehlversuche und Sperre fallen weg, auch der dafür gezählte Versuch. Bricht nicht mit der Anfrage ab, sonst zählte die richtige PIN als Fehlversuch.</summary>
    private static Task<int> ResetAttemptsAsync(AispaDbContext db, string userId) =>
        db.Set<StaffPin>().Where(p => p.UserId == userId)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.FailedAttempts, 0).SetProperty(p => p.LockedUntil, (DateTimeOffset?)null), CancellationToken.None);

    /// <summary>
    /// Ob die gespeicherte PIN für diese Rolle gilt: Für Inhaber und Manager zählt eine PIN mit weniger als 6 Ziffern nicht (etwa nach einer Beförderung),
    /// das Konto verhält sich dann überall wie ohne PIN, bis die Person eine neue festlegt. Eine PIN von früher ohne gespeicherte Länge bleibt stehen,
    /// bis sie einmal richtig eingegeben ist: <see cref="CheckAsync"/> hält dann ihre Länge fest.
    /// </summary>
    public static bool IsUsable(int? length, StaffRole role) => !Roles.IsOwnerLevel(role) || length is null or >= OwnerLevelDigits;

    /// <summary>Ergebnis des Vergleichs einer Eingabe mit der gespeicherten PIN.</summary>
    private enum PinMatch
    {
        Wrong,
        Correct,

        /// <summary>Die PIN stimmt, hat aber für Inhaber und Manager zu wenige Ziffern: Sie gibt keinen Zugang.</summary>
        TooShort,
    }

    /// <summary>
    /// Vergleicht die Eingabe mit der gespeicherten PIN, an allen drei Stellen gleich (eigene PIN prüfen, Schnellwechsel, Freigabe). Für Inhaber und Manager gibt eine
    /// richtige Eingabe mit weniger als 6 Ziffern keinen Zugang. Das kommt nur bei einer PIN von früher ohne gespeicherte Länge vor: Ihre Länge steht damit fest und wird
    /// gespeichert, der dafür gezählte Versuch fällt weg, und ab dann greift <see cref="IsUsable"/>. Der Aufrufer antwortet wie ohne PIN.
    /// </summary>
    private static async Task<PinMatch> CheckAsync(AispaDbContext db, UserManager<AispaUser> users, AispaUser user, StaffPin pin, string? input, StaffRole? role)
    {
        var entered = input ?? "";
        if (users.PasswordHasher.VerifyHashedPassword(user, pin.PinHash, entered) == PasswordVerificationResult.Failed)
        {
            return PinMatch.Wrong;
        }

        if (role is not { } known || IsUsable(entered.Length, known))
        {
            return PinMatch.Correct;
        }

        // Bricht wie ResetAttemptsAsync nicht mit der Anfrage ab, sonst zählte die richtige PIN als Fehlversuch.
        await db.Set<StaffPin>().Where(p => p.UserId == user.Id).ExecuteUpdateAsync(s => s
            .SetProperty(p => p.Length, entered.Length).SetProperty(p => p.FailedAttempts, 0).SetProperty(p => p.LockedUntil, (DateTimeOffset?)null), CancellationToken.None);
        return PinMatch.TooShort;
    }

    /// <summary>Regeln für eine neue PIN; null, wenn sie passt. Eine längere PIN von früher gilt weiter, bis sie neu festgelegt wird.</summary>
    public static string? PinError(string? pin, StaffRole role)
    {
        var ownerLevel = Roles.IsOwnerLevel(role);
        var min = ownerLevel ? OwnerLevelDigits : 4;
        if (pin is null || pin.Length < min || pin.Length > 6 || !pin.All(char.IsAsciiDigit))
        {
            return ownerLevel
                ? "Die PIN besteht aus genau 6 Ziffern (Inhaber- und Manager-Zugänge)."
                : "Die PIN besteht aus 4 bis 6 Ziffern.";
        }

        if (pin.Distinct().Count() == 1)
        {
            return "Bitte nicht nur dieselbe Ziffer verwenden.";
        }

        return null;
    }

    /// <summary>
    /// Freigabe am selben Platz (z. B. Rabatt über der Grenze): Inhaber oder Standortleitung bestätigen mit ihrer PIN, ohne sich
    /// anzumelden. Gleiche Sperre nach Fehlversuchen wie beim Schnellwechsel. Liefert die freigebende Person oder die fertige Absage (403).
    /// <paramref name="right"/> ist das Recht, das die freigebende Person haben muss (Standard Kassenaufsicht; die Abnahme von Raumpflege und Tagesstart
    /// verlangt „Standort verwalten“), <paramref name="deniedAction"/> der Satzteil der Absage.
    /// </summary>
    public static async Task<(string? UserId, ProblemHttpResult? Denied)> ApproveAsync(SupervisorApproval approval, Guid? locationId, AispaDbContext db,
        UserManager<AispaUser> users, DateTimeOffset now, CancellationToken ct, AccessRight right = AccessRight.SuperviseCash,
        string deniedAction = "diesen Rabatt nicht freigeben")
    {
        const string Wrong = "Name oder PIN der Freigabe stimmt nicht.";
        var pin = await db.Set<StaffPin>().AsNoTracking().FirstOrDefaultAsync(p => p.UserId == approval.UserId, ct);
        var user = pin is null ? null : await users.FindByIdAsync(approval.UserId);
        if (pin is null || user is null)
        {
            return (null, Denied(Wrong));
        }

        var access = await db.StaffAccess.AsNoTracking().FirstOrDefaultAsync(a => a.UserId == user.Id && a.IsActive
            && (a.ExpiresAt == null || a.ExpiresAt > now), ct);
        if (access is not null && !IsUsable(pin.Length, access.Role))
        {
            return (null, Denied(Wrong));
        }

        if (await ReserveAttemptAsync(db, user.Id, now, ct) is { } minutes)
        {
            return (null, LockedProblem($"Zu viele Fehlversuche. Die PIN ist noch {minutes} Minuten gesperrt.", minutes, StatusCodes.Status403Forbidden));
        }

        var covers = access is not null && Roles.RightsOf(access.Role).Contains(right)
            && (locationId is not { } location || access.AllLocations || access.LocationIds.Contains(location));
        if (await CheckAsync(db, users, user, pin, approval.Pin, access?.Role) != PinMatch.Correct)
        {
            return (null, Denied(Wrong));
        }

        await ResetAttemptsAsync(db, user.Id);
        return covers ? (user.Id, null) : (null, Denied($"{user.DisplayName} darf {deniedAction}; das dürfen Inhaber und Standortleitung."));

        static ProblemHttpResult Denied(string reason) => TypedResults.Problem(reason, statusCode: StatusCodes.Status403Forbidden);
    }

    /// <summary>Wer an diesem Standort per PIN freigeben kann: aktive Inhaber und Standortleitungen mit PIN.</summary>
    public static async Task<List<QuickSwitchPerson>> ApproversAsync(Guid? locationId, AispaDbContext db, DateTimeOffset now, CancellationToken ct,
        AccessRight right = AccessRight.SuperviseCash)
    {
        var people = await (
                from a in db.StaffAccess.AsNoTracking()
                join u in db.Users.AsNoTracking() on a.UserId equals u.Id
                join p in db.Set<StaffPin>().AsNoTracking() on a.UserId equals p.UserId
                where a.IsActive && (a.ExpiresAt == null || a.ExpiresAt > now)
                    && (locationId == null || a.AllLocations || a.LocationIds.Contains(locationId.Value))
                orderby u.DisplayName
                select new QuickSwitchPerson(u.Id, u.DisplayName, a.Role, p.Length))
            .ToListAsync(ct);
        return [.. people.Where(p => Roles.RightsOf(p.Role).Contains(AccessRight.SuperviseCash) && IsUsable(p.PinLength, p.Role))];
    }
}
