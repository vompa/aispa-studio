using System.Net;
using System.Text.Json;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels;

namespace AispaStudio.Desktop.Tests;

/// <summary>R05 Slice 97 (Ä191): native Maske „Postfach &amp; Nummern“ nach IntakeTab.tsx und SenderRulesSection.tsx: Postfach-Formular, Prüfen, Entfernen, Nummern und Absenderregeln.</summary>
public sealed class AdminIntakeTests
{
    private const string MailboxesRoute = "/api/intake/mailboxes";
    private static readonly Guid MailboxId = Guid.NewGuid();
    private static readonly string MailboxRoute = $"{MailboxesRoute}/{MailboxId}";
    private const string RulesRoute = "/api/intake/sender-rules";

    private static readonly string[] HostMissing = ["Server fehlt."];
    private static readonly string[] NameTaken = ["Diese Bezeichnung gibt es schon."];
    private static readonly string[] PatternInvalid = ["Keine gültige Adresse oder Domain."];

    private static readonly TimeZoneInfo Vienna = TimeZoneInfo.FindSystemTimeZoneById("Europe/Vienna");
    private static readonly Guid TreatwellRuleId = Guid.NewGuid();
    private static readonly Guid NewsletterRuleId = Guid.NewGuid();

    private static readonly SpaMailboxDto Mailbox = new(
        MailboxId, "Empfang", MailboxKind.Imap, "anfragen@day-spa-wien.at", true, "imap.hoster.example", 993, MailboxSecurity.SslOnConnect, "anfragen@day-spa-wien.at", "INBOX", "Verarbeitet",
        null, null, true, new DateTimeOffset(2026, 10, 30, 10, 40, 0, TimeSpan.Zero), null, false, null, 587, MailboxSecurity.StartTls, null, true, null);

    private static readonly List<IntakeRouteDto> Routes =
    [
        new(Guid.NewGuid(), BookingChannel.Sms, "+4366412345678", null),
        new(Guid.NewGuid(), BookingChannel.WhatsApp, "+4366412345679", "1234"),
        new(Guid.NewGuid(), BookingChannel.Phone, "+4312345678", null),
        new(Guid.NewGuid(), BookingChannel.Email, "anfragen@day-spa-wien.at", null),
    ];

    private static readonly SenderRuleDto TreatwellRule = new(TreatwellRuleId, "treatwell.at", SenderPlatform.Treatwell, SenderHandling.Automatic, true, "Vorbelegt");
    private static readonly SenderRuleDto NewsletterRule = new(NewsletterRuleId, "newsletter@plattform.example", SenderPlatform.Other, SenderHandling.Ignore, true, null);

    private static StubApi Api() => Api(Mailbox);

    private static StubApi Api(SpaMailboxDto? mailbox, params SenderRuleDto[] rules)
    {
        var api = new StubApi()
            .On($"GET {MailboxesRoute}", mailbox is null ? new List<SpaMailboxDto>() : new List<SpaMailboxDto> { mailbox })
            .On("GET /api/intake/routes", Routes)
            .On("GET /api/locations", new List<LocationDto>())
            .On($"GET {RulesRoute}", rules.ToList())
            .OnJson($"PUT {MailboxRoute}", body => Stored(JsonSerializer.Deserialize<SpaMailboxInput>(body!, ApiClient.Json)!))
            .OnJson($"POST {MailboxesRoute}", body => Stored(JsonSerializer.Deserialize<SpaMailboxInput>(body!, ApiClient.Json)!), HttpStatusCode.Created)
            .On($"DELETE {MailboxRoute}", null, HttpStatusCode.NoContent);
        return api;
    }

    /// <summary>Was die API nach dem Speichern zurückgibt: die Eingabe ohne Passwort, mit Hinweis, dass eines gespeichert ist.</summary>
    private static SpaMailboxDto Stored(SpaMailboxInput i) => new(
        MailboxId, i.Name!, i.Kind, i.Address, i.Enabled, i.Host, i.Port, i.Security, i.UserName, i.Folder ?? "INBOX", i.ProcessedFolder, i.DirectoryTenantId, i.ClientId, true, null, null,
        i.SendReplies, i.SmtpHost, i.SmtpPort, i.SmtpSecurity, null, i.SaveSentCopy, i.SentFolder, i.LocationId);

    private static async Task<IntakeViewModel> Open(StubApi api, FakeDialogs? dialogs = null, TimeSpan? interval = null)
    {
        var intake = new IntakeViewModel(api.Client(), Vienna, interval ?? TimeSpan.FromMilliseconds(1)) { Dialogs = dialogs };
        await intake.EnsureLoadedAsync();
        await intake.SenderRules.IdleAsync();
        if (intake.Mailboxes.Count > 0)
        {
            await intake.EditAsync(intake.Mailboxes[0]);
        }

        return intake;
    }

    private static T Sent<T>(StubApi api, string route) => JsonSerializer.Deserialize<T>(api.Calls.Single(c => c.Route == route).Body!, ApiClient.Json)!;

    private static int CallsTo(StubApi api, string route) => api.Calls.Count(c => c.Route == route);

    [Fact]
    public async Task Given_ein_Postfach_When_die_Maske_laedt_Then_ist_die_Leiste_zu_und_Zeile_Felder_und_Nummern_stimmen()
    {
        var api = Api(Mailbox, TreatwellRule);
        var intake = new IntakeViewModel(api.Client(), Vienna);
        await intake.EnsureLoadedAsync();

        Assert.False(intake.IsPanelOpen);
        var row = intake.Mailboxes.Single();
        Assert.Equal(("Empfang", "anfragen@day-spa-wien.at", "IMAP · Alle Standorte"), (row.Name, row.Address, row.KindLine));
        Assert.Equal(["SMS: +4366412345678", "WhatsApp: +4366412345679", "Telefon: +4312345678", "Mail: anfragen@day-spa-wien.at"], intake.Routes);

        await row.EditCommand.ExecuteAsync(null);

        Assert.True(intake.IsPanelOpen);
        var form = intake.Editor;
        Assert.Equal(("anfragen@day-spa-wien.at", "imap.hoster.example", (decimal?)993m, "INBOX"), (form.Address, form.Host, form.Port, form.Folder));
        Assert.Equal(("Leer behält den Wert.", "Passwort"), (form.SecretHelp, form.SecretLabel));
        Assert.False(intake.HasUnsavedChanges);
    }

    [Fact]
    public async Task Given_der_Einzelplatz_When_die_Maske_laedt_Then_sendet_ein_neues_Postfach_selbst_und_WhatsApp_wird_nicht_abgefragt()
    {
        var api = Api(null);
        var intake = new IntakeViewModel(api.Client(), Vienna, standalone: true);
        await intake.EnsureLoadedAsync();
        await intake.AddCommand.ExecuteAsync(null);

        Assert.Equal(0, CallsTo(api, "GET /api/intake/whatsapp-accounts"));
        // Im Einzelplatz gibt es keinen gemeinsamen Versand: ohne eigenen Versand bliebe jede Antwort liegen.
        Assert.True(intake.Editor.SendReplies);
        Assert.False(intake.HasUnsavedChanges);
        intake.Editor.SendReplies = false;
        Assert.Contains("Einzelplatz", intake.Editor.RepliesHint, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Given_ein_neues_Postfach_When_gespeichert_Then_fuehrt_die_Karte_durch_Pruefen_und_Testmail_und_verschwindet()
    {
        var saved = Mailbox with { ProcessedFolder = null };
        var checkedOk = saved with
        {
            LastCheck = new(DateTimeOffset.UnixEpoch, [new(MailboxCheckStep.Server, MailboxStepResult.Ok), new(MailboxCheckStep.SenderCheck, MailboxStepResult.Open)]),
        };
        var api = Api(null)
            .On($"POST {MailboxesRoute}", saved, HttpStatusCode.Created)
            .On($"POST {MailboxRoute}/check", null, HttpStatusCode.Accepted)
            .On($"POST {MailboxRoute}/test-mail", null, HttpStatusCode.Accepted);
        var intake = await Open(api);
        await intake.AddCommand.ExecuteAsync(null);
        api.On($"GET {MailboxesRoute}", new List<SpaMailboxDto> { checkedOk });

        Assert.True(await intake.SaveChangesAsync());
        var row = intake.Mailboxes.Single();
        await (row.CheckCommand.ExecutionTask ?? Task.CompletedTask);

        Assert.Equal(1, CallsTo(api, $"POST {MailboxRoute}/check"));
        Assert.Equal((true, true), (row.ShowSetup, row.IsCheckDone));

        api.On($"GET {MailboxesRoute}", new List<SpaMailboxDto> { checkedOk with { LastTestMail = new(DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch, null) } });
        await row.TestMailCommand.ExecuteAsync(null);

        Assert.False(row.ShowSetup);
    }

    [Theory]
    [InlineData(MailboxKind.Imap, "", "neu@day-spa-wien.at")]
    [InlineData(MailboxKind.Imap, "empfang", "empfang")]
    [InlineData(MailboxKind.Graph, "", "")]
    public async Task Given_eine_Adresse_Then_wird_nur_ein_leerer_Benutzername_eines_IMAP_Postfachs_damit_gefuellt(MailboxKind kind, string userName, string expected)
    {
        var intake = await Open(Api(null));
        await intake.AddCommand.ExecuteAsync(null);
        var form = intake.Editor;
        form.Kind = form.MailboxKinds.Single(k => k.Value == kind);
        form.UserName = userName;
        form.Address = " neu@day-spa-wien.at ";

        form.FillUserName();

        Assert.Equal(expected, form.UserName);
    }

    [Fact]
    public async Task Given_kein_Postfach_When_die_Maske_laedt_Then_steht_der_Leerzustand_da()
    {
        var intake = await Open(Api(null));

        Assert.True(intake.ShowEmpty);
        Assert.False(intake.HasMailbox);
        Assert.False(intake.IsPanelOpen);
    }

    [Theory]
    [InlineData(MailboxState.Ok, "Eingeschaltet", null)]
    [InlineData(MailboxState.Off, "Ausgeschaltet", null)]
    [InlineData(MailboxState.ReceiveFailed, "Fehler beim Abruf", "Letzter Abruf fehlgeschlagen: Anmeldung abgelehnt.")]
    [InlineData(MailboxState.SendFailed, "Fehler beim Versand", "Letzter Versand fehlgeschlagen: 535.")]
    [InlineData(MailboxState.Quiet, "Lange keine Mail", "Lange keine Mail")]
    public async Task Given_ein_Zustand_der_API_Then_zeigt_die_Zeile_Pille_und_Satz(MailboxState state, string pill, string? problem)
    {
        var row = (await Open(Api(Mailbox with { State = state, SendReplies = state == MailboxState.SendFailed, LastError = "Anmeldung abgelehnt", LastSendError = "535" }))).Mailboxes.Single();

        Assert.Equal((pill, problem), (row.StateText, row.Problem));
    }

    [Fact]
    public async Task Given_offenes_Formular_When_der_Schalter_ausschaltet_und_danach_gespeichert_wird_Then_bleibt_das_Postfach_aus()
    {
        var api = Api().OnJson($"PUT {MailboxRoute}/enabled", _ => Mailbox with { Enabled = false, State = MailboxState.Off });
        var intake = await Open(api);
        var row = intake.Mailboxes.Single();
        intake.Editor.Host = "neu.example";

        row.IsOn = false;

        Assert.False(Sent<MailboxEnabledInput>(api, $"PUT {MailboxRoute}/enabled").Enabled);
        Assert.Equal(("Ausgeschaltet", "neu.example"), (row.StateText, intake.Editor.Host));
        Assert.True(await intake.SaveChangesAsync());
        Assert.False(Sent<SpaMailboxInput>(api, $"PUT {MailboxRoute}").Enabled);
    }

    [Fact]
    public async Task Given_ein_Anbieter_When_gewaehlt_Then_stehen_Server_und_Ports_da_und_Eigener_Server_aendert_nichts()
    {
        var providers = new List<MailProviderDto>
        {
            new("Eigener Server", MailboxKind.Imap, null, null, null, null, null, null, null),
            new("Hoster", MailboxKind.Imap, "imap.anbieter.example", 143, MailboxSecurity.StartTls, "smtp.anbieter.example", 465, MailboxSecurity.SslOnConnect, "App-Passwort nötig."),
        };
        var form = (await Open(Api().On("GET /api/intake/mail-providers", providers))).Editor;

        form.SelectedProvider = form.Providers[1];
        Assert.Equal(("imap.anbieter.example", (decimal?)143m, MailboxSecurity.StartTls, "smtp.anbieter.example", (decimal?)465m), (form.Host, form.Port, form.Security.Value, form.SmtpHost, form.SmtpPort));
        Assert.Equal("App-Passwort nötig.", form.ProviderNote);

        form.SelectedProvider = form.Providers[0];
        Assert.Equal("imap.anbieter.example", form.Host);
    }

    [Fact]
    public async Task Given_ein_Postfach_bei_einem_bekannten_Anbieter_When_geoeffnet_Then_steht_der_Anbieter_samt_Hinweis_da()
    {
        var api = Api(Mailbox with { Host = "IMAP.gmail.com" }).On("GET /api/intake/mail-providers", new List<MailProviderDto>
        {
            new("Eigener Server", MailboxKind.Imap, null, null, null, null, null, null, null),
            new("Gmail", MailboxKind.Imap, "imap.gmail.com", 993, MailboxSecurity.SslOnConnect, "smtp.gmail.com", 465, MailboxSecurity.SslOnConnect, "App-Passwort nötig."),
        });

        var form = (await Open(api)).Editor;

        Assert.Equal(("Gmail", "App-Passwort nötig.", "IMAP.gmail.com"), (form.SelectedProvider?.Name, form.ProviderNote, form.Host));
    }

    [Fact]
    public async Task Given_ein_ausgeschaltetes_Postfach_When_Jetzt_pruefen_Then_kommen_die_Schritte_und_die_Eingabe_bleibt()
    {
        var off = Mailbox with { Enabled = false, State = MailboxState.Off };
        object current = new[] { off };
        var api = Api(off).OnJson($"GET {MailboxesRoute}", _ => current)
            .OnJson($"POST {MailboxRoute}/check", _ =>
            {
                current = new[]
                {
                    off with { LastCheck = new MailboxCheckDto(new DateTimeOffset(2026, 10, 30, 10, 45, 0, TimeSpan.Zero),
                        [new(MailboxCheckStep.Server, MailboxStepResult.Ok), new(MailboxCheckStep.SenderCheck, MailboxStepResult.Failed, "Testmail fehlt.")]) },
                };
                return new { };
            }, HttpStatusCode.Accepted);
        var intake = await Open(api);
        intake.Editor.Host = "neu.example";
        var row = intake.Mailboxes.Single();

        await row.CheckCommand.ExecuteAsync(null);

        Assert.Equal([("Server", "in Ordnung"), ("Absenderprüfung", "Fehler")], row.Steps.Select(s => (s.Label, s.State)));
        Assert.Equal("Geprüft 30.10.2026, 11:45", row.CheckedLine);
        Assert.False(row.IsChecking);
        Assert.Equal("neu.example", intake.Editor.Host);
    }

    [Fact]
    public async Task Given_der_Server_antwortet_nicht_When_Jetzt_pruefen_Then_gibt_die_Maske_nach_einer_Minute_auf()
    {
        var api = Api().On($"POST {MailboxRoute}/check", new { }, HttpStatusCode.Accepted);
        var intake = await Open(api);

        await intake.Mailboxes.Single().CheckCommand.ExecuteAsync(null);

        Assert.Equal("Noch kein Ergebnis. Den Stand später noch einmal ansehen.", intake.Mailboxes.Single().CheckNotice?.Text);
        Assert.Equal(31, CallsTo(api, $"GET {MailboxesRoute}"));

        // Neu geladen ist die Meldung überholt.
        await intake.EnsureLoadedAsync();
        Assert.Null(intake.Mailboxes.Single().CheckNotice);
    }

    [Fact]
    public async Task Given_Testmail_When_sie_ankommt_Then_stehen_Sendezeit_und_Ankunft_da()
    {
        var sent = new DateTimeOffset(2026, 10, 30, 10, 45, 0, TimeSpan.Zero);
        var answers = new Queue<MailboxTestMailDto>([new(null, null, null), new(sent, null, null), new(sent, sent.AddMinutes(1), null)]);
        MailboxTestMailDto? last = null;
        var api = Api().On($"POST {MailboxRoute}/test-mail", new { }, HttpStatusCode.Accepted);
        var intake = await Open(api);
        api.OnJson($"GET {MailboxesRoute}", _ => new[] { Mailbox with { LastTestMail = last = answers.Count > 0 ? answers.Dequeue() : last } });
        var row = intake.Mailboxes.Single();

        await row.TestMailCommand.ExecuteAsync(null);

        Assert.Equal("Gesendet 30.10.2026, 11:45, angekommen 30.10.2026, 11:46", row.TestLine);
        Assert.False(row.IsTesting);
    }

    [Fact]
    public async Task Given_Erkennung_und_Modell_When_gespeichert_Then_gehen_beide_mit()
    {
        var api = Api();
        var intake = await Open(api);

        intake.Editor.RecognizesByRules = true;
        intake.Editor.SelectedModel = intake.Editor.Models[2];
        Assert.True(await intake.SaveChangesAsync());

        var put = Sent<SpaMailboxInput>(api, $"PUT {MailboxRoute}");
        Assert.Equal((PatternRecognition.RulesOnly, PatternModel.Local), (put.PatternRecognition, put.PatternModel));
    }

    [Fact]
    public async Task Given_ein_Postfach_When_gespeichert_Then_PUT_ohne_Passwort_wenn_leer()
    {
        var api = Api();
        var intake = await Open(api);

        intake.Editor.Address = "buchung@day-spa-wien.at";
        Assert.True(intake.HasUnsavedChanges);
        Assert.True(await intake.SaveChangesAsync());

        var put = Sent<SpaMailboxInput>(api, $"PUT {MailboxRoute}");
        Assert.Null(put.Secret);
        Assert.Equal(("buchung@day-spa-wien.at", "imap.hoster.example", 993, MailboxSecurity.SslOnConnect, "anfragen@day-spa-wien.at", MailboxKind.Imap, true),
            (put.Address, put.Host, put.Port, put.Security, put.UserName, put.Kind, put.Enabled));
        Assert.Equal("Verarbeitet", put.ProcessedFolder);
        Assert.Equal("Gespeichert", intake.Toast.Text);
        Assert.False(intake.HasUnsavedChanges);
    }

    [Fact]
    public async Task Given_Passwort_eingetragen_Then_PUT_mit_Secret_und_danach_ist_das_Feld_leer()
    {
        var api = Api();
        var intake = await Open(api);

        intake.Editor.Secret = "geheim-123";
        Assert.True(intake.HasUnsavedChanges);
        Assert.True(await intake.SaveChangesAsync());

        Assert.Equal("geheim-123", Sent<SpaMailboxInput>(api, $"PUT {MailboxRoute}").Secret);
        Assert.Equal("", intake.Editor.Secret);
        Assert.False(intake.HasUnsavedChanges);
    }

    [Fact]
    public async Task Given_kein_Postfach_When_ein_IMAP_Postfach_angelegt_wird_Then_PUT_mit_allen_Feldern()
    {
        var api = Api(null);
        var intake = await Open(api);
        await intake.AddCommand.ExecuteAsync(null);

        intake.Editor.Name = "Empfang";
        intake.Editor.Address = "anfragen@day-spa-wien.at";
        intake.Editor.Host = "imap.hoster.example";
        intake.Editor.Port = 143m;
        intake.Editor.Security = SecurityOption.For()[1];
        intake.Editor.UserName = "anfragen";
        intake.Editor.Secret = "geheim";
        Assert.True(await intake.SaveChangesAsync());

        var put = Sent<SpaMailboxInput>(api, $"POST {MailboxesRoute}");
        Assert.Equal(new SpaMailboxInput(MailboxKind.Imap, "anfragen@day-spa-wien.at", true, "imap.hoster.example", 143, MailboxSecurity.StartTls, "anfragen", null, null, null, null,
            "geheim", Name: "Empfang", PatternRecognition: PatternRecognition.RulesAndAi, PatternModel: PatternModel.Default), put);
        Assert.True(intake.HasMailbox);
        Assert.Equal("Empfang", intake.Current?.Name);
    }

    [Fact]
    public async Task Given_Microsoft_365_When_gespeichert_Then_PUT_mit_Verzeichnis_Anwendung_und_Client_Geheimnis()
    {
        var api = Api(null);
        var intake = await Open(api);

        await intake.AddCommand.ExecuteAsync(null);
        intake.Editor.Name = "Empfang";
        intake.Editor.Kind = MailboxKindOption.For()[1];
        Assert.Equal("Client-Geheimnis", intake.Editor.SecretLabel);
        Assert.True(intake.Editor.IsGraph);
        intake.Editor.Address = "anfragen@day-spa-wien.at";
        intake.Editor.DirectoryTenantId = "11111111-2222-3333-4444-555555555555";
        intake.Editor.ClientId = "66666666-7777-8888-9999-000000000000";
        intake.Editor.Secret = "client-geheimnis";
        Assert.True(await intake.SaveChangesAsync());

        var put = Sent<SpaMailboxInput>(api, $"POST {MailboxesRoute}");
        Assert.Equal((MailboxKind.Graph, "11111111-2222-3333-4444-555555555555", "66666666-7777-8888-9999-000000000000", "client-geheimnis"),
            (put.Kind, put.DirectoryTenantId, put.ClientId, put.Secret));
    }

    [Fact]
    public async Task Given_ein_gespeichertes_Passwort_When_die_Art_gewechselt_wird_Then_gilt_es_nicht_mehr_und_ein_eingetipptes_wird_verworfen()
    {
        var intake = await Open(Api());
        intake.Editor.Secret = "eingetippt";

        intake.Editor.Kind = MailboxKindOption.For()[1];

        Assert.Equal("", intake.Editor.Secret);
        Assert.Equal("", intake.Editor.SecretHelp);
        intake.Editor.Kind = MailboxKindOption.For()[0];
        Assert.Equal("Leer behält den Wert.", intake.Editor.SecretHelp);
    }

    [Fact]
    public async Task Given_Antworten_aus_dem_Postfach_When_eingeschaltet_Then_erscheinen_SMTP_und_Ablage_nur_bei_IMAP()
    {
        var api = Api();
        var intake = await Open(api);
        Assert.False(intake.Editor.ShowSmtp);

        intake.Editor.SendReplies = true;
        Assert.True(intake.Editor.ShowSmtp);
        Assert.True(intake.Editor.ShowSentFolder);
        intake.Editor.SmtpHost = "smtp.hoster.example";
        intake.Editor.SmtpPort = 465m;
        intake.Editor.SmtpSecurity = SecurityOption.For()[0];
        intake.Editor.SentFolder = "Gesendet";
        Assert.True(await intake.SaveChangesAsync());

        var put = Sent<SpaMailboxInput>(api, $"PUT {MailboxRoute}");
        Assert.Equal((true, "smtp.hoster.example", 465, MailboxSecurity.SslOnConnect, true, "Gesendet"), (put.SendReplies, put.SmtpHost, put.SmtpPort, put.SmtpSecurity, put.SaveSentCopy, put.SentFolder));

        intake.Editor.SaveSentCopy = false;
        Assert.False(intake.Editor.ShowSentFolder);
        intake.Editor.Kind = MailboxKindOption.For()[1];
        Assert.False(intake.Editor.ShowSmtp);
    }

    [Fact]
    public async Task Given_die_API_lehnt_das_Postfach_ab_When_gespeichert_Then_steht_der_Fehler_da_und_die_Eingabe_bleibt()
    {
        var api = Api().On($"PUT {MailboxRoute}", new { errors = new { host = HostMissing } }, HttpStatusCode.BadRequest);
        var intake = await Open(api);
        intake.Editor.Host = "";

        Assert.False(await intake.SaveChangesAsync());

        Assert.Equal("Server fehlt.", intake.Error);
        Assert.True(intake.HasUnsavedChanges);
        Assert.Equal("", intake.Editor.Host);
    }

    [Fact]
    public async Task Given_geaenderte_Felder_When_verworfen_Then_steht_der_gespeicherte_Stand_wieder_da()
    {
        var intake = await Open(Api());
        intake.Editor.Host = "anders.example";
        intake.Editor.Secret = "x";
        intake.Editor.SendReplies = true;

        intake.Discard();

        Assert.Equal(("imap.hoster.example", "", false), (intake.Editor.Host, intake.Editor.Secret, intake.Editor.SendReplies));
        Assert.False(intake.HasUnsavedChanges);
    }

    [Fact]
    public async Task Given_ein_Postfach_When_Entfernen_bestaetigt_Then_DELETE_und_Leerzustand()
    {
        var api = Api();
        var dialogs = new FakeDialogs().Answer(ConfirmChoice.Confirmed);
        var intake = await Open(api, dialogs);

        await intake.RemoveCommand.ExecuteAsync(null);

        Assert.Equal(1, CallsTo(api, $"DELETE {MailboxRoute}"));
        Assert.False(intake.HasMailbox);
        Assert.True(intake.ShowEmpty);
        Assert.False(intake.IsPanelOpen);
        Assert.Equal("Postfach entfernt", intake.Toast.Text);
        Assert.Equal("Postfach entfernen?", dialogs.AssertRules().Asked.Single().Title);
    }

    private static readonly SpaMailboxDto Second = Mailbox with { Id = Guid.NewGuid(), Name = "Buchhaltung", Address = "buero@day-spa-wien.at", Enabled = false };

    private static StubApi TwoBoxes() => Api()
        .On($"GET {MailboxesRoute}", new List<SpaMailboxDto> { Mailbox, Second })
        .OnJson($"PUT {MailboxesRoute}/{Second.Id}", body => Stored(JsonSerializer.Deserialize<SpaMailboxInput>(body!, ApiClient.Json)!) with { Id = Second.Id });

    [Fact]
    public async Task Given_zwei_Postfaecher_When_waehrend_des_Pruefens_gewechselt_und_gespeichert_wird_Then_trifft_PUT_das_gewaehlte()
    {
        object current = new[] { Mailbox, Second };
        var api = TwoBoxes().OnJson($"GET {MailboxesRoute}", _ => current)
            .OnJson($"POST {MailboxRoute}/check", _ =>
            {
                current = new[] { Mailbox with { LastCheck = new MailboxCheckDto(Mailbox.LastCheckedAt!.Value, []) }, Second };
                return new { };
            }, HttpStatusCode.Accepted);
        var intake = await Open(api, interval: TimeSpan.FromMilliseconds(200));

        Assert.Equal([("Buchhaltung", false), ("Empfang", true)], intake.Mailboxes.Select(r => (r.Name, r.IsOn)));
        await intake.EditAsync(intake.Mailboxes[1]);
        Assert.Equal("anfragen@day-spa-wien.at", intake.Editor.Address);

        var check = intake.Current!.CheckCommand.ExecuteAsync(null);
        await intake.EditAsync(intake.Mailboxes[0]);
        await check;

        Assert.Equal("buero@day-spa-wien.at", intake.Editor.Address);
        Assert.All(intake.Mailboxes, r => Assert.Null(r.CheckNotice));
        intake.Editor.Host = "neu.example";
        Assert.True(await intake.SaveChangesAsync());
        Assert.Equal("neu.example", Sent<SpaMailboxInput>(api, $"PUT {MailboxesRoute}/{Second.Id}").Host);
    }

    [Fact]
    public async Task Given_ein_Postfach_When_eines_hinzugefuegt_und_beide_entfernt_werden_Then_ist_erst_das_naechste_gewaehlt_dann_der_Leerzustand_da()
    {
        var added = Guid.NewGuid();
        var api = Api()
            .OnJson($"POST {MailboxesRoute}", body => Stored(JsonSerializer.Deserialize<SpaMailboxInput>(body!, ApiClient.Json)!) with { Id = added }, HttpStatusCode.Created)
            .On($"DELETE {MailboxesRoute}/{added}", null, HttpStatusCode.NoContent);
        var intake = await Open(api, new FakeDialogs().Answer(ConfirmChoice.Confirmed).Answer(ConfirmChoice.Confirmed));

        await intake.AddCommand.ExecuteAsync(null);
        Assert.Equal(("", "", false), (intake.Editor.Name, intake.Editor.Address, intake.HasMailbox));
        intake.Editor.Name = "Buchhaltung";
        intake.Editor.Address = "buero@day-spa-wien.at";
        Assert.True(await intake.SaveChangesAsync());
        Assert.Equal(["Buchhaltung", "Empfang"], intake.Mailboxes.Select(r => r.Name));
        Assert.Equal(added, intake.Mailboxes.Single(r => r.IsCurrent).Id);

        await intake.RemoveCommand.ExecuteAsync(null);
        Assert.False(intake.IsPanelOpen);
        Assert.Equal(["Empfang"], intake.Mailboxes.Select(r => r.Name));

        await intake.EditAsync(intake.Mailboxes[0]);
        await intake.RemoveCommand.ExecuteAsync(null);
        Assert.Empty(intake.Mailboxes);
        Assert.True(intake.ShowEmpty);
        Assert.False(intake.HasUnsavedChanges);
    }

    [Fact]
    public async Task Given_ungespeicherte_Aenderungen_When_die_Auswahl_wechselt_Then_fragt_die_Maske()
    {
        var dialogs = new FakeDialogs().Answer(ConfirmChoice.Cancelled).Answer(ConfirmChoice.Alternative);
        var intake = await Open(TwoBoxes(), dialogs);
        await intake.EditAsync(intake.Mailboxes[1]);
        intake.Editor.Host = "neu.example";

        await intake.EditAsync(intake.Mailboxes[0]);
        Assert.Equal((MailboxId, "neu.example"), (intake.Current?.Id, intake.Editor.Host));

        await intake.EditAsync(intake.Mailboxes[0]);
        Assert.Equal(Second.Id, intake.Current?.Id);
        Assert.Equal("buero@day-spa-wien.at", intake.Editor.Address);
        Assert.False(intake.HasUnsavedChanges);
        Assert.Equal(2, dialogs.AssertRules().Asked.Count);
    }

    [Fact]
    public async Task Given_die_API_lehnt_die_Bezeichnung_ab_When_gespeichert_Then_steht_der_Fehler_am_Feld()
    {
        var api = Api().On($"PUT {MailboxRoute}", new { errors = new { name = NameTaken } }, HttpStatusCode.BadRequest);
        var intake = await Open(api);
        intake.Editor.Name = "Buchhaltung";

        Assert.False(await intake.SaveChangesAsync());

        Assert.Equal("Diese Bezeichnung gibt es schon.", intake.Editor.NameError);
    }

    [Fact]
    public async Task Given_ein_Postfach_When_Entfernen_gefragt_Then_nennt_die_Rueckfrage_Passwort_bei_IMAP_und_Client_Geheimnis_bei_Microsoft_365()
    {
        var imapDialogs = new FakeDialogs().Answer(ConfirmChoice.Cancelled);
        var imap = await Open(Api(), imapDialogs);
        await imap.RemoveCommand.ExecuteAsync(null);

        var graphDialogs = new FakeDialogs().Answer(ConfirmChoice.Cancelled);
        var graph = await Open(Api(Mailbox with { Kind = MailboxKind.Graph }), graphDialogs);
        await graph.RemoveCommand.ExecuteAsync(null);

        Assert.Contains("das gespeicherte Passwort wird gelöscht", imapDialogs.AssertRules().Asked.Single().Message, StringComparison.Ordinal);
        Assert.Contains("das gespeicherte Client-Geheimnis wird gelöscht", graphDialogs.AssertRules().Asked.Single().Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Given_ein_Postfach_When_Entfernen_abgebrochen_Then_bleibt_alles_wie_es_ist()
    {
        var api = Api();
        var intake = await Open(api, new FakeDialogs().Answer(ConfirmChoice.Cancelled));

        await intake.RemoveCommand.ExecuteAsync(null);

        Assert.Equal(0, CallsTo(api, $"DELETE {MailboxRoute}"));
        Assert.True(intake.HasMailbox);
        Assert.Equal("anfragen@day-spa-wien.at", intake.Editor.Address);
    }

    [Fact]
    public async Task Given_ungespeichertes_Postfach_When_der_Bereich_verlassen_wird_Then_fragt_die_Maske()
    {
        var dialogs = new FakeDialogs().Answer(ConfirmChoice.Alternative);
        var shell = new ShellViewModel(Api().Client(), TestData.Owner(), null, TimeProvider.System, new ThemeController(new MemorySettingsStore()), "Test", () => Task.CompletedTask);
        shell.AdminPage.Dialogs = dialogs;
        shell.AdminPage.SelectedArea = shell.AdminPage.Areas.Single(a => a.Key == "intake");
        await shell.AdminPage.InitializeAsync();
        var intake = shell.AdminPage.Intake!;
        Assert.Same(intake, shell.AdminPage.Content);
        await intake.EnsureLoadedAsync();
        await intake.EditAsync(intake.Mailboxes[0]);
        intake.Editor.Address = "neu@day-spa-wien.at";

        shell.AdminPage.SelectedArea = shell.AdminPage.Areas.Single(a => a.Key == "ai");
        await Task.Yield();

        var asked = Assert.Single(dialogs.AssertRules().Asked);
        Assert.Equal("Änderungen speichern?", asked.Title);
        Assert.Contains("Postfach & Nummern", asked.Message);
        Assert.Same(shell.AdminPage.Ai, shell.AdminPage.Content);
        Assert.Equal("anfragen@day-spa-wien.at", intake.Editor.Address);
    }

    [Fact]
    public void Given_Rezeptionistin_Then_fehlen_Postfach_KI_und_Handbuch()
    {
        var shell = new ShellViewModel(Api().Client(), TestData.Reception(), null, TimeProvider.System, new ThemeController(new MemorySettingsStore()), "Test", () => Task.CompletedTask);

        Assert.DoesNotContain(shell.AdminPage.Areas, a => a.Title is "Postfach & Nummern" or "KI" or "Handbuch");
        Assert.Null(shell.AdminPage.Intake);
        Assert.Null(shell.AdminPage.Ai);
        Assert.Null(shell.AdminPage.Handbook);
    }

    [Fact]
    public void Given_Standortleitung_Then_hat_sie_das_Handbuch_aber_weder_Postfach_noch_KI()
    {
        var shell = new ShellViewModel(Api().Client(), TestData.Manager(), null, TimeProvider.System, new ThemeController(new MemorySettingsStore()), "Test", () => Task.CompletedTask);

        Assert.NotNull(shell.AdminPage.Handbook);
        Assert.Null(shell.AdminPage.Intake);
        Assert.Null(shell.AdminPage.Ai);
    }

    // ---------- Absenderregeln ----------

    [Fact]
    public async Task Given_eine_Absenderregel_newsletter_When_sie_angelegt_wird_Then_POST_mit_Muster_Plattform_und_Verarbeitung()
    {
        var api = Api(Mailbox, TreatwellRule).OnJson($"POST {RulesRoute}", body =>
        {
            var input = JsonSerializer.Deserialize<SenderRuleInput>(body!, ApiClient.Json)!;
            return new SenderRuleDto(NewsletterRuleId, input.Pattern, input.Platform, input.Handling, input.Active, input.Note);
        }, HttpStatusCode.Created);
        var intake = await Open(api);
        var rules = intake.SenderRules;
        // Ohne Adresse ist „Regel hinzufügen“ aktiv; der Klick meldet den Fehler am Feld, setzt den Fokus dorthin und sendet nichts.
        Assert.True(rules.AddCommand.CanExecute(null));
        await rules.AddCommand.ExecuteAsync(null);
        Assert.Equal(("Adresse oder Domain eintragen, zum Beispiel plattform.example.", SenderRulesViewModel.PatternField), (rules.PatternError, rules.FocusTarget));
        Assert.DoesNotContain(api.Calls, c => c.Route == $"POST {RulesRoute}");

        rules.NewPattern = "  newsletter@plattform.example ";
        Assert.Null(rules.PatternError);
        rules.NewPlatform = PlatformOption.For()[1];
        rules.NewHandling = HandlingOption.For()[3];
        Assert.True(rules.AddCommand.CanExecute(null));
        await rules.AddCommand.ExecuteAsync(null);

        Assert.Equal(new SenderRuleInput("newsletter@plattform.example", SenderPlatform.Other, SenderHandling.Ignore, true, null), Sent<SenderRuleInput>(api, $"POST {RulesRoute}"));
        Assert.Equal("Regel für newsletter@plattform.example angelegt.", rules.Message);
        Assert.Equal(["newsletter@plattform.example", "treatwell.at"], rules.Rules.Select(r => r.Pattern));
        Assert.Equal(("", ""), (rules.NewPattern, rules.NewNote));
        Assert.False(intake.HasUnsavedChanges);
    }

    [Fact]
    public async Task Given_eine_Notiz_When_die_Regel_angelegt_wird_Then_geht_sie_getrimmt_mit()
    {
        var api = Api(Mailbox).OnJson($"POST {RulesRoute}", body =>
        {
            var input = JsonSerializer.Deserialize<SenderRuleInput>(body!, ApiClient.Json)!;
            return new SenderRuleDto(NewsletterRuleId, input.Pattern, input.Platform, input.Handling, input.Active, input.Note);
        }, HttpStatusCode.Created);
        var rules = (await Open(api)).SenderRules;

        rules.NewPattern = "plattform.example";
        rules.NewNote = "  Werbung ";
        await rules.AddCommand.ExecuteAsync(null);

        Assert.Equal("Werbung", Sent<SenderRuleInput>(api, $"POST {RulesRoute}").Note);
        Assert.False(rules.ShowEmpty);
    }

    [Fact]
    public async Task Given_die_API_lehnt_die_Regel_ab_When_sie_angelegt_wird_Then_steht_der_Fehler_da_und_das_Muster_bleibt()
    {
        var api = Api(Mailbox).On($"POST {RulesRoute}", new { errors = new { pattern = PatternInvalid } }, HttpStatusCode.BadRequest);
        var rules = (await Open(api)).SenderRules;
        rules.NewPattern = "kein muster";

        await rules.AddCommand.ExecuteAsync(null);

        Assert.Equal("Keine gültige Adresse oder Domain.", rules.PatternError);
        Assert.Equal("kein muster", rules.NewPattern);
        Assert.Empty(rules.Rules);
        Assert.True(rules.ShowEmpty);
    }

    private const string HandlingRejected = "Mit Platzhalter in der Domain geht nur Vormerken oder Vorschlag.";

    private static object HandlingProblem() => new { errors = new { handling = new[] { HandlingRejected } } };

    [Fact]
    public async Task Given_die_API_lehnt_die_Verarbeitung_ab_When_die_Regel_angelegt_wird_Then_steht_der_Fehler_am_Feld()
    {
        var api = Api(Mailbox).On($"POST {RulesRoute}", HandlingProblem(), HttpStatusCode.BadRequest);
        var rules = (await Open(api)).SenderRules;
        rules.NewPattern = "*.plattform.example";

        await rules.AddCommand.ExecuteAsync(null);

        Assert.Equal((HandlingRejected, SenderRulesViewModel.HandlingField, null), (rules.HandlingError, rules.FocusTarget, rules.Message));
        rules.NewHandling = rules.Handlings[1];
        Assert.Null(rules.HandlingError);
    }

    [Fact]
    public async Task Given_eine_Fehlerleiste_beim_Anlegen_When_ein_Feld_geaendert_wird_Then_verschwindet_sie()
    {
        var api = Api(Mailbox).On($"POST {RulesRoute}", new { title = "Diese Regel gibt es schon." }, HttpStatusCode.Conflict);
        var rules = (await Open(api)).SenderRules;
        rules.NewPattern = "plattform.example";

        foreach (var change in new Action[]
        {
            () => rules.NewPattern = "andere.example", () => rules.NewPlatform = rules.Platforms[1],
            () => rules.NewHandling = rules.Handlings[1], () => rules.NewNote = "x",
        })
        {
            await rules.AddCommand.ExecuteAsync(null);
            Assert.True(rules.HasMessage);
            change();
            Assert.False(rules.HasMessage);
        }
    }

    [Fact]
    public async Task Given_die_API_lehnt_die_Verarbeitung_einer_Zeile_ab_Then_steht_der_Fehler_an_der_Zeile()
    {
        var api = Api(Mailbox, TreatwellRule).On($"PUT {RulesRoute}/{TreatwellRuleId}", HandlingProblem(), HttpStatusCode.BadRequest);
        var rules = (await Open(api)).SenderRules;
        var row = rules.Rules.Single();

        row.Handling = row.Handlings[2];
        await rules.IdleAsync();

        Assert.Equal((SenderHandling.Automatic, HandlingRejected, null), (row.Handling.Value, row.HandlingError, rules.Message));
        // Die nächste Änderung nimmt den Fehler weg, schon bevor der Server geantwortet hat.
        var slow = new TaskCompletionSource();
        api.Hold($"PUT {RulesRoute}/{TreatwellRuleId}", slow.Task);
        row.Active = false;
        Assert.Null(row.HandlingError);
        slow.SetResult();
        await rules.IdleAsync();
    }

    [Fact]
    public async Task Given_eine_Regel_When_die_Verarbeitung_umgestellt_wird_Then_PUT_der_Zeile()
    {
        var api = Api(Mailbox, TreatwellRule).OnJson($"PUT {RulesRoute}/{TreatwellRuleId}", body =>
        {
            var input = JsonSerializer.Deserialize<SenderRuleInput>(body!, ApiClient.Json)!;
            return new SenderRuleDto(TreatwellRuleId, input.Pattern, input.Platform, input.Handling, input.Active, input.Note);
        });
        var intake = await Open(api);
        var row = intake.SenderRules.Rules.Single();

        row.Handling = HandlingOption.For()[2];
        await intake.SenderRules.IdleAsync();

        Assert.Equal(new SenderRuleInput("treatwell.at", SenderPlatform.Treatwell, SenderHandling.Suggest, true, "Vorbelegt"), Sent<SenderRuleInput>(api, $"PUT {RulesRoute}/{TreatwellRuleId}"));
        Assert.Equal(SenderHandling.Suggest, row.Handling.Value);
        Assert.False(intake.HasUnsavedChanges);
    }

    [Fact]
    public async Task Given_eine_Regel_When_Plattform_und_Aktiv_geaendert_werden_Then_je_ein_PUT_mit_dem_neuen_Wert()
    {
        var api = Api(Mailbox, TreatwellRule).OnJson($"PUT {RulesRoute}/{TreatwellRuleId}", body =>
        {
            var input = JsonSerializer.Deserialize<SenderRuleInput>(body!, ApiClient.Json)!;
            return new SenderRuleDto(TreatwellRuleId, input.Pattern, input.Platform, input.Handling, input.Active, input.Note);
        });
        var rules = (await Open(api)).SenderRules;
        var row = rules.Rules.Single();

        row.Platform = PlatformOption.For()[1];
        await rules.IdleAsync();
        row.Active = false;
        await rules.IdleAsync();

        var bodies = api.Calls.Where(c => c.Route == $"PUT {RulesRoute}/{TreatwellRuleId}").Select(c => JsonSerializer.Deserialize<SenderRuleInput>(c.Body!, ApiClient.Json)!).ToList();
        Assert.Equal([(SenderPlatform.Other, true), (SenderPlatform.Other, false)], bodies.Select(b => (b.Platform, b.Active)));
    }

    [Fact]
    public async Task Given_ein_langsamer_PUT_When_ein_zweites_Feld_derselben_Zeile_geaendert_wird_Then_geht_keine_Aenderung_verloren()
    {
        var slow = new TaskCompletionSource();
        var api = Api(Mailbox, TreatwellRule).OnJson($"PUT {RulesRoute}/{TreatwellRuleId}", body =>
        {
            var input = JsonSerializer.Deserialize<SenderRuleInput>(body!, ApiClient.Json)!;
            return new SenderRuleDto(TreatwellRuleId, input.Pattern, input.Platform, input.Handling, input.Active, input.Note);
        }).Hold($"PUT {RulesRoute}/{TreatwellRuleId}", slow.Task);
        var rules = (await Open(api)).SenderRules;
        var row = rules.Rules.Single();

        row.Platform = PlatformOption.For()[1];
        row.Active = false;
        slow.SetResult();
        await rules.IdleAsync();

        var last = api.Calls.Where(c => c.Route == $"PUT {RulesRoute}/{TreatwellRuleId}").Select(c => JsonSerializer.Deserialize<SenderRuleInput>(c.Body!, ApiClient.Json)!).Last();
        Assert.Equal((SenderPlatform.Other, false), (last.Platform, last.Active));
        Assert.Equal((SenderPlatform.Other, false), (row.Platform.Value, row.Active));
    }

    [Fact]
    public async Task Given_ein_laufender_PUT_When_die_Regel_geloescht_wird_und_der_PUT_404_meldet_Then_keine_Fehlermeldung()
    {
        var slow = new TaskCompletionSource();
        var api = Api(Mailbox, TreatwellRule)
            .On($"PUT {RulesRoute}/{TreatwellRuleId}", new { title = "Gibt es nicht mehr." }, HttpStatusCode.NotFound)
            .Hold($"PUT {RulesRoute}/{TreatwellRuleId}", slow.Task)
            .On($"DELETE {RulesRoute}/{TreatwellRuleId}", null, HttpStatusCode.NoContent);
        var rules = (await Open(api, new FakeDialogs().Answer(ConfirmChoice.Confirmed))).SenderRules;
        var row = rules.Rules.Single();

        row.Active = false;
        await row.DeleteCommand.ExecuteAsync(null);
        slow.SetResult();
        await rules.IdleAsync();

        Assert.Equal("Regel für treatwell.at gelöscht.", rules.Message);
    }

    [Fact]
    public async Task Given_eine_Notiz_When_das_Feld_verlassen_wird_Then_PUT_nur_bei_Aenderung_und_getrimmt()
    {
        var api = Api(Mailbox, TreatwellRule).OnJson($"PUT {RulesRoute}/{TreatwellRuleId}", body =>
        {
            var input = JsonSerializer.Deserialize<SenderRuleInput>(body!, ApiClient.Json)!;
            return new SenderRuleDto(TreatwellRuleId, input.Pattern, input.Platform, input.Handling, input.Active, input.Note);
        });
        var rules = (await Open(api)).SenderRules;
        var row = rules.Rules.Single();

        await row.CommitNoteAsync();
        Assert.Equal(0, CallsTo(api, $"PUT {RulesRoute}/{TreatwellRuleId}"));

        row.Note = "  Neu und wichtig ";
        await row.CommitNoteAsync();
        await rules.IdleAsync();
        Assert.Equal("Neu und wichtig", Sent<SenderRuleInput>(api, $"PUT {RulesRoute}/{TreatwellRuleId}").Note);

        await row.CommitNoteAsync();
        Assert.Equal(1, CallsTo(api, $"PUT {RulesRoute}/{TreatwellRuleId}"));
    }

    [Fact]
    public async Task Given_die_API_lehnt_die_Aenderung_ab_Then_springt_die_Zeile_zurueck_und_die_Meldung_nennt_den_Grund()
    {
        var api = Api(Mailbox, TreatwellRule).On($"PUT {RulesRoute}/{TreatwellRuleId}", new { title = "Gibt es nicht mehr." }, HttpStatusCode.NotFound);
        var rules = (await Open(api)).SenderRules;
        var row = rules.Rules.Single();

        row.Handling = HandlingOption.For()[2];
        await rules.IdleAsync();

        Assert.Equal(SenderHandling.Automatic, row.Handling.Value);
        Assert.Equal("Gibt es nicht mehr.", rules.Message);
    }

    [Fact]
    public async Task Given_eine_Regel_When_Loeschen_bestaetigt_Then_Rueckfrage_und_DELETE()
    {
        var api = Api(Mailbox, TreatwellRule, NewsletterRule).On($"DELETE {RulesRoute}/{NewsletterRuleId}", null, HttpStatusCode.NoContent);
        var dialogs = new FakeDialogs().Answer(ConfirmChoice.Confirmed);
        var rules = (await Open(api, dialogs)).SenderRules;

        await rules.Rules.Single(r => r.Pattern == "newsletter@plattform.example").DeleteCommand.ExecuteAsync(null);

        Assert.Equal(1, CallsTo(api, $"DELETE {RulesRoute}/{NewsletterRuleId}"));
        Assert.Equal(["treatwell.at"], rules.Rules.Select(r => r.Pattern));
        Assert.Equal("Regel für newsletter@plattform.example gelöscht.", rules.Message);
        Assert.Equal("Regel löschen?", dialogs.AssertRules().Asked.Single().Title);
    }

    [Fact]
    public async Task Given_eine_Regel_When_Loeschen_abgebrochen_Then_kein_DELETE()
    {
        var api = Api(Mailbox, TreatwellRule);
        var rules = (await Open(api, new FakeDialogs().Answer(ConfirmChoice.Cancelled))).SenderRules;

        await rules.Rules.Single().DeleteCommand.ExecuteAsync(null);

        Assert.DoesNotContain(api.Calls, c => c.Route.StartsWith("DELETE ", StringComparison.Ordinal));
        Assert.Single(rules.Rules);
    }

    [Fact]
    public async Task Given_keine_Regel_Then_sagt_die_Maske_wie_die_Annahme_dann_arbeitet()
    {
        var rules = (await Open(Api(Mailbox))).SenderRules;

        Assert.True(rules.ShowEmpty);
        Assert.False(rules.HasRules);
    }
}
