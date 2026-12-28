using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using AispaStudio.Api.Auth;
using AispaStudio.Api.Data;
using AispaStudio.Api.Mail;
using AispaStudio.Api.MailIntake;
using AispaStudio.Api.Online;
using AispaStudio.Api.Scheduling;
using AispaStudio.Api.System;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Wolverine;

namespace AispaStudio.Api.Access;

/// <summary>
/// Zugänge verwalten: Personen per Link einladen, Rolle und Standorte ändern, sperren.
/// Einladungen gehen als Mail an die eingeladene Adresse; der Link steht zusätzlich in der Antwort (zum Weitergeben per Messenger oder QR-Code).
/// </summary>
internal static class StaffEndpoints
{
    private static readonly TimeSpan InvitationLifetime = TimeSpan.FromDays(7);
    private static readonly TimeSpan SignInLinkLifetime = TimeSpan.FromHours(24);

    public static IEndpointRouteBuilder MapStaffEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/staff").WithTags("Zugänge").RequirePermission(AccessRight.ManageStaff);

        group.MapGet("/", async (AccessService accessService, AispaDbContext db, UserManager<AispaUser> users, CancellationToken ct) =>
            {
                var access = (await accessService.CurrentAsync(ct))!;
                var members = await (
                        from a in db.StaffAccess.AsNoTracking()
                        join u in db.Users.AsNoTracking() on a.UserId equals u.Id
                        orderby u.DisplayName
                        select new { Access = a, User = u })
                    .ToListAsync(ct);
                var employees = await db.Employees.AsNoTracking().Where(e => e.UserId != null)
                    .ToDictionaryAsync(e => e.UserId!, e => e.Id, ct);
                var passkeys = await db.UserPasskeys.AsNoTracking().GroupBy(p => p.UserId)
                    .ToDictionaryAsync(g => g.Key, g => g.Count(), ct);

                return members
                    .Where(m => m.User.Id == access.UserId || access.CanManage(m.Access.Role, m.Access.AllLocations, m.Access.LocationIds))
                    .Select(m => new StaffMemberDto(m.User.Id, m.User.Email ?? "", m.User.DisplayName, m.Access.Role,
                        m.Access.AllLocations, m.Access.LocationIds, employees.TryGetValue(m.User.Id, out var e) ? e : null,
                        m.Access.IsActive, passkeys.GetValueOrDefault(m.User.Id), m.Access.ExpiresAt, m.User.UserName, m.User.MustChangePassword,
                        m.Access.AmountReports, m.Access.PlainReports))
                    .ToList();
            })
            .WithName("ListStaff")
            .WithSummary("Alle Zugänge, die die angemeldete Person verwalten darf (Manager und Standortleitung: nur ihre Standorte, keine Inhaber und Manager).");

        group.MapPut("/{userId}", (string userId, StaffAccessInput input, ClaimsPrincipal principal, AccessService accessService,
                AispaDbContext db, TenantContext tenants, TimeProvider time, CancellationToken ct) =>
                SessionStamp.UnderAccessLockAsync<Results<Ok<StaffMemberDto>, ValidationProblem, NotFound, ProblemHttpResult>>(
                    db, tenants.TenantId!.Value, accessService, principal, AccessRight.ManageStaff, [userId],
                    actor => UpdateAccessAsync(userId, input, actor, db, time, ct), Outdated(), ct, r => r.Result is Ok<StaffMemberDto>))
            .DenyInQuickSwitchSession()
            .WithName("UpdateStaffAccess")
            .WithSummary("Ändert Rolle, Standorte, Teamzuordnung, Befristung und das Recht „Berichte mit Beträgen“ (nur Inhaber und Manager) sowie bei Therapeut:innen „Auswertungen ohne Beträge“ "
                + "oder sperrt den Zugang (wirkt sofort).");

        // Einladungen per Link nur im Server-Betrieb; im Einzelplatz legt die Leitung Zugänge direkt an (MapStandaloneAccounts).
        var invitations = group.MapGroup("").RequireHosting(standalone: false);
        invitations.MapGet("/invitations", async (AccessService accessService, AispaDbContext db, TimeProvider time, CancellationToken ct) =>
            {
                var access = (await accessService.CurrentAsync(ct))!;
                var now = time.GetUtcNow();
                var open = await db.Invitations.AsNoTracking()
                    // Anmeldelinks für bestehende Konten sind keine Einladungen; die Person steht schon in der Liste.
                    .Where(i => i.AcceptedAt == null && i.RevokedAt == null && i.ExpiresAt > now && i.AcceptedByUserId == null)
                    .OrderByDescending(i => i.CreatedAt)
                    .ToListAsync(ct);
                return open.Where(i => access.CanManage(i.Role, i.AllLocations, i.LocationIds)).Select(ToDto).ToList();
            })
            .WithName("ListInvitations")
            .WithSummary("Offene Einladungen (nicht angenommen, nicht zurückgezogen, nicht abgelaufen).");

        invitations.MapPost("/invitations", async Task<Results<Created<InvitationCreated>, ValidationProblem, ProblemHttpResult>> (
                InvitationInput input, ClaimsPrincipal principal, AccessService accessService, AispaDbContext db, TenantContext tenants,
                TimeProvider time, IMessageBus bus, IMailSender shared, IOptions<OnlineBookingOptions> online, CancellationToken ct) =>
            {
                (Invitation Invitation, string Token)? issued = null;
                var refused = await SessionStamp.UnderAccessLockAsync<IResult?>(
                    db, tenants.TenantId!.Value, accessService, principal, AccessRight.ManageStaff, [], async access =>
                {
                    // Klein geschrieben gespeichert, damit „Anna@…“ und „anna@…“ dieselbe Einladung sind.
                    var email = input.Email?.Trim().ToLowerInvariant() ?? "";
                    var errors = await ValidateAsync(access, input.Role, input.AllLocations, input.LocationIds, input.EmployeeId, null, input.AmountReports && Roles.CanBeGranted(input.Role), db, ct);
                    errors.Require(nameof(input.DisplayName), input.DisplayName);
                    errors.Check(email.Contains('@'), nameof(input.Email), "Bitte eine E-Mail-Adresse angeben.");
                    CheckExpiry(errors, input.Role, input.AccessExpiresAt, null, time.GetUtcNow());
                    CheckOwnExpiry(errors, access, input.AccessExpiresAt, nameof(input.AccessExpiresAt));
                    var amountReports = input.AmountReports && Roles.CanBeGranted(input.Role);
                    CheckAmountReports(errors, access, amountReports, false);
                    var plainReports = PlainReportsOf(input.Role, input.PlainReports);
                    var normalized = email.ToUpperInvariant();
                    errors.Check(!await db.Users.AnyAsync(u => u.NormalizedEmail == normalized, ct), nameof(input.Email),
                        "Für diese E-Mail gibt es schon ein Konto.");
                    if (errors.Any)
                    {
                        return errors.Problem();
                    }

                    // Eine neue Einladung ersetzt eine noch offene an dieselbe Adresse.
                    var now = time.GetUtcNow();
                    await db.Invitations
                        .Where(i => i.Email == email && i.AcceptedAt == null && i.RevokedAt == null)
                        .ExecuteUpdateAsync(s => s.SetProperty(i => i.RevokedAt, now), ct);

                    var token = NewToken();
                    var invitation = new Invitation
                    {
                        TokenHash = Hash(token),
                        Email = email,
                        DisplayName = input.DisplayName.Trim(),
                        Role = input.Role,
                        AllLocations = input.AllLocations,
                        LocationIds = input.AllLocations ? [] : [.. input.LocationIds.Distinct()],
                        EmployeeId = input.EmployeeId,
                        AccessExpiresAt = input.AccessExpiresAt,
                        AmountReports = amountReports,
                        PlainReports = plainReports,
                        CreatedByUserId = access.UserId,
                        CreatedAt = now,
                        ExpiresAt = now + InvitationLifetime,
                    };
                    db.Invitations.Add(invitation);
                    await db.SaveChangesAsync(ct);
                    issued = (invitation, token);
                    return null;
                }, Outdated(), ct, r => r is null);
                if (issued is not var (invitation, token))
                {
                    return refused switch
                    {
                        ValidationProblem invalid => invalid,
                        ProblemHttpResult problem => problem,
                        _ => Outdated(),
                    };
                }

                var link = LinkFor(online.Value, token);
                // Die Einladung geht nur über den gemeinsamen Versand, nie aus einem Postfach des Spas.
                var mailSent = SpaMailSender.CanDeliver(shared, []);
                if (mailSent)
                {
                    await SendInvitationMailAsync(bus, db, tenants, invitation, link, ct);
                }

                return TypedResults.Created($"/api/staff/invitations/{invitation.Id}", new InvitationCreated(ToDto(invitation), token, link, mailSent));
            })
            .DenyInQuickSwitchSession()
            .WithName("CreateInvitation")
            .WithSummary("Erstellt einen Einladungslink (7 Tage gültig, einmal verwendbar) und schickt die Einladung per Mail, wenn ein gemeinsamer Mailversand eingerichtet ist (Feld mailSent). Der Token steht nur in dieser Antwort.");

        invitations.MapPost("/{userId}/sign-in-link", CreateSignInLinkAsync)
            .DenyInQuickSwitchSession()
            .WithName("CreateSignInLink")
            .WithSummary("Neuer Anmeldelink für ein bestehendes Konto (24 Stunden gültig, einmal verwendbar), z. B. nach Verlust des Passkeys. Er ersetzt einen älteren; "
                + "beim Einlösen gelten bisherige Passkeys und die PIN nicht mehr und laufende Anmeldungen enden.");

        invitations.MapDelete("/invitations/{invitationId:guid}", (Guid invitationId, ClaimsPrincipal principal, AccessService accessService,
                AispaDbContext db, TenantContext tenants, TimeProvider time, CancellationToken ct) =>
                SessionStamp.UnderAccessLockAsync<Results<NoContent, NotFound, ProblemHttpResult>>(
                    db, tenants.TenantId!.Value, accessService, principal, AccessRight.ManageStaff, [], async access =>
            {
                var invitation = await db.Invitations.AsNoTracking()
                    .FirstOrDefaultAsync(i => i.Id == invitationId && i.AcceptedAt == null && i.RevokedAt == null, ct);
                if (invitation is null || !access.CanManage(invitation.Role, invitation.AllLocations, invitation.LocationIds))
                {
                    return TypedResults.NotFound();
                }

                // Bedingt in einer Anweisung: Wurde die Einladung eben angenommen, bleibt es dabei und die Antwort sagt es.
                var now = time.GetUtcNow();
                var revoked = await db.Invitations.Where(i => i.Id == invitationId && i.AcceptedAt == null && i.RevokedAt == null)
                    .ExecuteUpdateAsync(s => s.SetProperty(i => i.RevokedAt, now), ct);
                return revoked > 0 ? TypedResults.NoContent() : TypedResults.NotFound();
            }, Outdated(), ct, r => r.Result is NoContent))
            .DenyInQuickSwitchSession()
            .WithName("RevokeInvitation");

        MapAcceptance(routes);
        MapStandaloneAccounts(group);
        return routes;
    }

    private static async Task<Results<Ok<StaffMemberDto>, ValidationProblem, NotFound, ProblemHttpResult>> UpdateAccessAsync(
        string userId, StaffAccessInput input, UserAccess access, AispaDbContext db, TimeProvider time, CancellationToken ct)
    {
        var target = await db.StaffAccess.FirstOrDefaultAsync(a => a.UserId == userId, ct);
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (target is null || user is null || !access.CanManage(target.Role, target.AllLocations, target.LocationIds))
        {
            return TypedResults.NotFound();
        }

        // Wer sich selbst herabstuft oder sperrt, sperrt sich womöglich aus; den eigenen Zugang ändert deshalb jemand anderes.
        if (userId == access.UserId)
        {
            return TypedResults.Problem(statusCode: StatusCodes.Status403Forbidden, title: "Keine Berechtigung.",
                detail: "Den eigenen Zugang ändert eine andere Person mit Verwaltungsrecht.");
        }

        var errors = await ValidateAsync(access, input.Role, input.AllLocations, input.LocationIds, input.EmployeeId, userId, input.AmountReports && Roles.CanBeGranted(input.Role), db, ct);
        CheckExpiry(errors, input.Role, input.ExpiresAt, target.ExpiresAt, time.GetUtcNow());
        var amountReports = input.AmountReports && Roles.CanBeGranted(input.Role);
        CheckAmountReports(errors, access, amountReports, target.AmountReports);
        var plainReports = PlainReportsOf(input.Role, input.PlainReports);
        var now = time.GetUtcNow();
        if (errors.Any)
        {
            return errors.Problem();
        }

        // Erst nach den Eingabefehlern: Die Prüfung der Rechte setzt eine vollständige Eingabe voraus.
        if (Widens(target, input, amountReports, now))
        {
            errors.Check(access.Covers(input.Role, amountReports), nameof(StaffAccessInput.Role), MissingRights);
            // Nur ein neues Enddatum misst sich an der eigenen Frist; ein unverändertes bleibt, wie es vergeben wurde.
            if (input.ExpiresAt != target.ExpiresAt)
            {
                CheckOwnExpiry(errors, access, input.ExpiresAt, nameof(StaffAccessInput.ExpiresAt));
            }

            if (errors.Any)
            {
                return errors.Problem();
            }
        }

        if (target is { Role: StaffRole.Owner, IsActive: true } && (input.Role != StaffRole.Owner || !input.IsActive)
            && !await HasOtherOwnerAsync(db, userId, ct))
        {
            return Forbidden(LastOwner);
        }

        var narrows = Narrows(target, input, amountReports);

        target.Role = input.Role;
        target.AmountReports = amountReports;
        target.PlainReports = plainReports;
        target.ExpiresAt = input.ExpiresAt;
        target.AllLocations = input.AllLocations;
        target.LocationIds = input.AllLocations ? [] : [.. input.LocationIds.Distinct()];
        var blocks = target.IsActive && !input.IsActive;
        target.IsActive = input.IsActive;
        target.UpdatedAt = time.GetUtcNow();
        await LinkEmployeeAsync(db, userId, input.EmployeeId, ct);
        await db.SaveChangesAsync(ct);
        if (blocks)
        {
            // Die Sperre beendet laufende Anmeldungen für immer: nach dem Freigeben lebt das alte Cookie nicht wieder auf.
            await SessionStamp.EndSessionsAsync(db, userId, ct);
        }

        var revoked = narrows ? await SessionStamp.RevokeIssuedAsync(db, userId, target.UpdatedAt, ct) : 0;

        // Ein offener Anmeldelink gilt nur für den Zugang, wie er beim Ausstellen war.
        await db.Invitations.Where(i => i.AcceptedByUserId == userId && i.AcceptedAt == null && i.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.RevokedAt, target.UpdatedAt), ct);

        var passkeys = await db.UserPasskeys.CountAsync(p => p.UserId == userId, ct);
        return TypedResults.Ok(new StaffMemberDto(userId, user.Email ?? "", user.DisplayName, target.Role, target.AllLocations,
            target.LocationIds, input.EmployeeId, target.IsActive, passkeys, target.ExpiresAt, user.UserName, user.MustChangePassword,
            target.AmountReports, target.PlainReports, revoked));
    }

    private static async Task<Results<Created<InvitationCreated>, NotFound, ProblemHttpResult>> CreateSignInLinkAsync(
        string userId, ClaimsPrincipal principal, AccessService accessService, AispaDbContext db, TenantContext tenants, TimeProvider time,
        IMessageBus bus, IMailSender shared, IOptions<OnlineBookingOptions> online, CancellationToken ct)
    {
        (Invitation Link, string Token)? issued = null;
        var checkedResult = await SessionStamp.UnderAccessLockAsync<IResult?>(
            db, tenants.TenantId!.Value, accessService, principal, AccessRight.ManageStaff, [userId], async access =>
        {
            var target = await db.StaffAccess.AsNoTracking().FirstOrDefaultAsync(a => a.UserId == userId, ct);
            var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct);
            if (target is null || user?.Email is null || !access.CanManage(target.Role, target.AllLocations, target.LocationIds))
            {
                return TypedResults.NotFound();
            }

            if (userId == access.UserId)
            {
                return Forbidden("Den eigenen Anmeldelink stellt eine andere Person mit Verwaltungsrecht aus.");
            }

            // Mit dem Link lässt sich das Konto übernehmen; deshalb nicht mehr Rechte, als die Person selbst vergeben darf.
            if (!access.Covers(target.Role, target.AmountReports))
            {
                return Forbidden("Diese Person hat Rechte, die du selbst nicht hast. Den Anmeldelink stellt jemand mit diesen Rechten aus.");
            }

            var now = time.GetUtcNow();
            var employee = await db.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.UserId == userId, ct);
            if (!target.IsActive || target.ExpiresAt <= now || employee is { IsActive: false })
            {
                return Forbidden("Der Zugang ist gesperrt oder beendet. Zuerst den Zugang wieder freigeben.");
            }

            var email = user.Email.ToLowerInvariant();

            var token = NewToken();
            var invitation = new Invitation
            {
                TokenHash = Hash(token),
                Email = email,
                DisplayName = user.DisplayName,
                Role = target.Role,
                AllLocations = target.AllLocations,
                LocationIds = [.. target.LocationIds],
                EmployeeId = employee?.Id,
                AmountReports = target.AmountReports,
                PlainReports = target.PlainReports,
                AcceptedByUserId = userId,
                CreatedByUserId = access.UserId,
                CreatedAt = now,
                ExpiresAt = now + SignInLinkLifetime,
            };
            await db.Invitations.Where(i => i.Email == email && i.AcceptedAt == null && i.RevokedAt == null)
                .ExecuteUpdateAsync(s => s.SetProperty(i => i.RevokedAt, now), ct);
            db.Invitations.Add(invitation);
            await db.SaveChangesAsync(ct);
            issued = (invitation, token);
            return null;
        }, Outdated(), ct, r => r is null);
        if (issued is not var (invitation, token))
        {
            return checkedResult is ProblemHttpResult problem ? problem : TypedResults.NotFound();
        }

        var link = LinkFor(online.Value, token);
        var mailSent = SpaMailSender.CanDeliver(shared, []);
        if (mailSent)
        {
            await SendSignInLinkMailAsync(bus, db, tenants, invitation, link, ct);
        }

        return TypedResults.Created($"/api/staff/invitations/{invitation.Id}", new InvitationCreated(ToDto(invitation), token, link, mailSent));
    }

    private static ProblemHttpResult Forbidden(string detail) =>
        TypedResults.Problem(statusCode: StatusCodes.Status403Forbidden, title: "Keine Berechtigung.", detail: detail);

    private static string NewToken() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static string LinkFor(OnlineBookingOptions online, string token) =>
        $"{online.PublicUrl.TrimEnd('/')}/anmelden/?einladung={Uri.EscapeDataString(token)}";

    private static Task<string> SpaNameAsync(AispaDbContext db, TenantContext tenants, CancellationToken ct) =>
        // Tenant hat keinen Mandantenfilter: ohne Where stünde hier der Name irgendeines Spas.
        db.Tenants.AsNoTracking().Where(t => t.Id == tenants.TenantId).Select(t => t.Name).FirstAsync(ct);

    private static async Task SendSignInLinkMailAsync(
        IMessageBus bus, AispaDbContext db, TenantContext tenants, Invitation invitation, string link, CancellationToken ct)
    {
        var spa = await SpaNameAsync(db, tenants, ct);
        await bus.PublishAsync(new SendMail(new OutgoingMail(invitation.Email,
            $"Neuer Anmeldelink für {spa}",
            $"""
            Hallo {invitation.DisplayName},

            für deinen Zugang bei {spa} wurde ein neuer Anmeldelink ausgestellt.

            Mit diesem Link legst du einen neuen Passkey an und meldest dich an:
            {link}

            Der Link gilt 24 Stunden und nur einmal. Beim Einlösen gelten bisherige Passkeys und die PIN nicht mehr.
            Du hast keinen Link erwartet? Dann sag deiner Leitung Bescheid.
            """,
            FromName: spa)));
    }

    /// <summary>Schickt die Einladung über die Queue (nie im HTTP-Aufruf) an die eingeladene Adresse.</summary>
    private static async Task SendInvitationMailAsync(
        IMessageBus bus, AispaDbContext db, TenantContext tenants, Invitation invitation, string link, CancellationToken ct)
    {
        var spa = await SpaNameAsync(db, tenants, ct);
        await bus.PublishAsync(new SendMail(new OutgoingMail(invitation.Email,
            $"Einladung zu {spa}",
            $"""
            Hallo {invitation.DisplayName},

            du wurdest zu AISPA Studio bei {spa} eingeladen, als {RoleLabel(invitation.Role)}.

            Mit diesem Link legst du deinen Passkey an und meldest dich an:
            {link}

            Der Link gilt 7 Tage und nur einmal.
            """,
            FromName: spa)));
    }

    private static string RoleLabel(StaffRole role) => role switch
    {
        StaffRole.Owner => "Inhaber:in",
        StaffRole.GeneralManager => "Manager:in",
        StaffRole.Manager => "Standortleitung",
        StaffRole.Reception => "Rezeption",
        StaffRole.Therapist => "Therapeut:in",
        StaffRole.Backoffice => "Backoffice",
        _ => role.ToString(),
    };

    /// <summary>
    /// Einzelplatz-Betrieb (ADR 0041): Zugang mit Benutzername und Startpasswort anlegen und Passwort zurücksetzen.
    /// Das Startpasswort muss die Person bei der ersten Anmeldung ändern.
    /// </summary>
    private static void MapStandaloneAccounts(RouteGroupBuilder staff)
    {
        var group = staff.MapGroup("").RequireHosting(standalone: true);

        group.MapPost("/accounts", (StaffAccountInput input, ClaimsPrincipal principal, AccessService accessService, AispaDbContext db,
                TenantContext tenants, UserManager<AispaUser> users, TimeProvider time, CancellationToken ct) =>
                SessionStamp.UnderAccessLockAsync<Results<Created<StaffMemberDto>, ValidationProblem, ProblemHttpResult>>(
                    db, tenants.TenantId!.Value, accessService, principal, AccessRight.ManageStaff, [], async access =>
            {
                var errors = await ValidateAsync(access, input.Role, input.AllLocations, input.LocationIds, input.EmployeeId, null, input.AmountReports && Roles.CanBeGranted(input.Role), db, ct);
                errors.Require(nameof(input.DisplayName), input.DisplayName);
                errors.Require(nameof(input.UserName), input.UserName);
                CheckExpiry(errors, input.Role, input.ExpiresAt, null, time.GetUtcNow());
                CheckOwnExpiry(errors, access, input.ExpiresAt, nameof(input.ExpiresAt));
                var amountReports = input.AmountReports && Roles.CanBeGranted(input.Role);
                CheckAmountReports(errors, access, amountReports, false);
                var plainReports = PlainReportsOf(input.Role, input.PlainReports);
                if (errors.Any)
                {
                    return errors.Problem();
                }

                var user = new AispaUser { UserName = input.UserName.Trim(), DisplayName = input.DisplayName.Trim(), MustChangePassword = true };
                var created = await users.CreateAsync(user, input.Password ?? "");
                if (!created.Succeeded)
                {
                    return StandaloneAuth.Problem(created);
                }

                db.StaffAccess.Add(new StaffAccess
                {
                    UserId = user.Id,
                    Role = input.Role,
                    AllLocations = input.AllLocations,
                    LocationIds = input.AllLocations ? [] : [.. input.LocationIds.Distinct()],
                    ExpiresAt = input.Role == StaffRole.Owner ? null : input.ExpiresAt,
                    AmountReports = amountReports,
                    PlainReports = plainReports,
                    UpdatedAt = time.GetUtcNow(),
                });
                await LinkEmployeeAsync(db, user.Id, input.EmployeeId, ct);
                await db.SaveChangesAsync(ct);

                return TypedResults.Created($"/api/staff/{user.Id}", new StaffMemberDto(user.Id, "", user.DisplayName, input.Role, input.AllLocations,
                    input.AllLocations ? [] : [.. input.LocationIds.Distinct()], input.EmployeeId, true, 0,
                    input.Role == StaffRole.Owner ? null : input.ExpiresAt, user.UserName, true, amountReports, plainReports));
            }, Outdated(), ct, r => r.Result is Created<StaffMemberDto>))
            .DenyInQuickSwitchSession()
            .WithName("CreateStaffAccount")
            .WithSummary("Einzelplatz-Betrieb: legt einen Zugang mit Benutzername und Startpasswort an. Die Person ändert das Passwort bei der ersten Anmeldung.");

        group.MapPost("/{userId}/password", (string userId, PasswordReset reset, ClaimsPrincipal principal, AccessService accessService,
                AispaDbContext db, TenantContext tenants, UserManager<AispaUser> users, CancellationToken ct) =>
                SessionStamp.UnderAccessLockAsync<Results<NoContent, ValidationProblem, NotFound, ProblemHttpResult>>(
                    db, tenants.TenantId!.Value, accessService, principal, AccessRight.ManageStaff, [userId], async access =>
            {
                var target = await db.StaffAccess.AsNoTracking().FirstOrDefaultAsync(a => a.UserId == userId, ct);
                var user = await users.FindByIdAsync(userId);
                if (target is null || user is null || !access.CanManage(target.Role, target.AllLocations, target.LocationIds))
                {
                    return TypedResults.NotFound();
                }

                if (userId == access.UserId)
                {
                    return Forbidden("Das eigene Passwort änderst du über „Passwort ändern“.");
                }

                // Mit dem neuen Passwort lässt sich das Konto übernehmen.
                if (!access.Covers(target.Role, target.AmountReports))
                {
                    return Forbidden("Diese Person hat Rechte, die du selbst nicht hast. Das neue Startpasswort vergibt jemand mit diesen Rechten.");
                }

                var result = await users.RemovePasswordAsync(user);
                if (result.Succeeded)
                {
                    result = await users.AddPasswordAsync(user, reset.NewPassword ?? "");
                }

                if (!result.Succeeded)
                {
                    return StandaloneAuth.Problem(result);
                }

                user.MustChangePassword = true;
                await users.UpdateAsync(user);
                // Sperre nach Fehlversuchen aufheben und laufende Anmeldungen beenden: das alte Passwort gilt nicht mehr.
                await users.ResetAccessFailedCountAsync(user);
                await users.SetLockoutEndDateAsync(user, null);
                await users.UpdateSecurityStampAsync(user);
                // Die bisherige PIN gilt nicht weiter am Empfangsgerät; die Person legt sie neu fest.
                await db.Set<StaffPin>().Where(p => p.UserId == userId).ExecuteDeleteAsync(ct);
                return TypedResults.NoContent();
            }, Outdated(), ct, r => r.Result is NoContent))
            .DenyInQuickSwitchSession()
            .WithName("ResetStaffPassword")
            .WithSummary("Einzelplatz-Betrieb: neues Startpasswort für eine Person, die ihres vergessen hat; sie ändert es bei der nächsten Anmeldung.");
    }

    /// <summary>Ohne Anmeldung erreichbar: der Link selbst ist der Nachweis.</summary>
    private static void MapAcceptance(IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/auth/invitations").WithTags("Anmeldung").RequireHosting(standalone: false);

        group.MapGet("/{token}", async Task<Results<Ok<InvitationPreview>, NotFound>> (
                string token, AispaDbContext db, TenantContext tenants, TimeProvider time, CancellationToken ct) =>
            {
                var invitation = await FindOpenAsync(db, token, time, ct);
                if (invitation is null)
                {
                    return TypedResults.NotFound();
                }

                tenants.Use(db.TenantOf(invitation));

                var names = invitation.AllLocations
                    ? ["Alle Standorte"]
                    : await db.Locations.Where(l => invitation.LocationIds.Contains(l.Id)).OrderBy(l => l.Name).Select(l => l.Name).ToListAsync(ct);
                return TypedResults.Ok(new InvitationPreview(invitation.Email, invitation.DisplayName, invitation.Role, names, invitation.ExpiresAt,
                    RenewsSignIn: invitation.AcceptedByUserId is not null));
            })
            .WithName("GetInvitation")
            .WithSummary("Zeigt, wofür eine Einladung gilt. 404, wenn sie abgelaufen, zurückgezogen oder schon angenommen ist.");

        group.MapPost("/{token}/accept", async Task<Results<Ok<CurrentUser>, NotFound, ValidationProblem>> (
                string token, AispaDbContext db, UserManager<AispaUser> users, SignInManager<AispaUser> signIn,
                AccessService accessService, TenantContext tenants, TimeProvider time, CancellationToken ct) =>
            {
                var invitation = await FindOpenAsync(db, token, time, ct);
                if (invitation is null)
                {
                    return TypedResults.NotFound();
                }

                // Ohne Anmeldung gibt es noch keinen Mandanten; er kommt aus der Einladung.
                tenants.Use(db.TenantOf(invitation));

                var spaId = db.TenantOf(invitation);
                if (invitation.AcceptedByUserId is { } userId)
                {
                    var existing = await SessionStamp.UnderLockAsync(db, spaId, [userId], async () =>
                        await FindOpenAsync(db, token, time, ct) is not null
                        && await users.FindByIdAsync(userId) is { } account
                        && await RenewSignInAsync(db, users, invitation, account, time, ct)
                            ? account
                            : null, ct, account => account is not null);
                    if (existing is null)
                    {
                        return TypedResults.NotFound();
                    }

                    await signIn.SignInAsync(existing, isPersistent: false);
                    return TypedResults.Ok(await accessService.ToCurrentUserAsync(existing, users, ct));
                }

                // Konto, Zugang und „angenommen“ gemeinsam oder gar nicht, unter der Sperre je Spa wie Sperren, Austritt und Herabstufen.
                AispaUser? user = null;
                var result = await SessionStamp.UnderLockAsync<IdentityResult?>(db, spaId, [], async () =>
                {
                    if (await FindOpenAsync(db, token, time, ct) is not { } open)
                    {
                        return null;
                    }

                    user = new AispaUser { UserName = open.Email, Email = open.Email, DisplayName = open.DisplayName };
                    var created = await users.CreateAsync(user);
                    if (!created.Succeeded)
                    {
                        return created;
                    }

                    var now = time.GetUtcNow();
                    db.StaffAccess.Add(new StaffAccess
                    {
                        UserId = user.Id,
                        Role = open.Role,
                        AllLocations = open.AllLocations,
                        LocationIds = open.LocationIds,
                        ExpiresAt = open.AccessExpiresAt,
                        AmountReports = open.AmountReports,
                        PlainReports = open.PlainReports,
                        UpdatedAt = now,
                    });
                    await LinkEmployeeAsync(db, user.Id, open.EmployeeId, ct);
                    await db.SaveChangesAsync(ct);
                    // Bedingt: Wurde die Einladung inzwischen zurückgezogen, wird alles zurückgerollt.
                    return await db.Invitations.Where(i => i.Id == open.Id && i.AcceptedAt == null && i.RevokedAt == null)
                        .ExecuteUpdateAsync(s => s.SetProperty(i => i.AcceptedAt, now).SetProperty(i => i.AcceptedByUserId, user.Id), ct) > 0
                        ? created
                        : null;
                }, ct, r => r?.Succeeded == true);
                if (result is null)
                {
                    return TypedResults.NotFound();
                }

                if (!result.Succeeded)
                {
                    return TypedResults.ValidationProblem(result.Errors.ToDictionary(e => e.Code, e => new[] { e.Description }));
                }

                // Angemeldet, damit gleich im Anschluss der Passkey angelegt werden kann.
                await signIn.SignInAsync(user!, isPersistent: false);
                return TypedResults.Ok(await accessService.ToCurrentUserAsync(user!, users, ct));
            })
            .RequireSameOrigin()
            .WithName("AcceptInvitation")
            .WithSummary("Legt das Konto an und meldet an. Danach im selben Schritt einen Passkey hinzufügen.");
    }

    /// <summary>
    /// Löst einen Anmeldelink ein: Das Gerät kann verloren oder in fremder Hand sein, deshalb entfallen Passkeys, PIN und offene
    /// Codes für die Windows-App, und der neue Sicherheitsstempel beendet laufende Anmeldungen. <c>false</c>, wenn der Link eben
    /// schon eingelöst wurde.
    /// </summary>
    private static async Task<bool> RenewSignInAsync(
        AispaDbContext db, UserManager<AispaUser> users, Invitation invitation, AispaUser user, TimeProvider time, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        // In einer Anweisung: Von gleichzeitigen Anfragen löst nur eine den Link ein.
        if (await db.Invitations.Where(i => i.Id == invitation.Id && i.AcceptedAt == null && i.RevokedAt == null)
                .ExecuteUpdateAsync(s => s.SetProperty(i => i.AcceptedAt, now), ct) == 0)
        {
            return false;
        }

        // Kein anderer Link dieses Kontos überlebt das Einlösen.
        await db.Invitations.Where(i => i.AcceptedByUserId == user.Id && i.AcceptedAt == null && i.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.RevokedAt, now), ct);
        await db.UserPasskeys.Where(p => p.UserId == user.Id).ExecuteDeleteAsync(ct);
        await db.Set<StaffPin>().Where(p => p.UserId == user.Id).ExecuteDeleteAsync(ct);
        await db.Set<DeviceSignInCode>().Where(c => c.UserId == user.Id).ExecuteDeleteAsync(ct);
        return (await users.UpdateSecurityStampAsync(user)).Succeeded;
    }

    private const string MissingRights = "Du kannst nur Rechte vergeben, die du selbst hast.";

    /// <summary>
    /// Vergibt die Änderung etwas, das die Person bisher nicht hatte: neue Rechte, weitere Standorte, eine längere Befristung oder das
    /// Freigeben eines gesperrten oder abgelaufenen Zugangs. Sperren und Einschränken gehen immer.
    /// </summary>
    private static bool Widens(StaffAccess before, StaffAccessInput after, bool amountReports, DateTimeOffset now)
    {
        var active = before.IsActive && (before.ExpiresAt is not { } end || end > now);
        // Auch ein gesperrter Zugang bekommt nichts, was die Person nicht vergeben darf: Wer später freigibt, übersähe es.
        return (after.IsActive && !active)
            || Roles.RightsOf(after.Role, amountReports).Except(Roles.RightsOf(before.Role, before.AmountReports)).Any()
            || (!before.AllLocations && (after.AllLocations || (after.LocationIds ?? []).Except(before.LocationIds).Any()))
            || (before.ExpiresAt is { } old && (after.ExpiresAt is not { } later || later > old));
    }

    /// <summary>Nimmt die Änderung etwas weg: Sperre, Rechte, Standorte oder Zeit.</summary>
    private static bool Narrows(StaffAccess before, StaffAccessInput after, bool amountReports) =>
        (before.IsActive && !after.IsActive)
        || Roles.RightsOf(before.Role, before.AmountReports).Except(Roles.RightsOf(after.Role, amountReports)).Any()
        || (!after.AllLocations && (before.AllLocations || before.LocationIds.Except(after.LocationIds ?? []).Any()))
        || (after.ExpiresAt is { } later && (before.ExpiresAt is not { } old || later < old));

    private static void CheckOwnExpiry(Errors errors, UserAccess access, DateTimeOffset? requested, string field) =>
        errors.Check(access.ExpiresAt is not { } own || requested <= own, field,
            "Dein eigener Zugang ist befristet. Bitte höchstens bis zu seinem Ende befristen.");

    public static Task<bool> HasOtherOwnerAsync(AispaDbContext db, string userId, CancellationToken ct) =>
        db.StaffAccess.AnyAsync(a => a.UserId != userId && a.Role == StaffRole.Owner && a.IsActive, ct);

    public const string LastOwner = "Mindestens ein aktiver Inhaber-Zugang muss bleiben.";

    private static ProblemHttpResult Outdated() => Forbidden("Dein Zugang hat sich inzwischen geändert. Bitte die Ansicht neu laden.");

    /// <summary>Gemeinsame Prüfung für Einladung und Änderung: darf die Person diese Rolle an diesen Standorten vergeben?</summary>
    private static async Task<Errors> ValidateAsync(UserAccess access, StaffRole role, bool allLocations, IReadOnlyList<Guid>? locationIds,
        Guid? employeeId, string? userId, bool amountReports, AispaDbContext db, CancellationToken ct)
    {
        var errors = new Errors();
        var ids = (locationIds ?? []).Distinct().ToList();
        errors.Check(Enum.IsDefined(role), nameof(StaffAccessInput.Role), "Unbekannte Rolle.");
        errors.Check(allLocations || ids.Count > 0, nameof(StaffAccessInput.LocationIds), "Mindestens einen Standort wählen.");
        errors.Check(allLocations || await db.Locations.CountAsync(l => ids.Contains(l.Id), ct) == ids.Count,
            nameof(StaffAccessInput.LocationIds), "Unbekannter Standort.");
        errors.Check(access.CanManage(role, allLocations, ids), nameof(StaffAccessInput.Role),
            access.IsOwner ? "Nicht erlaubt." : Roles.IsOwnerLevel(role)
                ? "Inhaber- und Manager-Zugänge legt nur der Inhaber an, ändert und entfernt sie."
                : "Du vergibst Rollen nur für deine eigenen Standorte.");
        // Beim Ändern zählt erst, was dazukommt (UpdateStaffAccess); beim Anlegen und Einladen alles.
        errors.Check(userId is not null || !Enum.IsDefined(role) || access.Covers(role, amountReports),
            nameof(StaffAccessInput.Role), MissingRights);
        errors.Check(role != StaffRole.Therapist || employeeId is not null, nameof(StaffAccessInput.EmployeeId),
            "Für Therapeut:innen bitte die Person im Team wählen, damit ihre eigenen Termine erkannt werden.");
        // Buchhaltung und Lohnverrechnung (Exporte, Lohn) gelten fürs ganze Unternehmen, nicht für einzelne Standorte.
        errors.Check(role != StaffRole.Backoffice || allLocations, nameof(StaffAccessInput.AllLocations),
            "Das Backoffice arbeitet für alle Standorte.");
        if (employeeId is { } id)
        {
            var employee = await db.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.Id == id && e.IsActive, ct);
            errors.Check(employee is not null, nameof(StaffAccessInput.EmployeeId), "Unbekannte Person im Team.");
            errors.Check(employee?.UserId is null || employee.UserId == userId, nameof(StaffAccessInput.EmployeeId),
                "Diese Person im Team hat schon einen eigenen Zugang.");
        }

        return errors;
    }

    /// <summary>Das Recht „Berichte mit Beträgen“ vergeben und entziehen nur Inhaber und Manager: sonst könnte sich eine Standortleitung die Umsätze selbst freigeben.</summary>
    private static void CheckAmountReports(Errors errors, UserAccess access, bool requested, bool current) =>
        errors.Check(requested == current || access.IsOwnerLevel, nameof(StaffAccessInput.AmountReports),
            "Das Recht „Berichte mit Beträgen“ vergibt oder entzieht nur der Inhaber oder ein Manager.");

    /// <summary>
    /// „Auswertungen ohne Beträge“ im Assistenten lässt sich nur der Rolle Therapeut:in abschalten (Ä55); bei den anderen Rollen bleibt es an und wird nicht anders gespeichert. Wer den Zugang
    /// verwalten darf (Inhaber, Manager, Standortleitung für ihre Standorte), darf es auch umstellen: es gibt dabei keine Beträge freizugeben.
    /// </summary>
    private static bool PlainReportsOf(StaffRole role, bool requested) => role != StaffRole.Therapist || requested;

    private static async Task LinkEmployeeAsync(AispaDbContext db, string userId, Guid? employeeId, CancellationToken ct)
    {
        // Sofort ausgeführt, damit der eindeutige Index auf UserId beim Umhängen nicht kurz zwei Einträge sieht.
        await db.Employees.Where(e => e.UserId == userId && e.Id != employeeId)
            .ExecuteUpdateAsync(s => s.SetProperty(e => e.UserId, (string?)null), ct);

        if (employeeId is { } id && await db.Employees.FirstOrDefaultAsync(e => e.Id == id, ct) is { } employee)
        {
            employee.UserId = userId;
        }
    }

    private static async Task<Invitation?> FindOpenAsync(AispaDbContext db, string token, TimeProvider time, CancellationToken ct)
    {
        var hash = Hash(token);
        var now = time.GetUtcNow();
        var open = await db.Invitations.IgnoreQueryFilters().FirstOrDefaultAsync(i => i.TokenHash == hash && i.AcceptedAt == null && i.RevokedAt == null && i.ExpiresAt > now
            && !db.Employees.Any(e => e.Id == i.EmployeeId && !e.IsActive)
            // Ein Anmeldelink gilt nur, solange der Zugang besteht: nicht für Gesperrte oder Abgelaufene.
            && (i.AcceptedByUserId == null || db.StaffAccess.IgnoreQueryFilters()
                .Any(a => a.UserId == i.AcceptedByUserId && a.IsActive && (a.ExpiresAt == null || a.ExpiresAt > now))), ct);
        if (open is null || !await IssuerStillMayAsync(db, open, now, ct))
        {
            return null;
        }

        if (open.AcceptedByUserId is not { } userId)
        {
            return open;
        }

        // Ein Anmeldelink gilt nur für den Zugang, wie er beim Ausstellen war, auch wenn sein Widerruf verpasst wurde.
        var access = await db.StaffAccess.IgnoreQueryFilters().AsNoTracking().FirstAsync(a => a.UserId == userId, ct);
        return access.Role == open.Role && access.AllLocations == open.AllLocations && access.LocationIds.ToHashSet().SetEquals(open.LocationIds)
            && access.AmountReports == open.AmountReports && access.PlainReports == open.PlainReports
            ? open
            : null;
    }

    /// <summary>Ein Zugang gilt nur, solange die ausstellende Person aktiv ist und ihn selbst noch vergeben dürfte.</summary>
    private static async Task<bool> IssuerStillMayAsync(AispaDbContext db, Invitation open, DateTimeOffset now, CancellationToken ct)
    {
        var issuer = await db.StaffAccess.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(
            a => a.UserId == open.CreatedByUserId && a.IsActive && (a.ExpiresAt == null || a.ExpiresAt > now), ct);
        if (issuer is null)
        {
            return false;
        }

        var may = new UserAccess(issuer.UserId, issuer.Role, issuer.AllLocations, issuer.LocationIds.ToHashSet(), null, issuer.AmountReports);
        return may.CanManage(open.Role, open.AllLocations, open.LocationIds) && may.Covers(open.Role, open.AmountReports)
            && (open.AcceptedByUserId is not null || issuer.ExpiresAt is not { } end || open.AccessExpiresAt <= end);
    }

    private static byte[] Hash(string token) => SHA256.HashData(Encoding.UTF8.GetBytes(token));

    private static InvitationDto ToDto(Invitation i) =>
        new(i.Id, i.Email, i.DisplayName, i.Role, i.AllLocations, i.LocationIds, i.EmployeeId, i.CreatedAt, i.ExpiresAt, i.AccessExpiresAt, i.AmountReports, i.PlainReports);

    /// <summary>
    /// Befristung: Inhaber nie (sonst kann sich das Spa aussperren), sonst höchstens zwei Jahre. Ein neuer Zeitpunkt muss in der Zukunft liegen;
    /// eine schon abgelaufene Befristung darf unverändert gespeichert werden.
    /// </summary>
    private static void CheckExpiry(Errors errors, StaffRole role, DateTimeOffset? expiresAt, DateTimeOffset? current, DateTimeOffset now)
    {
        if (expiresAt is not { } at)
        {
            return;
        }

        errors.Check(role != StaffRole.Owner, nameof(StaffAccessInput.ExpiresAt), "Inhaber-Zugänge sind nicht befristet.");
        errors.Check(at == current || at > now, nameof(StaffAccessInput.ExpiresAt), "Das Ende der Befristung muss in der Zukunft liegen.");
        errors.Check(at <= now.AddYears(2), nameof(StaffAccessInput.ExpiresAt), "Höchstens zwei Jahre befristen; länger bitte unbefristet.");
    }
}
