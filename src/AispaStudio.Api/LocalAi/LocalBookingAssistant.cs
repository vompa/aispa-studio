using AispaStudio.Api.MailIntake.Assistant;

namespace AispaStudio.Api.LocalAi;

/// <summary>
/// Terminannahme ohne Claude, mit lokalem Modell (ADR 0057): das Modell liest die Mail und zerlegt den Wunsch in Behandlung,
/// Standort, Person und Zeiten; freie Zeiten rechnet der Planer. Antworten an Gäste kommen aus den festen Textbausteinen,
/// weil kleine Modelle auf Französisch und Italienisch zu unsicher formulieren. Antwortet das Modell nicht, wartet die Nachricht.
/// </summary>
internal sealed class LocalBookingAssistant(LocalModelJson model, TemplateBookingAssistant templates) : IBookingAssistant
{
    public Task<MailAnalysis> AnalyzeAsync(MailAnalysisRequest request, CancellationToken ct) => ClaudeBookingAssistant.AnalyzeWithAsync(model, request, ct);

    public Task<ReplyDraft> DraftReplyAsync(ReplyRequest request, CancellationToken ct) => templates.DraftReplyAsync(request, ct);
}
