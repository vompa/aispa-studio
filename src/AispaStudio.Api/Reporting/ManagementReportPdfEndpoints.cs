using System.Security.Claims;
using AispaStudio.Api.Access;
using AispaStudio.Api.Data;
using AispaStudio.Api.Documents;
using AispaStudio.Api.Exports;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Wolverine;
using static AispaStudio.Api.Exports.ExportRequests;

namespace AispaStudio.Api.Reporting;

/// <summary>
/// Management-Bericht als PDF und per Mail (T-095, Paket D2, ADR 0092): Recht wie der Bericht (<c>ViewFinance</c>), Beträge nur mit „Berichte mit Beträgen“, Gästenamen nur mit
/// dem Recht der Kundenliste, wie die Arbeitsmappe. Mit <c>ai=true</c> kommt der schon geschriebene KI-Kommentar zu genau diesen Zahlen mit Hinweis dazu, ein neuer wird
/// nicht angestoßen. Gesendet wird nur an die eingetippte Adresse (vorbelegt ist die eigene); jede Datei und jede Sendung steht im Export-Protokoll.
/// </summary>
internal static class ManagementReportPdfEndpoints
{
    public const string Kind = "Bericht";
    public const string MailKind = "Bericht per Mail";

    public static IEndpointRouteBuilder MapManagementReportPdfEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/reports/locations/{locationId:guid}/management").WithTags("Berichte").RequirePermission(AccessRight.ViewFinance);

        group.MapGet("/pdf", async Task<Results<FileContentHttpResult, ValidationProblem, NotFound>> (
                Guid locationId, DateOnly? from, DateOnly? until, ManagementReports reports, ManagementSummaries summaries, AccessService access,
                ManagementDocumentSources sources, ManagementAnalyses analyses, ExportLog log, ClaimsPrincipal user, CancellationToken ct,
                string compare = ManagementReports.CompareModes.Previous, bool ai = false, Guid? analysisId = null, bool? benchmark = null) =>
            {
                if (Invalid(from, until, compare) is { } problem)
                {
                    return problem;
                }

                if (await LoadAsync(locationId, from!.Value, until!.Value, compare, ai, WithBenchmark(benchmark), reports, summaries, access, sources, user, ct, analyses, analysisId) is not { } loaded)
                {
                    return TypedResults.NotFound();
                }

                if (loaded.AnalysisRejected)
                {
                    return Problem("analysisId", ManagementAnalyses.NotForThisReport);
                }

                var pdf = ManagementReportPdf.Build(loaded.Document);
                await log.RecordAsync(Kind, ExportFormat.Pdf, RowCount(loaded.Document), loaded.Document.Period, ct);
                return DocumentFiles.Pdf(pdf, ManagementReportPdf.FileName(loaded.Document, loaded.Report));
            })
            .WithName("ManagementReportPdf")
            .WithSummary("Management-Bericht für from bis until (höchstens ein Jahr) als PDF (A4 hoch): Kennzahlen je Gruppe mit Vergleich (compare wie beim Bericht) und Veränderung, "
                + "Verlauf als Balken, danach die Tabellen des Berichts. Ohne das Recht „Berichte mit Beträgen“ ohne Geldbeträge, Marge und Deckungsbeitrag nur zusätzlich mit dem Recht, den Standort zu verwalten, Gäste nur mit dem Recht der Kundenliste; "
                + "der Vergleich mit anderen Spas (nur mit eingeschaltetem Modul) ohne Angabe oder mit benchmark=true, mit benchmark=false nicht; mit ai=true der schon geschriebene KI-Kommentar mit Hinweis, mit analysisId die übernommene KI-Auswertung (fertig, gleicher Standort, Zeitraum, Vergleich "
                + "und Sicht, sonst ein Fehler) mit Hinweis. Steht im Export-Protokoll.");

        group.MapGet("/send", async Task<Results<Ok<DocumentMailDraft>, ValidationProblem, NotFound>> (
                Guid locationId, DateOnly? from, DateOnly? until, ManagementReports reports, ManagementSummaries summaries, AccessService access,
                ManagementDocumentSources sources, AispaDbContext db, ClaimsPrincipal user, CancellationToken ct, string compare = ManagementReports.CompareModes.Previous, bool ai = false, bool? benchmark = null) =>
            {
                if (Invalid(from, until, compare) is { } problem)
                {
                    return problem;
                }

                if (await LoadAsync(locationId, from!.Value, until!.Value, compare, ai, WithBenchmark(benchmark), reports, summaries, access, sources, user, ct) is not { } loaded)
                {
                    return TypedResults.NotFound();
                }

                return TypedResults.Ok(ManagementReportPdf.Draft(loaded.Document, await OwnAddressAsync(db, user, ct)));
            })
            .WithName("ManagementReportMailDraft")
            .WithSummary("Vorbelegung für „Per Mail senden“: die eigene Mailadresse der angemeldeten Person, Betreff mit Standort und Zeitraum, kurzer Text.");

        group.MapPost("/send", async Task<Results<Accepted, ValidationProblem, NotFound>> (
                Guid locationId, DateOnly? from, DateOnly? until, SendDocumentRequest request, ManagementReports reports, ManagementSummaries summaries, AccessService access,
                ManagementDocumentSources sources, ManagementAnalyses analyses, SentDocuments sent, ExportLog log, MailIntake.SpaMailSender mails, TenantContext tenants, IMessageBus bus, ClaimsPrincipal user,
                CancellationToken ct, string compare = ManagementReports.CompareModes.Previous, bool ai = false, Guid? analysisId = null, bool? benchmark = null) =>
            {
                if (Invalid(from, until, compare) is { } problem)
                {
                    return problem;
                }

                if (DocumentMails.Validate(request) is { } errors)
                {
                    return TypedResults.ValidationProblem(errors);
                }

                if (await LoadAsync(locationId, from!.Value, until!.Value, compare, ai, WithBenchmark(benchmark), reports, summaries, access, sources, user, ct, analyses, analysisId, typedRecipient: true) is not { } loaded)
                {
                    return TypedResults.NotFound();
                }

                if (loaded.AnalysisRejected)
                {
                    return Problem("analysisId", ManagementAnalyses.NotForThisReport);
                }

                if (await DocumentMails.NoRouteAsync(mails, ct) is { } noRoute)
                {
                    return TypedResults.ValidationProblem(noRoute);
                }

                var document = loaded.Document;
                var to = request.To.Trim();
                var (subject, text) = DocumentMails.Resolve(ManagementReportPdf.Draft(document, null), request);
                var fileName = ManagementReportPdf.FileName(document, loaded.Report);
                await bus.PublishAsync(DocumentMails.Message(tenants.TenantId!.Value, locationId, to, subject, text, fileName, ManagementReportPdf.Build(document)));
                await sent.RecordAsync(SentDocument.ManagementReportKind, locationId, to, subject, user, ct);
                await log.RecordSentAsync(MailKind, ExportFormat.Pdf, RowCount(document), $"{document.Period}, an {to}", ct);
                return TypedResults.Accepted($"/api/reports/locations/{locationId}/management");
            })
            .WithName("SendManagementReportPdf")
            .WithSummary("Management-Bericht als PDF per Mail an die eingetippte Adresse (über die Queue); Inhalt wie GET …/management/pdf, auch mit analysisId, aber ohne die Liste der offenen Gutscheine und ohne Krankenstand. "
                + "Vermerk im Export-Protokoll mit Empfänger.");

        return routes;
    }

    /// <param name="AnalysisRejected">Eine <c>analysisId</c> war angegeben, passt aber nicht zu diesem Bericht oder ist nicht fertig; die Ausgabe antwortet dann mit einem Fehler.</param>
    internal sealed record Loaded(ManagementReportDocument Document, ManagementReportDto Report, bool AnalysisRejected = false);

    internal static ValidationProblem? Invalid(DateOnly? from, DateOnly? until, string compare) =>
        RangeError(from, until) is { } rangeError ? Problem("from", rangeError)
        : !ManagementReports.CompareModes.IsKnown(compare) ? Problem("compare", "Vergleich: previous (Zeitraum davor), month (Vormonat) oder year (Vorjahr).")
        : null;

    /// <summary>Ohne Angabe mit dem Vergleich: Ältere Windows-Apps senden den Parameter nicht und bekommen ihn wie bisher (ADR 0085).</summary>
    internal static bool WithBenchmark(bool? benchmark) => benchmark ?? true;

    /// <param name="typedRecipient">Das PDF geht per Mail an eine eingetippte Adresse: ohne die Liste der offenen Gutscheine und ohne Krankenstand, auch mit dem Recht darauf.</param>
    /// <summary>
    /// Bericht nach den Rechten der Person, daraus der Berichtskern mit Kopf, mit <paramref name="withBenchmark"/> dem Vergleich mit anderen Spas (wenn das Modul eingeschaltet ist), mit <paramref name="ai"/> dem gespeicherten
    /// KI-Kommentar und mit <paramref name="analysisId"/> der übernommenen KI-Auswertung (T-096 E2), wenn sie zu Standort, Zeitraum, Vergleich und Sicht passt.
    /// </summary>
    internal static async Task<Loaded?> LoadAsync(Guid locationId, DateOnly from, DateOnly until, string compare, bool ai, bool withBenchmark, ManagementReports reports,
        ManagementSummaries summaries, AccessService accessService, ManagementDocumentSources sources, ClaimsPrincipal user, CancellationToken ct, ManagementAnalyses? analyses = null, Guid? analysisId = null,
        bool typedRecipient = false)
    {
        var access = (await accessService.CurrentAsync(ct))!;
        var amounts = access.Has(AccessRight.ViewAmountReports);
        var fullCosts = ManagementReports.MaySeeFullCosts(access);
        var guests = access.Has(AccessRight.ViewCalendar);
        if (await reports.ManagementAsync(locationId, from, until, amounts, ct, compare, guests, ManagementReports.MaySeeLaborCosts(access), vouchers: !typedRecipient,
                sickLeave: !typedRecipient && ManagementReports.MaySeeSickLeave(access), fullCosts: fullCosts) is not { } report)
        {
            return null;
        }

        var header = await sources.Headers.ForAsync(locationId, user, ct);
        var benchmark = withBenchmark ? await sources.BenchmarkAsync(report, amounts, ct) : null;
        var summary = ai ? await summaries.StoredAsync(report, fullCosts, ct, compare) : null;
        var analysis = analysisId is { } id && analyses is not null ? await analyses.DocumentBlockAsync(id, locationId, from, until, compare, amounts, fullCosts, ct) : null;
        return new Loaded(ManagementReportDocument.Build(report, header, compare, guests, benchmark, summary, summary is null ? null : ManagementSummaries.Notice, analysis, dashboard: true), report,
            analysisId is not null && analysis is null);
    }

    /// <summary>Die Mailadresse des angemeldeten Kontos; null ohne Anmeldung oder Adresse.</summary>
    private static async Task<string?> OwnAddressAsync(AispaDbContext db, ClaimsPrincipal user, CancellationToken ct) =>
        user.FindFirstValue(ClaimTypes.NameIdentifier) is { } id ? await db.Users.AsNoTracking().Where(u => u.Id == id).Select(u => u.Email).FirstOrDefaultAsync(ct) : null;

    internal static int RowCount(ManagementReportDocument document) => document.Sections.Sum(s => s.Rows.Count);
}
