using System.Security.Claims;
using AispaStudio.Api.Access;
using AispaStudio.Api.Data;
using AispaStudio.Api.Sync;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace AispaStudio.Api.Exports;

/// <summary>Eine Zeile je Export (Export/Import, Aufgabe A): Art, Format, Zeilenzahl und Filter. Wer und wann steht im Verlauf (<c>sync.history</c>), der die Tabelle begleitet.</summary>
public sealed class ExportEntry
{
    public const int MaxFilterLength = 300;

    public Guid Id { get; init; } = Guid.CreateVersion7();

    /// <summary>Was exportiert wurde, wie es im Verlauf heißt: „Kundenliste“, „Newsletter-Liste“, „Terminliste“ …</summary>
    public required string Kind { get; init; }

    public ExportFormat Format { get; init; }

    public int RowCount { get; init; }

    /// <summary>Der Filter der Liste in Worten („mit Suche“, „1.–31.3.2027“), damit die Leitung sieht, welcher Ausschnitt die Datei verließ; nie ein Gastname oder Suchtext.</summary>
    public string? Filter { get; init; }

    /// <summary>Der Gast beim Export eines einzelnen Kontakts. Sein Name steht nie hier, sonst überlebte er das Anonymisieren (T-415).</summary>
    public Guid? CustomerId { get; init; }

    public DateTimeOffset CreatedAt { get; init; }
}

internal static class ExportModel
{
    public static void Configure(ModelBuilder builder) => builder.Entity<ExportEntry>(e =>
    {
        e.ToTable("Exports");
        e.Property(x => x.Id).ValueGeneratedNever();
        e.Property(x => x.Kind).HasMaxLength(60);
        e.Property(x => x.Format).HasConversion<string>().HasMaxLength(16);
        e.Property(x => x.Filter).HasMaxLength(ExportEntry.MaxFilterLength);
        e.HasIndex(x => x.CreatedAt);
    });
}

/// <summary>
/// Protokolliert einen Export; der Verlaufs-Trigger schreibt daraus den Satz „Export Kundenliste (Excel, 312 Zeilen) von Lena“. Verlangt der Client die Bestätigung nach dem
/// Speichern (<see cref="ExportConfirmation.RequestHeader"/>), entsteht die Zeile erst mit <see cref="ConfirmAsync"/>; jeder andere Aufruf steht sofort im Protokoll (T-403).
/// </summary>
internal sealed class ExportLog(AispaDbContext db, TimeProvider time, ExportReceipts receipts, IHttpContextAccessor http)
{
    private const string UniqueViolation = "23505";

    /// <summary>Für beide Wege gleich gekürzt: Sonst käme die Datei heraus, und erst die Bestätigung scheiterte an der Spaltenlänge.</summary>
    private static string? Shortened(string? filter) => filter is { Length: > ExportEntry.MaxFilterLength } ? $"{filter[..(ExportEntry.MaxFilterLength - 1)]}…" : filter;

    /// <summary>Eine Datei geht an den Client; er darf die Bestätigung nach dem Speichern verlangen.</summary>

    public async Task RecordAsync(string kind, ExportFormat format, int rowCount, string? filter, CancellationToken ct, Guid? customerId = null)
    {
        if (http.HttpContext is { } context && context.Request.Headers[ExportConfirmation.RequestHeader] == ExportConfirmation.AfterSave
            && context.User.FindFirstValue(ClaimTypes.NameIdentifier) is { } userId)
        {
            context.Response.Headers[ExportConfirmation.ReceiptHeader] = receipts.Create(db.CurrentTenantId, userId, kind, format, rowCount, Shortened(filter), customerId);
            return;
        }

        await RecordSentAsync(kind, format, rowCount, filter, ct, customerId);
    }

    /// <summary>Die Datei ist schon hinausgegangen (Mail): immer sofort im Protokoll, was auch der Client verlangt.</summary>
    public async Task RecordSentAsync(string kind, ExportFormat format, int rowCount, string? filter, CancellationToken ct, Guid? customerId = null)
    {
        db.Exports.Add(new ExportEntry { Kind = kind, Format = format, RowCount = rowCount, Filter = Shortened(filter), CustomerId = customerId, CreatedAt = time.GetUtcNow() });
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Schreibt den Export aus seinem Beleg; eine wiederholte Bestätigung bleibt ohne Wirkung. <c>false</c>, wenn der Beleg nicht gilt.</summary>
    public async Task<bool> ConfirmAsync(string receipt, ClaimsPrincipal user, CancellationToken ct)
    {
        if (receipts.Read(db.CurrentTenantId, user.FindFirstValue(ClaimTypes.NameIdentifier), receipt) is not { } export)
        {
            return false;
        }

        db.Exports.Add(new ExportEntry
        {
            Id = export.Id,
            Kind = export.Kind,
            Format = export.Format,
            RowCount = export.RowCount,
            Filter = export.Filter,
            CustomerId = export.CustomerId,
            CreatedAt = time.GetUtcNow(),
        });
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: UniqueViolation })
        {
            // Schon bestätigt: Die Antwort des ersten Versuchs kam nicht an.
        }

        return true;
    }
}

/// <summary>Das Export-Protokoll für die Leitung; die Verlauf-Seite zeigt dieselben Zeilen zwischen den anderen Einträgen.</summary>
internal static class ExportEndpoints
{
    private const string InvalidReceipt = "Der Beleg des Exports gilt nicht mehr.";

    private const string LeadershipOnly = "Das Export-Protokoll sehen nur Inhaber und Manager.";

    public static IEndpointRouteBuilder MapExportEndpoints(this IEndpointRouteBuilder routes)
    {
        routes.MapGet("/api/exports/history", async Task<IResult> (AccessService access, EntityHistory history, AispaDbContext db, CancellationToken ct) =>
                await access.CurrentAsync(ct) is { IsOwnerLevel: true }
                    ? TypedResults.Ok(await history.ForExportsAsync(db.CurrentTenantId, ct))
                    : PermissionExtensions.Forbidden(LeadershipOnly))
            .WithTags("Verlauf")
            .WithName("GetExportHistory")
            .WithSummary("Listet, wer wann welche Liste in welchem Format exportiert hat (nur Inhaber und Manager), neueste oben.")
            .Produces<List<HistoryEntry>>().ProducesProblem(StatusCodes.Status403Forbidden)
            .RequirePermission(AccessRight.ViewCalendar);

        routes.MapPost("/api/exports/confirm", async Task<Results<NoContent, ValidationProblem>> (ExportConfirmation request, ExportLog log, ClaimsPrincipal user, CancellationToken ct) =>
                await log.ConfirmAsync(request.Receipt, user, ct)
                    ? TypedResults.NoContent()
                    : TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["receipt"] = [InvalidReceipt] }))
            .WithTags("Verlauf")
            .WithName("ConfirmExport")
            .WithSummary("Schreibt einen Export ins Protokoll, nachdem die Datei gespeichert ist. Den Beleg liefert ein Export mit der Kopfzeile X-Export-Confirm: after-save im Kopf X-Export-Receipt; "
                + "er gilt 24 Stunden und nur für die Person, die die Datei geholt hat. Eine Wiederholung schreibt keine zweite Zeile.")
            .RequirePermission(AccessRight.ViewCalendar)
            .AlsoAllow(AccessRight.ViewFinance, insteadOf: AccessRight.ViewCalendar);
        return routes;
    }
}
