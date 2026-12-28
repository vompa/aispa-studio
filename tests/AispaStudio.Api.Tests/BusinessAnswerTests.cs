using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using AispaStudio.Api.Access;
using AispaStudio.Api.Assistant;
using AispaStudio.Api.Assistant.Answers;
using AispaStudio.Api.MailIntake.Assistant;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace AispaStudio.Api.Tests;

/// <summary>
/// Der Weg einer Betriebsfrage durch den Assistenten (ADR 0072): jedes Thema hat einen Antwortgeber; mit und ohne Sprachmodell kommen dieselben Fakten; das Modell
/// erkennt höchstens die Absicht und formuliert höchstens den Satz, ohne eine Zahl zu ändern; ohne erkannte Absicht bleibt der Rückfall. Das „Claude“ der Tests ist
/// ein Skript, es gibt keine echten Aufrufe.
/// </summary>
public sealed class BusinessAnswerTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly DateTimeOffset Now = AnswerKit.Now;

    private readonly AnswerKit _kit = new(fixture);

    /// <summary>Ein Sprachmodell nach Drehbuch: antwortet auf die Einordnung der Frage und das Formulieren mit festen JSON-Antworten und merkt sich, was es gefragt wurde.</summary>
    private sealed class ScriptedModel(Func<string, string, string?> script) : IAiJson
    {
        private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

        public List<(string System, string Prompt)> Calls { get; } = [];

        public Task<T> AskAsync<T>(AiUsageTask task, string system, string prompt, Dictionary<string, JsonElement> schema, CancellationToken ct)
        {
            Calls.Add((system, prompt));
            var json = script(system, prompt) ?? throw new InvalidOperationException("Das Modell ist nicht erreichbar.");
            return Task.FromResult(JsonSerializer.Deserialize<T>(json, Web)!);
        }
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private static string Intent(string task, string? topic = null, string? subject = null, string? from = null, string? until = null, string? detail = null) =>
        JsonSerializer.Serialize(new { task, from, until, customerQuery = (string?)null, helpQuery = (string?)null, topic, subject, detail });

    /// <summary>Der Assistent so, wie er mit Claude läuft (Einordnung durch das Modell), mit festem Zeitpunkt; ohne Modell mit den Regeln.</summary>
    private async Task<AssistantAnswer> AskAsync(TestSpa spa, string question, IAiJson? model, StaffRole role = StaffRole.Owner, bool amountReports = false)
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        IAssistantClassifier classifier = model is null ? new FakeAssistantClassifier() : new ModelAssistantClassifier(model);
        var assistant = ActivatorUtilities.CreateInstance<RoleAssistant>(scope.ServiceProvider, classifier, new FixedTime(Now));
        return await assistant.AskStaffAsync(new UserAccess("tester", role, true, new HashSet<Guid>(), null, amountReports), new AssistantQuestion(question, spa.Location.Id), Ct);
    }

    [Fact]
    public async Task Die_Bausteine_kommen_in_der_Reihenfolge_der_KI_und_jeder_prueft_seine_Rechte()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var model = new ScriptedModel((_, _) => """
            {"task":"Unknown","from":"","until":"","customerQuery":"","helpQuery":"","topic":"","subject":"","detail":"","order":"",
             "blocks":[{"type":"Figures","subject":"","period":"month","date":{"day":0,"month":0,"year":0}},
                       {"type":"Appointments","subject":"","period":"","date":{"day":8,"month":3,"year":0}}]}
            """);

        var answer = await AskAsync(spa, "Erzähl mir, wie es läuft", model, StaffRole.Reception);

        Assert.Equal([AssistantBlockType.Figures, AssistantBlockType.Appointments], answer.Blocks!.Select(b => b.Type));
        Assert.Equal([AssistantBlockKind.Denied, AssistantBlockKind.Answer], answer.Blocks!.Select(b => b.Kind));
        Assert.StartsWith("Montag, 8. März", answer.Blocks![1].Text, StringComparison.Ordinal);
        Assert.Equal(answer.Blocks[0], answer.Block);
        Assert.Empty(answer.Figures);
    }

    [Fact]
    public async Task Der_Ueberblick_zeigt_Handlungsbedarf_nur_mit_Buchungsrecht()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await spa.BookOkAsync(TestSpa.At(12), Ct, spa.Anna.Id);
        await spa.BookOkAsync(TestSpa.At(14), Ct, spa.Ben.Id);
        async Task<AssistantOverview> For(StaffRole role, Guid? employee)
        {
            await using var scope = fixture.Factory.Services.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
            var overviews = ActivatorUtilities.CreateInstance<AssistantOverviews>(scope.ServiceProvider, new FixedTime(TestSpa.At(8)));
            return await overviews.ForAsync(new UserAccess("tester", role, true, new HashSet<Guid>(), employee), spa.Location.Id, Ct);
        }

        var forReception = await For(StaffRole.Reception, null);
        var forTherapist = await For(StaffRole.Therapist, spa.Anna.Id);

        Assert.NotEmpty(forReception.Action);
        Assert.Equal(2, forReception.NextGuests.Count);
        Assert.Empty(forTherapist.Action);
        Assert.Single(forTherapist.NextGuests);
        Assert.Equal("1", Assert.Single(forTherapist.Day).Value);
    }

    [Fact]
    public async Task Jedes_Thema_hat_einen_Antwortgeber_und_die_Tests_laufen_ohne_echtes_Claude()
    {
        await using var scope = fixture.Factory.Services.CreateAsyncScope();

        var topics = scope.ServiceProvider.GetRequiredService<BusinessAnswers>().Topics;

        Assert.Equal(Enum.GetValues<BusinessTopic>().Order(), topics.Order());
    }

    [Fact]
    public async Task Das_Modell_ordnet_Umschreibungen_ein_und_die_Fakten_bleiben_aus_den_Daten()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        const string Question = "Ist samstags bei uns Betrieb?";
        var model = new ScriptedModel((system, _) => system.Contains("ordnest", StringComparison.Ordinal)
            ? Intent("Business", "OpeningHours", from: "2027-03-06", until: "2027-03-06")
            : null);

        var claude = await AskAsync(spa, Question, model);

        Assert.Equal(AssistantBlockKind.Answer, claude.Block!.Kind);
        Assert.Equal("Ja, am Samstag, 06.03.2027 ist von 09:00 bis 20:00 Uhr geöffnet (11 Stunden).", claude.Text);
        Assert.Equal("Öffnungszeiten des Standorts Wien", claude.Block.Source);
    }

    [Fact]
    public async Task Ohne_Absicht_und_ohne_Handbuchtreffer_kommt_Dazu_habe_ich_nichts_gefunden_mit_zwei_Fragen()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);

        var owner = await AskAsync(spa, "Wie spät ist es in Tokio?", null);
        var reception = await AskAsync(spa, "Wie spät ist es in Tokio?", null, StaffRole.Reception);
        var therapist = await AskAsync(spa, "Wie spät ist es in Tokio?", null, StaffRole.Therapist);
        var treatmentNamed = await AskAsync(spa, "Massage am 01.03.2027 bei Anna", null);

        Assert.Equal("Dazu habe ich nichts gefunden. Meinen Sie vielleicht eine dieser Fragen?", owner.Text);
        Assert.Equal(AssistantBlockKind.NoIntent, owner.Block!.Kind);
        Assert.Equal(["Wie lange haben wir heute offen?", "Top-Behandlungen diesen Monat"], owner.Block.FollowUps.Select(f => f.Question));
        Assert.Equal(["Wer arbeitet morgen?", "Welche Rabatte oder Aktionen laufen gerade?"], reception.Block!.FollowUps.Select(f => f.Question));
        Assert.Equal(["Wer arbeitet morgen?", "Was steht heute an?"], therapist.Block!.FollowUps.Select(f => f.Question));

        // Nennt die Frage eine Behandlung, geht es wie bisher mit freien Zeiten weiter.
        Assert.Null(treatmentNamed.Block);
        Assert.Contains("Massage", treatmentNamed.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Das_Handbuch_bleibt_die_Rueckfallebene_vor_dem_Nichts_gefunden()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);

        var help = await AskAsync(spa, "Wie verschiebe ich einen Termin auf eine andere Uhrzeit?", null);

        Assert.Null(help.Block);
        Assert.Equal("kalender-termin-verschieben", help.Help[0].Topic);
        Assert.Equal(RoleAssistant.Disclosure, help.Disclosure);
    }

    [Fact]
    public async Task Antworten_aus_den_Daten_tragen_den_Hinweis_auf_die_Daten_statt_des_allgemeinen()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        using var reception = await _kit.JoinAsync(spa, StaffRole.Reception);

        var answer = await AnswerKit.AskAsync(reception, "Haben wir am Samstag offen?", spa.Location.Id);

        Assert.Equal(RoleAssistant.BlockDisclosure, answer.Disclosure);
        Assert.Contains("aus den Daten des Spas", answer.Disclosure, StringComparison.Ordinal);
        Assert.Equal(answer.Block!.Text, answer.Text);
        Assert.Equal(AssistantAudience.Reception, answer.Audience);
        Assert.DoesNotContain(" dir ", answer.Block.Text + answer.Block.Source, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Die_Texte_des_Assistenten_duzen_nicht_und_sprechen_nicht_in_der_Ich_Form()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var asked = new List<(string Question, StaffRole Role)>
        {
            ("Wie war der Umsatz letzte Woche?", StaffRole.Reception), ("Wer ist Frau Muster?", StaffRole.Therapist), ("Telefonnummer von Frau Muster", StaffRole.Therapist),
            ("Wann ist eine Massage frei?", StaffRole.Owner), ("Massage am 01.03.2027", StaffRole.Owner), ("Wer ist", StaffRole.Reception), ("Top-Behandlungen diesen Monat", StaffRole.Reception),
            ("Umsatz nach Behandlung im September", StaffRole.Manager), ("Wann war Frau Zzyzx zuletzt da?", StaffRole.Owner), ("Wie viel ist auf Gutschein 0000 noch drauf?", StaffRole.Therapist),
            ("Was kostet das Aromaritual?", StaffRole.Owner), ("Welche Rabatte laufen gerade?", StaffRole.Owner), ("Was steht heute an?", StaffRole.Therapist),
            ("Wann sperren wir morgen zu?", StaffRole.Reception), ("Wer arbeitet heute?", StaffRole.Backoffice),
        };

        foreach (var (question, role) in asked)
        {
            var answer = await AskAsync(spa, question, null, role);
            var text = $"{answer.Text} {answer.Block?.Text} {answer.Block?.Source}";

            Assert.False(Regex.IsMatch(text, @"\b(du|dir|dich|dein\w*|deine\w*|leider)\b|!"), $"{question}: {text}");
            // Die Ich-Form nur im Wortlaut „Dazu habe ich nichts gefunden“ und „Dazu habe ich im Handbuch nichts gefunden“, den der Auftrag so vorgibt.
            var rest = text.Replace("Dazu habe ich nichts gefunden", "", StringComparison.Ordinal).Replace("Dazu habe ich im Handbuch nichts gefunden", "", StringComparison.Ordinal);
            Assert.False(Regex.IsMatch(rest, @"\bich\b"), $"{question}: {text}");
        }
    }

    [Fact]
    public async Task Fremder_Standort_und_ueberlange_Fragen_werden_wie_bisher_abgewiesen()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var other = await TestSpa.CreateAsync(fixture, Ct);
        using var reception = await _kit.JoinAsync(spa, StaffRole.Reception, allLocations: false);

        var foreign = await reception.PostAsJsonAsync("/api/assistant", new AssistantQuestion("Wer arbeitet heute?", other.Location.Id), TestSpa.Json, Ct);
        var tooLong = await reception.PostAsJsonAsync("/api/assistant", new AssistantQuestion(new string('x', 1001), spa.Location.Id), TestSpa.Json, Ct);

        Assert.Equal(HttpStatusCode.Forbidden, foreign.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
    }
}
