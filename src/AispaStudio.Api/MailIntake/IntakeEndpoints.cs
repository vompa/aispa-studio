using System.Security.Cryptography;
using System.Text;
using AispaStudio.Api.Access;
using AispaStudio.Api.Data;
using AispaStudio.Api.MailIntake.Channels;
using AispaStudio.Api.Scheduling;
using AispaStudio.Api.System;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MimeKit;
using Npgsql;
using Wolverine;
using Wolverine.Attributes;

namespace AispaStudio.Api.MailIntake;

/// <summary>Abschnitt <c>Operator</c>: Zugang des Betreibers für Aufgaben über alle Spas (z. B. Nummern zuordnen). Ohne Schlüssel gibt es die Endpunkte nicht.</summary>
public sealed class OperatorOptions
{
    public const string Section = "Operator";

    public string? ApiKey { get; set; }
}

/// <summary>Nachricht in der Queue: ein Postfach (oder alle) eines Spas sofort prüfen (Knopf „Jetzt prüfen“).</summary>
public sealed record CheckSpaMailbox(Guid TenantId, Guid? MailboxId = null);

public static class CheckSpaMailboxHandler
{
    // Länger als die Zeitgrenze je Postfach samt Warten auf den laufenden Takt; Wolverine bräche sonst nach 60 s ab.
    [MessageTimeout(300)]
    public static async Task Handle(CheckSpaMailbox message, IServiceScopeFactory scopes, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<MailboxPoller>().CheckSpaMailboxAsync(message.TenantId, message.MailboxId, ct);
    }
}

/// <summary>Postfächer und Nummern eines Spas; Zuordnung der Nummern durch den Betreiber.</summary>
internal static class IntakeEndpoints
{
    private const string UniqueViolation = "23505";

    public static IEndpointRouteBuilder MapIntakeEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/intake").WithTags("Terminannahme").RequirePermission(AccessRight.ManageOrganization);

        group.MapGet("/mailboxes", (ISpaMailboxService mailboxes, CancellationToken ct) => mailboxes.ListAsync(ct))
            .WithName("ListSpaMailboxes")
            .WithSummary("Postfächer des Spas für die Terminannahme nach Bezeichnung, ohne Passwörter.");

        group.MapPost("/mailboxes", async Task<Results<Created<SpaMailboxDto>, ValidationProblem>> (
                SpaMailboxInput input, ISpaMailboxService mailboxes, CancellationToken ct) =>
            {
                var result = await mailboxes.CreateAsync(input, ct);
                return result.Box is { } box
                    ? TypedResults.Created($"/api/intake/mailboxes/{box.Id}", box)
                    : result.Errors!.Problem();
            })
            .WithName("CreateSpaMailbox")
            .WithSummary("Postfach einrichten; abgerufen wird beim nächsten Durchlauf. Mit SendReplies gehen Antworten und Erinnerungen aus diesem Postfach.");

        group.MapPut("/mailboxes/{mailboxId:guid}", async Task<Results<Ok<SpaMailboxDto>, ValidationProblem, NotFound>> (
                Guid mailboxId, SpaMailboxInput input, ISpaMailboxService mailboxes, CancellationToken ct) =>
            {
                var result = await mailboxes.UpdateAsync(mailboxId, input, ct);
                if (result.Errors is { } errors)
                {
                    return errors.Problem();
                }

                return result.Box is { } box ? TypedResults.Ok(box) : TypedResults.NotFound();
            })
            .WithName("UpdateSpaMailbox")
            .WithSummary("Postfach ändern. Passwort leer lassen, um es zu behalten.");

        group.MapDelete("/mailboxes/{mailboxId:guid}", async Task<Results<NoContent, NotFound>> (
                Guid mailboxId, ISpaMailboxService mailboxes, CancellationToken ct) =>
                await mailboxes.DeleteAsync(mailboxId, ct) ? TypedResults.NoContent() : TypedResults.NotFound())
            .WithName("DeleteSpaMailbox")
            .WithSummary("Postfach entfernen. Bereits eingegangene Nachrichten bleiben im Posteingang.");

        group.MapPost("/mailboxes/{mailboxId:guid}/check", async Task<Results<Accepted, NotFound>> (
                Guid mailboxId, ISpaMailboxService mailboxes, CancellationToken ct) =>
                await mailboxes.RequestCheckAsync(mailboxId, ct) ? TypedResults.Accepted((string?)null) : TypedResults.NotFound())
            .WithName("CheckSpaMailbox")
            .WithSummary("Dieses Postfach jetzt abrufen und, wenn es selbst versendet, die Anmeldung zum Versand prüfen. Das Ergebnis steht danach "
                + "beim Postfach (LastCheckedAt, LastError, LastSendError). "
                + "Ein ausgeschaltetes Postfach wird nicht abgerufen: geprüft werden Verbindung, Anmeldung und Versand, gesucht wird nur die Testmail.");

        group.MapPost("/mailboxes/check", async Task<Results<Accepted, NotFound>> (ISpaMailboxService mailboxes, CancellationToken ct) =>
                await mailboxes.RequestCheckAsync(null, ct) ? TypedResults.Accepted((string?)null) : TypedResults.NotFound())
            .WithName("CheckAllSpaMailboxes")
            .WithSummary("Alle eingeschalteten Postfächer jetzt abrufen; das Ergebnis steht danach beim jeweiligen Postfach.");

        group.MapPost("/mailboxes/{mailboxId:guid}/test-mail", async Task<Results<Accepted, NotFound>> (
                Guid mailboxId, ISpaMailboxService mailboxes, CancellationToken ct) =>
                await mailboxes.RequestTestMailAsync(mailboxId, ct) ? TypedResults.Accepted((string?)null) : TypedResults.NotFound())
            .WithName("SendSpaMailboxTestMail")
            .WithSummary("Testmail vom Postfach an seine eigene Adresse senden. Der Abruf erkennt sie und übernimmt sie nicht in den Posteingang; "
                + "der Stand steht beim Postfach (LastTestMail). "
                + "Geht auch ausgeschaltet. Aus der Testmail wird der Server des Anbieters gelernt (AuthServerId).");

        group.MapPut("/mailboxes/{mailboxId:guid}/enabled", async Task<Results<Ok<SpaMailboxDto>, NotFound>> (
                Guid mailboxId, MailboxEnabledInput input, ISpaMailboxService mailboxes, CancellationToken ct) =>
                await mailboxes.SetEnabledAsync(mailboxId, input.Enabled, ct) is { } box ? TypedResults.Ok(box) : TypedResults.NotFound())
            .WithName("SetSpaMailboxEnabled")
            .WithSummary("Abruf eines Postfachs ein- oder ausschalten, ohne die übrigen Angaben zu ändern.");

        group.MapGet("/mailboxes/alerts", async (ISpaMailboxService mailboxes, AccessService accessService, CancellationToken ct) =>
                (await accessService.CurrentAsync(ct))!.Has(AccessRight.ManageOrganization)
                    ? await mailboxes.AlertsAsync(ct)
                    : await mailboxes.PlainAlertsAsync(ct))
            .AlsoAllow(AccessRight.Book, insteadOf: AccessRight.ManageOrganization)
            .WithName("ListSpaMailboxAlerts")
            .WithSummary("Meldungen für die Seitenleiste „Meldungen“: seit mehr als zehn Minuten kein Abruf, Anmeldung abgelehnt, Versand zweimal hintereinander gescheitert, auffällig lange keine Mail; bei WhatsApp-Verbindungen Sendefehler und abgewiesene Nachrichten. "
                + "Wer nur das Buchungsrecht hat, bekommt je Störung einen Satz ohne Aktion (CanManage=false).");

        group.MapGet("/mail-providers", () => MailProviders.All)
            .WithName("ListMailProviders")
            .WithSummary("Vorbelegung der Serverfelder je Anbieter; der erste Eintrag ist der eigene Server ohne Werte.");

        MapWhatsAppAccounts(group);

        group.MapGet("/routes", async (AispaDbContext db, CancellationToken ct) =>
                await db.IntakeRoutes.AsNoTracking().OrderBy(r => r.Channel).ThenBy(r => r.Address)
                    .Select(r => new IntakeRouteDto(r.Id, r.Channel, r.Address, r.SenderId)).ToListAsync(ct))
            .WithName("ListIntakeRoutes")
            .WithSummary("Nummern und Adressen, über die Gäste dieses Spa erreichen. Vergeben vom Betreiber.");

        MapOperator(routes);
        return routes;
    }

    private static void MapWhatsAppAccounts(RouteGroupBuilder group)
    {
        group.MapGet("/whatsapp-accounts", (IWhatsAppAccountService accounts, CancellationToken ct) => accounts.ListAsync(ct))
            .WithName("ListWhatsAppAccounts")
            .WithSummary("WhatsApp-Verbindungen des Spas nach Bezeichnung, ohne Zugangstoken und Geheimnisse.");

        group.MapPost("/whatsapp-accounts", async Task<Results<Created<WhatsAppAccountDto>, ValidationProblem>> (
                WhatsAppAccountInput input, IWhatsAppAccountService accounts, CancellationToken ct) =>
            {
                var result = await accounts.CreateAsync(input, ct);
                return result.Account is { } account
                    ? TypedResults.Created($"/api/intake/whatsapp-accounts/{account.Id}", account)
                    : result.Errors!.Problem();
            })
            .WithName("CreateWhatsAppAccount")
            .WithSummary("WhatsApp-Verbindung einrichten. Die Antwort nennt die Webhook-Adresse und bei Meta den Prüfschlüssel.");

        group.MapPut("/whatsapp-accounts/{accountId:guid}", async Task<Results<Ok<WhatsAppAccountDto>, ValidationProblem, NotFound>> (
                Guid accountId, WhatsAppAccountInput input, IWhatsAppAccountService accounts, CancellationToken ct) =>
            {
                var result = await accounts.UpdateAsync(accountId, input, ct);
                if (result.Errors is { } errors)
                {
                    return errors.Problem();
                }

                return result.Account is { } account ? TypedResults.Ok(account) : TypedResults.NotFound();
            })
            .WithName("UpdateWhatsAppAccount")
            .WithSummary("WhatsApp-Verbindung ändern. Zugangstoken und Geheimnisse leer lassen, um sie zu behalten.");

        group.MapDelete("/whatsapp-accounts/{accountId:guid}", async Task<Results<NoContent, NotFound>> (
                Guid accountId, IWhatsAppAccountService accounts, CancellationToken ct) =>
                await accounts.DeleteAsync(accountId, ct) ? TypedResults.NoContent() : TypedResults.NotFound())
            .WithName("DeleteWhatsAppAccount")
            .WithSummary("WhatsApp-Verbindung entfernen. Bereits eingegangene Nachrichten bleiben im Posteingang.");

        group.MapPost("/whatsapp-accounts/{accountId:guid}/check", async Task<Results<Accepted, NotFound>> (
                Guid accountId, IWhatsAppAccountService accounts, TenantContext tenants, IMessageBus bus, CancellationToken ct) =>
            {
                if (await accounts.FindAsync(accountId, ct) is null)
                {
                    return TypedResults.NotFound();
                }

                await bus.PublishAsync(new CheckWhatsAppAccount(tenants.TenantId!.Value, accountId));
                return TypedResults.Accepted((string?)null);
            })
            .WithName("CheckWhatsAppAccount")
            .WithSummary("Verbindung beim Anbieter prüfen. Das Ergebnis steht danach an der Verbindung.");

        group.MapPut("/whatsapp-accounts/{accountId:guid}/enabled", async Task<Results<Ok<WhatsAppAccountDto>, NotFound>> (
                Guid accountId, MailboxEnabledInput input, IWhatsAppAccountService accounts, CancellationToken ct) =>
                await accounts.SetEnabledAsync(accountId, input.Enabled, ct) is { } account ? TypedResults.Ok(account) : TypedResults.NotFound())
            .WithName("SetWhatsAppAccountEnabled")
            .WithSummary("WhatsApp-Verbindung ein- oder ausschalten, ohne die übrigen Angaben zu ändern.");
    }

    /// <summary>
    /// Betreiber: Spas ansehen und ihnen Nummern zuordnen (Oberfläche unter /betreiber/). Schlüssel in <c>X-Aispa-Operator-Key</c>;
    /// ohne <c>Operator:ApiKey</c> 404. Kein Anmelde-Cookie: der Betreiber gehört zu keinem Spa.
    /// </summary>
    private static void MapOperator(IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/operator").WithTags("Betreiber").AllowAnonymous()
            .AddEndpointFilter(async (context, next) =>
            {
                var key = context.HttpContext.RequestServices.GetRequiredService<IOptions<OperatorOptions>>().Value.ApiKey;
                if (string.IsNullOrEmpty(key))
                {
                    return Results.NotFound();
                }

                var given = context.HttpContext.Request.Headers["X-Aispa-Operator-Key"].ToString();
                return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(given), Encoding.UTF8.GetBytes(key))
                    ? await next(context)
                    : Results.StatusCode(StatusCodes.Status403Forbidden);
            });

        group.MapGet("/spas", async (AispaDbContext db, TimeProvider time, IOptions<MailIntakeOptions> intake, CancellationToken ct) =>
            {
                var now = time.GetUtcNow();
                // Dieselbe Regel wie beim Spa: ein einzelner Aussetzer zählt nicht.
                string? ProblemOf(SpaMailbox box) =>
                    MailboxHealth.ReceiveFailed(box, now, intake.Value.MailboxFailureGrace) ? box.LastError : box.LastSendError;
                var spas = await db.Tenants.AsNoTracking().OrderBy(t => t.Name).ToListAsync(ct);
                var locations = await db.Locations.IgnoreQueryFilters().AsNoTracking()
                    .GroupBy(l => EF.Property<Guid>(l, TenantModel.Property)).Select(g => new { TenantId = g.Key, Count = g.Count() })
                    .ToDictionaryAsync(g => g.TenantId, g => g.Count, ct);
                var boxes = (await db.SpaMailboxes.IgnoreQueryFilters().AsNoTracking()
                        .Select(b => new { Box = b, TenantId = EF.Property<Guid>(b, TenantModel.Property) }).ToListAsync(ct))
                    .GroupBy(b => b.TenantId).ToDictionary(g => g.Key, g => (
                        // Ein Fehler in irgendeinem eingeschalteten Postfach soll sichtbar sein.
                        Shown: g.Select(b => b.Box).OrderByDescending(b => b.Enabled).ThenBy(b => ProblemOf(b) is null)
                            .ThenBy(b => b.Name).First(),
                        Count: g.Count(),
                        Errors: g.Count(b => b.Box.Enabled && ProblemOf(b.Box) is not null)));
                var routesOf = (await db.IntakeRoutes.IgnoreQueryFilters().AsNoTracking()
                        .OrderBy(r => r.Channel).ThenBy(r => r.Address)
                        .Select(r => new { Route = r, TenantId = EF.Property<Guid>(r, TenantModel.Property) }).ToListAsync(ct))
                    .ToLookup(r => r.TenantId, r => new IntakeRouteDto(r.Route.Id, r.Route.Channel, r.Route.Address, r.Route.SenderId));
                return spas.Select(t =>
                {
                    var (box, count, errors) = boxes.GetValueOrDefault(t.Id);
                    return new OperatorSpaDto(t.Id, t.Name, t.Country, t.CreatedAt, locations.GetValueOrDefault(t.Id), box?.Address,
                        box?.Enabled == true, box?.LastCheckedAt, box is null ? null : ProblemOf(box), [.. routesOf[t.Id]], t.LockedAt, t.LockReason, t.Plan, count, errors);
                }).ToList();
            })
            .WithName("ListOperatorSpas")
            .WithSummary("Betreiber: alle Spas mit Standorten, Stand des eigenen Postfachs und zugeordneten Nummern.");

        group.MapGet("/routes", async (AispaDbContext db, CancellationToken ct) =>
                await db.IntakeRoutes.IgnoreQueryFilters().AsNoTracking().OrderBy(r => r.Address)
                    .Select(r => new OperatorIntakeRouteDto(r.Id, EF.Property<Guid>(r, TenantModel.Property), r.Channel, r.Address, r.SenderId))
                    .ToListAsync(ct))
            .WithName("ListOperatorRoutes")
            .WithSummary("Betreiber: alle zugeordneten Nummern und Adressen.");

        group.MapPost("/routes", async Task<Results<Created<OperatorIntakeRouteDto>, ValidationProblem, ProblemHttpResult>> (
            IntakeRouteInput input, AispaDbContext db, IWhatsAppAccountRepository whatsAppAccounts, TenantContext tenants,
            TimeProvider time, CancellationToken ct) =>
        {
            var address = IntakeRoutes.Normalize(input.Channel, input.Address ?? "");
            var errors = new Errors();
            errors.Check(input.Channel == BookingChannel.Email ? MailboxAddress.TryParse(address, out _) && address.Contains('@') : address.Length > 5,
                nameof(input.Address), input.Channel == BookingChannel.Email ? "Gültige Mailadresse." : "Nummer im Format +43…");
            errors.Check(input.Channel is not (BookingChannel.Treatwell or BookingChannel.Platform), nameof(input.Channel), "Buchungsportale kommen per Mail.");
            errors.Check(input.SenderId is null || input.SenderId.Length <= 100, nameof(input.SenderId), "Höchstens 100 Zeichen.");
            var plan = await db.Tenants.Where(t => t.Id == input.TenantId).Select(t => (SubscriptionPlan?)t.Plan).FirstOrDefaultAsync(ct);
            errors.Check(plan is not null, nameof(input.TenantId), "Unbekanntes Spa.");
            errors.Check(plan is not { } p || Plans.Includes(p, AppModule.BookingIntake), nameof(input.TenantId),
                "Die Terminannahme gehört zur Stufe „Spa Plus“; erst die Abo-Stufe ändern.");
            if (errors.Any)
            {
                return errors.Problem();
            }

            ProblemHttpResult Taken() => TypedResults.Problem("Diese Nummer bzw. Adresse ist schon einem Spa zugeordnet.",
                statusCode: StatusCodes.Status409Conflict, title: "Schon vergeben");

            if (await whatsAppAccounts.IsNumberConnectedElsewhereAsync(address, input.TenantId, ct))
            {
                return Taken();
            }

            tenants.Use(input.TenantId);
            var route = new IntakeRoute
            {
                Channel = input.Channel,
                Address = address,
                SenderId = string.IsNullOrWhiteSpace(input.SenderId) ? null : input.SenderId.Trim(),
                CreatedAt = time.GetUtcNow(),
            };
            db.IntakeRoutes.Add(route);
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: UniqueViolation })
            {
                return Taken();
            }

            return TypedResults.Created($"/api/operator/routes/{route.Id}",
                new OperatorIntakeRouteDto(route.Id, input.TenantId, route.Channel, route.Address, route.SenderId));
        })
            .WithName("CreateOperatorRoute")
            .WithSummary("Betreiber: Nummer oder Adresse einem Spa zuordnen. 409, wenn sie schon einem Spa gehört.");

        group.MapDelete("/routes/{routeId:guid}", async Task<Results<NoContent, NotFound>> (Guid routeId, AispaDbContext db, CancellationToken ct) =>
                await db.IntakeRoutes.IgnoreQueryFilters().Where(r => r.Id == routeId).ExecuteDeleteAsync(ct) > 0
                    ? TypedResults.NoContent()
                    : TypedResults.NotFound())
            .WithName("DeleteOperatorRoute")
            .WithSummary("Betreiber: Zuordnung aufheben. Nachrichten an diese Nummer finden das Spa danach nicht mehr.");

        group.MapGet("/queue-health", (Online.PaymentRecovery recovery, TimeProvider time, CancellationToken ct) => recovery.HealthAsync(time.GetUtcNow(), ct))
            .WithName("GetOperatorQueueHealth")
            .WithSummary("Betreiber: Nachrichten in der Fehlerablage und Zahlungen, deren Beleg, Gutschein oder Erstattung hängt.");

        TenantLocks.MapOperator(group);
    }
}
