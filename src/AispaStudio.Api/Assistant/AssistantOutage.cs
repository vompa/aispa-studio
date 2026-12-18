using AispaStudio.Api.MailIntake.Assistant;

namespace AispaStudio.Api.Assistant;

/// <summary>
/// Das Modell, das den Satz liest, fehlt oder antwortet nicht (Netz, Zeitüberschreitung, noch nicht geladen): Der Assistent sagt das,
/// statt mit einem Serverfehler zu antworten. Das Tageslimit bleibt davon getrennt (<see cref="AiLimitException"/>).
/// </summary>
internal static class AssistantOutage
{
    public const string Text = "Der Assistent ist gerade nicht erreichbar. Bitte später noch einmal fragen.";

    /// <summary>Liest den Satz; bei einem Ausfall des Modells <c>null</c>.</summary>
    public static async Task<MailAnalysis?> TryAnalyzeAsync(IBookingAssistant reader, MailAnalysisRequest request, CancellationToken ct)
    {
        try
        {
            return await reader.AnalyzeAsync(request, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested && ex is not AiLimitException && AiOutage.IsTemporary(ex))
        {
            return null;
        }
    }
}
