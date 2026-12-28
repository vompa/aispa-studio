using System.Net;
using System.Text.Json;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels;

namespace AispaStudio.Desktop.Tests;

/// <summary>T-448: Abschnitt „WhatsApp“ in „Postfach &amp; Nummern“: Liste, Formular je Anbieter und das Zusammenspiel mit dem Postfach-Formular.</summary>
public sealed class AdminIntakeWhatsAppTests
{
    private const string AccountsRoute = "/api/intake/whatsapp-accounts";
    private static readonly Guid AccountId = Guid.NewGuid();
    private static readonly string AccountRoute = $"{AccountsRoute}/{AccountId}";

    private static readonly string[] NumberTaken = ["Diese Nummer ist schon verbunden."];

    private static readonly WhatsAppAccountDto Account = new(
        AccountId, "Empfang", null, WhatsAppProvider.Meta, "+436601234567", "10055", null, true, true, "https://spa.example/api/hooks/whatsapp/1", "pruefwort", true, null, null, null);

    private static readonly SpaMailboxDto Mailbox = new(
        Guid.NewGuid(), "Post", MailboxKind.Imap, "anfragen@day-spa-wien.at", true, "imap.hoster.example", 993, MailboxSecurity.SslOnConnect, "anfragen@day-spa-wien.at", "INBOX", null,
        null, null, true, null, null, false, null, 587, MailboxSecurity.StartTls, null, true, null);

    private static StubApi Api(params WhatsAppAccountDto[] accounts) => new StubApi()
        .On("GET /api/intake/mailboxes", new List<SpaMailboxDto> { Mailbox })
        .On("GET /api/intake/routes", new List<IntakeRouteDto>())
        .On("GET /api/locations", new List<LocationDto>())
        .On("GET /api/intake/sender-rules", new List<SenderRuleDto>())
        .On($"GET {AccountsRoute}", accounts.ToList())
        .On($"PUT {AccountRoute}", Account);

    private static async Task<IntakeViewModel> Open(StubApi api, FakeDialogs? dialogs = null)
    {
        var intake = new IntakeViewModel(api.Client(), TimeZoneInfo.Utc, TimeSpan.FromMilliseconds(1)) { Dialogs = dialogs };
        await intake.EnsureLoadedAsync();
        return intake;
    }

    [Fact]
    public async Task Given_eine_Verbindung_und_keine_When_die_Maske_laedt_Then_steht_die_Karte_oder_der_Leerzustand_da()
    {
        var loaded = (await Open(Api(Account))).WhatsApp;
        var empty = (await Open(Api())).WhatsApp;

        var row = loaded.Rows.Single();
        Assert.Equal(("+43 660 1234567", "Empfang", "Alle Standorte", false), (row.Number, row.Name, row.Location, loaded.ShowEmpty));
        Assert.Equal((0, true), (empty.Rows.Count, empty.ShowEmpty));
    }

    [Fact]
    public async Task Given_Versandfehler_und_abgewiesene_Nachricht_When_die_Karte_steht_Then_zeigt_sie_beides_solange_nichts_Neueres_ankam()
    {
        var at = new DateTimeOffset(2027, 3, 1, 9, 0, 0, TimeSpan.Zero);
        var failed = Account with { LastSendError = "Meta lehnt das Zugangstoken ab. Neues Token eintragen.", LastSendErrorAt = at, LastRejectedAt = at };

        var never = (await Open(Api(failed))).WhatsApp.Rows[0];
        var older = (await Open(Api(failed with { LastReceivedAt = at.AddHours(-1) }))).WhatsApp.Rows[0];
        var newer = (await Open(Api(failed with { LastReceivedAt = at.AddHours(1) }))).WhatsApp.Rows[0];

        Assert.Equal("Noch keine Nachricht empfangen.", never.LastReceivedLine);
        Assert.Equal("Versand gescheitert (01.03.2027, 09:00): Meta lehnt das Zugangstoken ab. Neues Token eintragen.", never.SendProblem);
        Assert.Equal("Nachricht abgewiesen: App-Geheimnis prüfen. (01.03.2027, 09:00)", never.RejectedProblem);
        Assert.Equal(never.RejectedProblem, older.RejectedProblem);
        Assert.Equal(("Letzte Nachricht empfangen am 01.03.2027, 10:00.", null), (newer.LastReceivedLine, newer.RejectedProblem));
    }

    [Fact]
    public async Task Given_keine_oeffentliche_Adresse_When_die_Leiste_oeffnet_Then_steht_der_Satz_statt_der_Adresse()
    {
        var section = (await Open(Api(Account with { WebhookUrl = null, HasPublicAddress = false }))).WhatsApp;
        await section.Rows[0].EditCommand.ExecuteAsync(null);

        Assert.True(section.Editor.ShowNoPublicAddress);
        Assert.False(section.Editor.ShowWebhookUrl);
    }

    [Fact]
    public async Task Given_eine_Meldung_zur_Verbindung_When_die_Maske_ueber_sie_oeffnet_Then_steht_die_WhatsApp_Leiste_offen()
    {
        var intake = await Open(Api(Account));

        intake.Open(AccountId, null, null);

        Assert.Equal((true, false), (intake.WhatsApp.IsPanelOpen, intake.IsPanelOpen));
        Assert.Equal("Empfang", intake.WhatsApp.PanelTitle);
    }

    [Fact]
    public async Task Given_eine_Meta_Verbindung_When_der_Anbieter_wechselt_und_gespeichert_wird_Then_folgen_die_Felder_und_leere_Geheimnisse_bleiben_erhalten()
    {
        var api = Api(Account);
        var section = (await Open(api)).WhatsApp;
        await section.Rows[0].EditCommand.ExecuteAsync(null);
        var form = section.Editor;
        Assert.Equal((true, false, false, true), (form.IsMeta, form.TokenRequired, form.AppSecretRequired, form.ShowWebhook));

        form.IsTwilio = true;
        Assert.Equal((false, true, false, "Auth-Token"), (form.IsMeta, form.TokenRequired, form.ShowWebhook, form.TokenLabel));

        form.IsMeta = true;
        await section.SaveChangesAsync();

        var sent = JsonSerializer.Deserialize<WhatsAppAccountInput>(api.Calls.Single(c => c.Route == $"PUT {AccountRoute}").Body!, ApiClient.Json)!;
        Assert.Equal((null, null, null, "10055"), (sent.AccessToken, sent.AppSecret, sent.AccountSid, sent.PhoneNumberId));
    }

    [Fact]
    public async Task Given_die_API_lehnt_die_Nummer_ab_When_gespeichert_Then_steht_der_Fehler_am_Feld()
    {
        var api = Api(Account).On($"PUT {AccountRoute}", new { errors = new { phoneNumber = NumberTaken } }, HttpStatusCode.BadRequest);
        var section = (await Open(api)).WhatsApp;
        await section.Rows[0].EditCommand.ExecuteAsync(null);

        Assert.False(await section.SaveChangesAsync());

        Assert.Equal(("Diese Nummer ist schon verbunden.", "WhatsAppNumberField"), (section.Editor.NumberError, section.Editor.FocusTarget));
    }

    [Fact]
    public async Task Given_eine_ungespeicherte_Verbindung_When_ein_Postfach_geoeffnet_wird_Then_fragt_die_Maske_und_es_ist_nur_eine_Leiste_offen()
    {
        var dialogs = new FakeDialogs().Answer(ConfirmChoice.Cancelled).Answer(ConfirmChoice.Alternative);
        var intake = await Open(Api(Account), dialogs);
        var section = intake.WhatsApp;
        await section.Rows[0].EditCommand.ExecuteAsync(null);
        section.Editor.Name = "Neu";

        await intake.EditAsync(intake.Mailboxes[0]);
        Assert.Equal((true, false, true), (section.IsPanelOpen, intake.IsPanelOpen, intake.HasUnsavedChanges));

        await intake.EditAsync(intake.Mailboxes[0]);
        Assert.Equal((false, true, false), (section.IsPanelOpen, intake.IsPanelOpen, intake.HasUnsavedChanges));
        Assert.Equal(2, dialogs.AssertRules().Asked.Count);

        await section.Rows[0].EditCommand.ExecuteAsync(null);
        Assert.Equal((true, false), (section.IsPanelOpen, intake.IsPanelOpen));
    }
}
