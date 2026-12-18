using System.Net;
using AispaStudio.Api.MailIntake.Assistant;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace AispaStudio.Api.Tests;

/// <summary>
/// Verbrauch von Claude messen (T-112a). Kein echter Claude-Aufruf: die Tests melden den Verbrauch an der Stelle, an der jede Antwort von Claude
/// ihr <c>usage</c> abgibt (<see cref="AiUsageRecorder"/>), so wie ein Dienst im Scope seines Spas.
/// </summary>
public sealed class AiUsageTests(ApiFixture fixture)
{
    private const string Model = "claude-test-model";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Verbrauch_wird_je_Spa_Aufgabe_und_Modell_summiert_und_der_Endpunkt_liefert_die_Summe()
    {
        var (owner, spa) = await OwnerAsync();
        var (_, other) = await OwnerAsync();

        await RecordAsync(spa, AiUsageTask.ReplyDraft, Model, new AiTokens(100, 20, 1000, 50));
        await RecordAsync(spa, AiUsageTask.ReplyDraft, Model, new AiTokens(30, 5, 0, 0));
        await RecordAsync(spa, AiUsageTask.Translation, Model, new AiTokens(7, 3, 0, 0));
        await RecordAsync(other, AiUsageTask.ReplyDraft, Model, new AiTokens(999, 999, 999, 999));
        var report = await owner.GetFromJsonAsync<AiUsageReport>("/api/system/ai/usage?days=30", TestSpa.Json, Ct);

        Assert.Equal(30, report!.Days);
        Assert.Equal(
            [new AiUsageRow(AiUsageTask.ReplyDraft, Model, 2, 130, 25, 1000, 50), new AiUsageRow(AiUsageTask.Translation, Model, 1, 7, 3, 0, 0)],
            report.Rows);
    }

    [Fact]
    public async Task Verbrauch_nur_mit_dem_Recht_fuer_die_Verwaltung()
    {
        using var reception = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Reception);

        var response = await reception.GetAsync("/api/system/ai/usage", Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Scheitert_das_Schreiben_der_Messung_Then_laeuft_der_KI_Aufruf_weiter()
    {
        var (owner, spa) = await OwnerAsync();

        // Zu langer Modellname: die Datenbank lehnt die Zeile ab. Würfe die Messung, scheiterte hier der Test wie sonst der KI-Aufruf.
        await RecordAsync(spa, AiUsageTask.ReplyDraft, new string('x', AiUsageModel.ModelLength + 1), new AiTokens(1, 1, 0, 0));
        var report = await owner.GetFromJsonAsync<AiUsageReport>("/api/system/ai/usage", TestSpa.Json, Ct);

        Assert.Empty(report!.Rows);
    }

    [Fact]
    public async Task Am_Tageslimit_geht_kein_Aufruf_mehr_an_Claude()
    {
        var (owner, spa) = await OwnerAsync();
        (await owner.PutAsJsonAsync("/api/system/ai/limits", new AiLimitInput(100, 10), TestSpa.Json, Ct)).EnsureSuccessStatusCode();

        // Ohne Schlüssel scheitert der Aufruf ohnehin; entscheidend ist, ob vorher das Limit greift.
        var below = await Record.ExceptionAsync(() => AskAsync(spa));
        await RecordAsync(spa, AiUsageTask.ReplyDraft, Model, new AiTokens(60, 40, 0, 0));
        var reached = await Record.ExceptionAsync(() => AskAsync(spa));

        Assert.IsNotType<AiLimitException>(below);
        Assert.IsType<AiLimitException>(reached);
    }

    [Fact]
    public async Task Die_Online_Buchung_hat_ein_eigenes_Tageslimit_fuer_Fragen()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        (await spa.Client.PutAsJsonAsync("/api/system/ai/limits", new AiLimitInput(1000, 1), TestSpa.Json, Ct)).EnsureSuccessStatusCode();
        using var anonymous = fixture.CreateClient();
        async Task<OnlineAssistantAnswer> AskOnlineAsync()
        {
            var response = await anonymous.PostAsJsonAsync($"/api/online/locations/{spa.Location.Id}/assistant",
                new OnlineAssistantQuestion("Hätten Sie am 01.03.2027 gegen 10 Uhr Zeit für eine Massage?"), TestSpa.Json, Ct);
            response.EnsureSuccessStatusCode();
            return (await response.Content.ReadFromJsonAsync<OnlineAssistantAnswer>(TestSpa.Json, Ct))!;
        }

        var first = await AskOnlineAsync();
        var second = await AskOnlineAsync();

        Assert.NotEmpty(first.Suggestions);
        Assert.Empty(second.Suggestions);
    }

    private async Task AskAsync(Guid tenantId)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(tenantId);
        await scope.ServiceProvider.GetRequiredService<ClaudeJson>()
            .AskAsync<object>(AiUsageTask.ReplyDraft, "System", "Frage", ClaudeJson.Schema(new { type = "object" }), Ct);
    }

    private async Task<(HttpClient Owner, Guid TenantId)> OwnerAsync()
    {
        var owner = fixture.CreateClient(await TestUsers.RegisterAsync(fixture, Ct));
        var me = await owner.GetFromJsonAsync<CurrentUser>("/api/auth/me", TestSpa.Json, Ct);
        return (owner, me!.Access!.TenantId);
    }

    /// <summary>Wie ein Dienst mit Claude in einer Anfrage oder einem Hintergrundauftrag des Spas (<see cref="TenantContext.Use"/>).</summary>
    private async Task RecordAsync(Guid tenantId, AiUsageTask task, string model, AiTokens tokens)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(tenantId);
        await scope.ServiceProvider.GetRequiredService<AiUsageRecorder>().RecordAsync(task, model, tokens, Ct);
    }
}
