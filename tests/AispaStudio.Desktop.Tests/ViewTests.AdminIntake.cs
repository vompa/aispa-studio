using System.Text.Json;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels;
using AispaStudio.Desktop.Views;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>R05 Slice 97 (Ä191): native Maske „Postfach &amp; Nummern“ im Fenster: Eingabe per Tastatur, Strg+S, Absenderregel per Klick, maskiertes Passwort, Scans.</summary>
public sealed partial class ViewTests
{
    private static readonly string[] ServerMissing = ["Server fehlt."];

    private static readonly Guid TreatwellRuleId = Guid.Parse("00000000-0000-0000-0000-0000000c9701");

    private static readonly Guid IntakeMailboxId = Guid.Parse("00000000-0000-0000-0000-0000000c9702");

    private static readonly SpaMailboxDto IntakeMailbox = new(
        IntakeMailboxId, "Empfang", MailboxKind.Imap, "anfragen@day-spa-wien.at", true, "imap.hoster.example", 993, MailboxSecurity.SslOnConnect, "anfragen@day-spa-wien.at", "INBOX", null,
        null, null, true, SpaSample.At(10), null, false, null, 587, MailboxSecurity.StartTls, null, true, null,
        State: MailboxState.Ok, Today: new(14, 9, 3), AuthServerId: "mx.hoster.example", SenderCheckReady: true, LastSuccessAt: SpaSample.At(10),
        LastCheck: new(SpaSample.At(9), [new(MailboxCheckStep.Server, MailboxStepResult.Ok), new(MailboxCheckStep.SignIn, MailboxStepResult.Ok),
            new(MailboxCheckStep.Folder, MailboxStepResult.Ok), new(MailboxCheckStep.Send, MailboxStepResult.Skipped), new(MailboxCheckStep.SenderCheck, MailboxStepResult.Ok)]),
        LastTestMail: new(SpaSample.At(9), SpaSample.At(9), null));

    private static readonly Guid SecondMailboxId = Guid.Parse("00000000-0000-0000-0000-0000000c9703");

    private static readonly SpaMailboxDto BrokenMailbox = IntakeMailbox with
    {
        Id = SecondMailboxId,
        Name = "Wellnessbereich",
        Address = "wellness-und-gutscheine.anfragen@day-spa-wien-mitte.example",
        Kind = MailboxKind.Graph,
        DirectoryTenantId = "6b1f0c52-day-spa-wien",
        ClientId = "a41d9e07-postfach",
        SendReplies = false,
        State = MailboxState.ReceiveFailed,
        LastError = "Anmeldung abgelehnt",
        Today = new(3, 2, 1),
        AuthServerId = null,
        SenderCheckReady = false,
        LastCheck = null,
        LastTestMail = null,
    };

    private static readonly List<WhatsAppAccountDto> IntakeWhatsAppAccounts =
    [
        new(Guid.Parse("00000000-0000-0000-0000-0000000c9704"), "Empfang", null, WhatsAppProvider.Meta, "+436601234567", "106540352242922", null, true, true,
            "https://buchen.day-spa-wien.example/api/hooks/whatsapp/00000000-0000-0000-0000-0000000c9704", "q7N0pJk3uXr9dZ2mVbT5yHc8aLe1wFs6gQ4iRzKoP0A", true, SpaSample.At(9), true, null, LastReceivedAt: SpaSample.At(8)),
        new(Guid.Parse("00000000-0000-0000-0000-0000000c9705"), "Wellnessbereich", null, WhatsAppProvider.Twilio, "+436609876543", null, "AC00000000000000000000000000000000", true, false,
            "https://buchen.day-spa-wien.example/api/hooks/twilio/messages/00000000-0000-0000-0000-0000000c9705", null, true, SpaSample.At(9), false, "Twilio lehnt die Anmeldung ab. Account SID und Auth-Token prüfen."),
    ];

    private static StubApi TwoMailboxes() => IntakeApi()
        .On("GET /api/intake/mailboxes", new List<SpaMailboxDto> { IntakeMailbox, BrokenMailbox })
        .On("GET /api/intake/mailboxes/alerts", new List<MailboxAlertDto>
        {
            new(SecondMailboxId, true, "Postfach „Wellnessbereich“ wird nicht abgerufen: Die Anmeldung wurde abgelehnt, das Client-Geheimnis ist abgelaufen."),
        });

    private static async Task<IntakeViewModel> EditFirstMailbox(ShellViewModel shell)
    {
        var intake = shell.AdminPage.Intake!;
        await intake.Mailboxes[0].EditCommand.ExecuteAsync(null);
        await Pump(Settling);
        return intake;
    }

    private static StubApi IntakeApi(StubApi? api = null) => (api ?? Api())
        .On("GET /api/intake/mailboxes", new List<SpaMailboxDto> { IntakeMailbox })
        .On("GET /api/intake/routes", new List<IntakeRouteDto> { new(Guid.NewGuid(), BookingChannel.Sms, "+4366412345678", null), new(Guid.NewGuid(), BookingChannel.Email, "anfragen@day-spa-wien.at", null) })
        .On("GET /api/intake/mail-providers", new List<MailProviderDto>
        {
            new("Eigener Server", MailboxKind.Imap, null, null, null, null, null, null, null),
            new("Gmail", MailboxKind.Imap, "imap.gmail.com", 993, MailboxSecurity.SslOnConnect, "smtp.gmail.com", 465, MailboxSecurity.SslOnConnect, "Sie brauchen ein App-Passwort."),
        })
        .On("GET /api/intake/whatsapp-accounts", IntakeWhatsAppAccounts)
        .On("GET /api/intake/sender-rules", new List<SenderRuleDto> { new(TreatwellRuleId, "treatwell.at", SenderPlatform.Treatwell, SenderHandling.Automatic, true, "Vorbelegt") })
        .OnJson($"PUT /api/intake/mailboxes/{IntakeMailboxId}", body =>
        {
            var i = JsonSerializer.Deserialize<SpaMailboxInput>(body!, ApiClient.Json)!;
            return new SpaMailboxDto(IntakeMailboxId, i.Name!, i.Kind, i.Address, i.Enabled, i.Host, i.Port, i.Security, i.UserName, i.Folder ?? "INBOX", i.ProcessedFolder, i.DirectoryTenantId, i.ClientId, true,
                SpaSample.At(10), null, i.SendReplies, i.SmtpHost, i.SmtpPort, i.SmtpSecurity, null, i.SaveSentCopy, i.SentFolder, i.LocationId);
        })
        .OnJson("POST /api/intake/sender-rules", body =>
        {
            var i = JsonSerializer.Deserialize<SenderRuleInput>(body!, ApiClient.Json)!;
            return new SenderRuleDto(Guid.NewGuid(), i.Pattern, i.Platform, i.Handling, i.Active, i.Note);
        }, System.Net.HttpStatusCode.Created)
        .On($"DELETE /api/intake/sender-rules/{TreatwellRuleId}", null, System.Net.HttpStatusCode.NoContent);

    private static async Task<ShellViewModel> OpenIntake(Window window, MainViewModel main)
    {
        var shell = await OpenAdminPage(window, main);
        shell.AdminPage.SelectedArea = shell.AdminPage.Areas.Single(a => a.Key == "intake");
        await Pump(Settling);
        await Pump(Settling);
        Assert.Same(shell.AdminPage.Intake, shell.AdminPage.Content);
        Assert.True(shell.AdminPage.Intake!.IsLoaded);
        return shell;
    }

    private static Task<bool> RunIntake(string image, Func<Window, MainViewModel, ShellViewModel, StubApi, Task> test)
    {
        var api = IntakeApi();
        return Render("hell", image, async (window, main) =>
        {
            var shell = await OpenIntake(window, main);
            await test(window, main, shell, api);
            return shell.AdminPage;
        }, api);
    }

    [Theory]
    [MemberData(nameof(ImageThemes))]
    public Task Verwaltung_Postfach(string theme) => Render(theme, "verwaltung-postfach", async (window, main) =>
    {
        var shell = await OpenIntake(window, main);
        Assert.True(Shows(window, "wellness-und-gutscheine.anfragen@day-spa-wien-mitte.example"));
        Assert.True(Shows(window, "Fehler beim Abruf"));
        Assert.True(Shows(window, "das Client-Geheimnis ist abgelaufen"));
        Assert.True(Shows(window, "SMS: +4366412345678"));
        Assert.True(Shows(window, "treatwell.at"));
        Assert.Equal(2, Named<ItemsControl>(window, "MailboxList").ItemCount);
        return shell.AdminPage;
    }, TwoMailboxes());

    [Theory]
    [MemberData(nameof(ImageThemes))]
    public Task Verwaltung_Postfach_Seitenleiste_breit(string theme) => Render(theme, "verwaltung-postfach-leiste", async (window, main) =>
    {
        var shell = await OpenIntake(window, main);
        shell.Calendar.PanelLayout.IsWide = true;
        var intake = await EditFirstMailbox(shell);
        Assert.True(intake.IsPanelOpen);
        Assert.Equal("anfragen@day-spa-wien.at", Named<TextBox>(window, "AddressField").Text);
        Assert.True(Shows(window, "Absenderprüfung"));
        Assert.True(Shows(window, "Absender werden geprüft (Server: mx.hoster.example)"));
        Assert.True(Named<Button>(window, "RemoveButton").IsEffectivelyVisible);
        (window.Width, window.Height) = (1920, 1009);
        await Pump(Settling);
        Assert.True(Named<StackPanel>(window, "Footer").IsEffectivelyVisible);
        Assert.Contains(window.GetVisualDescendants().OfType<SaveBar>(), b => b.IsEffectivelyVisible);
        SaveShot(window, "verwaltung-postfach-leiste-offen", theme);

        intake.Editor.SendReplies = true;
        await Pump(Settling);
        SaveShot(window, "verwaltung-postfach-leiste-senden", theme);
        intake.Editor.SendReplies = false;

        await intake.AddCommand.ExecuteAsync(null);
        await Pump(Settling);
        SaveShot(window, "verwaltung-postfach-leiste-neu", theme);
        await intake.Mailboxes[1].EditCommand.ExecuteAsync(null);
        await Pump(Settling);
        Named<ScrollViewer>(window, "FieldsScroll").ScrollToEnd();
        await Pump(Settling);
        // Ohne angekommene Testmail steht der eine Knopf in der Karte oben.
        Assert.False(Named<Button>(window, "TestMailButton").IsEffectivelyVisible);
        Assert.False(Named<Button>(window, "SenderTestMailButton").IsEffectivelyVisible);
        Assert.True(Named<Button>(window, "SetupTestMailButton").IsEffectivelyVisible);
        SaveShot(window, "verwaltung-postfach-leiste-ungeprueft", theme);
        await intake.Mailboxes[0].EditCommand.ExecuteAsync(null);
        await Pump(Settling);
        return shell.AdminPage;
    }, TwoMailboxes());

    [Fact]
    public Task Neues_Postfach_zeigt_die_Karte_mit_den_offenen_Schritten()
    {
        var fresh = IntakeMailbox with
        {
            AuthServerId = null,
            SenderCheckReady = false,
            LastTestMail = null,
            LastCheck = new(SpaSample.At(9), [new(MailboxCheckStep.Server, MailboxStepResult.Ok), new(MailboxCheckStep.SignIn, MailboxStepResult.Ok),
                new(MailboxCheckStep.Folder, MailboxStepResult.Ok), new(MailboxCheckStep.Send, MailboxStepResult.Skipped),
                new(MailboxCheckStep.SenderCheck, MailboxStepResult.Open, "Wird mit der Testmail geprüft.")]),
        };
        var api = IntakeApi().On("GET /api/intake/mailboxes", new List<SpaMailboxDto> { fresh });
        return Render("hell", "verwaltung-postfach-einrichtung", async (window, main) =>
        {
            var shell = await OpenIntake(window, main);
            (window.Width, window.Height) = (1920, 1009);
            await EditFirstMailbox(shell);
            Assert.True(Shows(window, "Noch ein Schritt"));
            Assert.True(Named<Button>(window, "SetupTestMailButton").IsEffectivelyVisible);
            Assert.False(Named<Button>(window, "TestMailButton").IsEffectivelyVisible);
            Assert.False(Named<Button>(window, "SenderTestMailButton").IsEffectivelyVisible);
            Assert.True(Shows(window, "Wird mit der Testmail geprüft."));
            Assert.True(Shows(window, "offen"));
            SaveShot(window, "verwaltung-postfach-einrichtung-offen", "hell");

            // Beim Verlassen der Adresse steht sie als Benutzername da.
            await shell.AdminPage.Intake!.AddCommand.ExecuteAsync(null);
            await Pump(Settling);
            await TypeInto(window, "AddressField", "neu@day-spa-wien.at");
            Assert.True(Named<TextBox>(window, "HostField").Focus(NavigationMethod.Tab));
            await Pump(Settling);
            Assert.Equal("neu@day-spa-wien.at", Named<TextBox>(window, "UserNameField").Text);
            shell.AdminPage.Intake!.Discard();
            await Pump(Settling);
            return shell.AdminPage;
        }, api);
    }

    [Fact]
    public Task Verwaltung_Postfach_WhatsApp() => Render("hell", "verwaltung-postfach-whatsapp", async (window, main) =>
    {
        var shell = await OpenIntake(window, main);
        (window.Width, window.Height) = (1920, 1009);
        await Pump(Settling);
        var list = Named<ScrollViewer>(window, "ListScroll");
        Named<WhatsAppSection>(window, "WhatsAppArea").BringIntoView();
        await Pump(Settling);
        Assert.True(Shows(window, "+43 660 1234567"));
        Assert.True(Shows(window, "Twilio lehnt die Anmeldung ab. Account SID und Auth-Token prüfen."));
        Assert.Equal(2, Named<ItemsControl>(window, "WhatsAppList").ItemCount);
        Assert.True(Shows(window, "Vorschau"));
        Assert.Equal("Noch nicht mit echten Konten bei Meta und Twilio erprobt.", ToolTip.GetTip(Named<Border>(window, "WhatsAppPreviewPill")));
        SaveShot(window, "verwaltung-postfach-whatsapp-liste", "hell");

        var intake = shell.AdminPage.Intake!;
        await intake.WhatsApp.Rows[0].EditCommand.ExecuteAsync(null);
        await Pump(Settling);
        Assert.True(intake.WhatsApp.IsPanelOpen);
        Assert.False(intake.IsPanelOpen);
        Named<ScrollViewer>(window, "WhatsAppFieldsScroll").ScrollToEnd();
        await Pump(Settling);
        Assert.Equal(IntakeWhatsAppAccounts[0].WebhookUrl, Named<TextBox>(window, "WhatsAppUrlField").Text);
        Assert.True(Named<Button>(window, "WhatsAppCopyUrlButton").IsEffectivelyEnabled);
        Assert.True(Named<Button>(window, "WhatsAppCopyTokenButton").IsEffectivelyVisible);
        Assert.NotNull(Named<Button>(window, "WhatsAppCopyUrlButton").Command);
        Assert.NotNull(Named<Button>(window, "WhatsAppCopyTokenButton").Command);
        Assert.True(Named<Button>(window, "WhatsAppRemoveButton").IsEffectivelyVisible);
        return shell.AdminPage;
    }, TwoMailboxes());

    [Fact]
    public Task Verwaltung_Postfach_im_Einzelplatz() => Render("hell", "verwaltung-postfach-einzelplatz", async (window, main) =>
    {
        var shell = await OpenIntake(window, main);
        Assert.True(Shows(window, "anfragen@day-spa-wien.at"));
        Assert.True(Shows(window, "WhatsApp geht im Einzelplatz nicht"));
        Assert.True(Shows(window, "SMS gehen im Einzelplatz nicht"));
        Assert.True(Shows(window, "Anrufe gehen im Einzelplatz nicht"));
        Assert.False(Named<WhatsAppSection>(window, "WhatsAppArea").IsEffectivelyVisible);
        Assert.True(Shows(window, "Sendet nicht selbst"));

        await shell.AdminPage.Intake!.AddCommand.ExecuteAsync(null);
        (window.Width, window.Height) = (1920, 1009);
        await Pump(Settling);
        SaveShot(window, "verwaltung-postfach-einzelplatz-neu", "hell");
        shell.AdminPage.Intake.Discard();
        await Pump(Settling);
        return shell.AdminPage;
    }, IntakeApi().On("GET /api/system/modules", new SystemModules(true, false, true, false, false, false, false, false)));

    [Fact]
    public Task Verwaltung_Postfach_WhatsApp_mit_Fehler()
    {
        var broken = IntakeWhatsAppAccounts[0] with
        {
            LastReceivedAt = SpaSample.At(8),
            LastSendError = "Meta lehnt das Zugangstoken ab. Neues Token eintragen.",
            LastSendErrorAt = SpaSample.At(10),
            LastRejectedAt = SpaSample.At(10),
        };
        var local = IntakeWhatsAppAccounts[1] with { WebhookUrl = null, HasPublicAddress = false, LastCheckOk = null, LastError = null };
        var api = IntakeApi().On("GET /api/intake/whatsapp-accounts", new List<WhatsAppAccountDto> { broken, local });
        return Render("hell", "verwaltung-postfach-whatsapp-fehler", async (window, main) =>
        {
            var shell = await OpenIntake(window, main);
            (window.Width, window.Height) = (1920, 1009);
            await Pump(Settling);
            var intake = shell.AdminPage.Intake!;
            await intake.WhatsApp.Rows[1].EditCommand.ExecuteAsync(null);
            await Pump(Settling);
            Assert.True(Shows(window, "Dieser Server hat keine öffentliche Adresse."));
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<TextBox>(), b => b.Name == "WhatsAppUrlField" && b.IsEffectivelyVisible);
            Assert.True(Named<Button>(window, "WhatsAppPanelCheckButton").IsEffectivelyVisible);
            Named<ScrollViewer>(window, "WhatsAppFieldsScroll").ScrollToEnd();
            await Pump(Settling);
            Assert.True(Named<Button>(window, "WhatsAppNoAddressHelpButton").IsEffectivelyVisible);
            SaveShot(window, "verwaltung-postfach-whatsapp-fehler-ohne-adresse", "hell");

            await intake.WhatsApp.Rows[0].EditCommand.ExecuteAsync(null);
            await Pump(Settling);
            SaveShot(window, "verwaltung-postfach-whatsapp-fehler-leiste", "hell");
            intake.WhatsApp.Close();
            await Pump(Settling);
            Named<WhatsAppSection>(window, "WhatsAppArea").BringIntoView();
            await Pump(Settling);
            Assert.True(Shows(window, "Versand gescheitert"));
            Assert.True(Shows(window, "Nachricht abgewiesen: App-Geheimnis prüfen."));
            Assert.True(Shows(window, "Letzte Nachricht empfangen am"));
            Assert.True(Shows(window, "Noch keine Nachricht empfangen."));
            return shell.AdminPage;
        }, api);
    }

    [Fact]
    public Task Verwaltung_Postfach_in_Schrift_Sehr_gross() => Render("hell", "verwaltung-postfach-sehr-gross", async (window, main) =>
    {
        var shell = await OpenIntake(window, main);
        ChooseTextSize(main, TextSize.ExtraLarge);
        await Pump(Settling);
        Assert.True(Shows(window, "Fehler beim Abruf"));
        SaveShot(window, "verwaltung-postfach-sehr-gross-liste", "hell");
        await EditFirstMailbox(shell);
        return shell.AdminPage;
    }, TwoMailboxes());

    [Fact]
    public Task Zeigen_oeffnet_den_Posteingang_nach_Postfach_gefiltert_und_der_Filter_laesst_sich_entfernen()
    {
        var api = TwoMailboxes()
            .On($"GET /api/inbox?open=true&mailboxId={IntakeMailboxId}", new List<InboundMailSummary>
            {
                new(SpaSample.InboxMailId, BookingChannel.Email, "gast@example.com", "Julia Berger", "Termin am Freitag", SpaSample.At(9), InboundMailStatus.NeedsReview,
                    InboundMailKind.BookingRequest, ReplyStatus.None, null, null),
            })
            .On("GET /api/inbox?open=true", new List<InboundMailSummary>());
        return Render("hell", "postfach-posteingang-filter", async (window, main) =>
        {
            var shell = await OpenIntake(window, main);
            await shell.AdminPage.Intake!.Mailboxes[0].ShowReviewCommand.ExecuteAsync(null);
            await Pump(Settling);
            Assert.Contains(api.Requests, r => r.Contains($"mailboxId={IntakeMailboxId}", StringComparison.Ordinal));
            Assert.True(Named<Button>(window, "MailboxFilterPill").IsEffectivelyVisible);
            Assert.True(Shows(window, "Postfach: Empfang"));
            Assert.True(Shows(window, "Termin am Freitag"));
            Assert.False(Shows(window, "Nicht gefunden."));
            Assert.True(shell.Inbox.OnlyOpen);
            SaveShot(window, "postfach-posteingang-filter-offen", "hell");

            api.Requests.Clear();
            await shell.Inbox.ClearMailboxFilterCommand.ExecuteAsync(null);
            await Pump(Settling);
            Assert.False(Named<Button>(window, "MailboxFilterPill").IsEffectivelyVisible);
            Assert.DoesNotContain(api.Requests, r => r.Contains("mailboxId=", StringComparison.Ordinal));
            Assert.False(shell.Inbox.OnlyOpen);
            return shell.Inbox;
        }, api);
    }

    [Fact]
    public Task Postfach_aendern_und_Strg_S_speichert() => RunIntake("verwaltung-postfach-gespeichert", async (window, main, shell, api) =>
    {
        var intake = await EditFirstMailbox(shell);
        var secret = Named<TextBox>(window, "SecretField");
        Assert.Equal('●', secret.PasswordChar);
        Assert.True(string.IsNullOrEmpty(secret.PlaceholderText));
        Assert.True(Shows(window, "Leer behält den Wert."));

        await TypeInto(window, "AddressField", "buchung@day-spa-wien.at");
        await TypeInto(window, "SecretField", "geheim-123");
        Assert.True(intake.HasUnsavedChanges);
        PressSave(window);
        await Pump(Settling);

        var put = JsonSerializer.Deserialize<SpaMailboxInput>(Assert.Single(api.Calls, c => c.Route == $"PUT /api/intake/mailboxes/{IntakeMailboxId}").Body!, ApiClient.Json)!;
        Assert.Equal(("buchung@day-spa-wien.at", "geheim-123"), (put.Address, put.Secret));
        Assert.False(intake.HasUnsavedChanges);
        Assert.Equal("", secret.Text);
        AssertSavedAtBar(window, intake.Toast, "Gespeichert");
    });

    // Am Fenster: die Rückfrage, und die Hervorhebung bleibt bis zur Antwort bei der alten Zeile.
    [Fact]
    public Task Postfach_wechseln_mit_Aenderungen_fragt_nach_und_die_Hervorhebung_folgt_der_Antwort()
    {
        var api = TwoMailboxes();
        return Render("hell", "verwaltung-postfach-wechsel", async (window, main) =>
        {
            var shell = await OpenIntake(window, main);
            var intake = await EditFirstMailbox(shell);
            await TypeInto(window, "HostField", "neu.example");

            _ = intake.EditAsync(intake.Mailboxes[1]);
            await Pump(Settling);
            Assert.IsType<ConfirmDialogViewModel>(main.DialogHost.Current);
            Assert.Equal(IntakeMailboxId, intake.Mailboxes.Single(r => r.IsCurrent).Id);
            ClickCenter(window, DialogButton(window, "CancelButton"));
            await Pump(Settling);
            Assert.Equal("neu.example", Named<TextBox>(window, "HostField").Text);

            _ = intake.EditAsync(intake.Mailboxes[1]);
            await Pump(Settling);
            ClickCenter(window, DialogButton(window, "AlternativeButton"));
            await Pump(Settling);
            Assert.Equal(SecondMailboxId, intake.Mailboxes.Single(r => r.IsCurrent).Id);
            Assert.Equal("wellness-und-gutscheine.anfragen@day-spa-wien-mitte.example", Named<TextBox>(window, "AddressField").Text);
            return shell.AdminPage;
        }, api);
    }

    [Fact]
    public Task Absenderregel_anlegen_ueber_Klick() => RunIntake("verwaltung-postfach-regel", async (window, main, shell, api) =>
    {
        await TypeInto(window, "RulePatternField", "newsletter@plattform.example");
        await TypeInto(window, "RuleNoteField", "Werbung");
        await ClickScrolled(window, "AddRuleButton");

        var post = JsonSerializer.Deserialize<SenderRuleInput>(Assert.Single(api.Calls, c => c.Route == "POST /api/intake/sender-rules").Body!, ApiClient.Json)!;
        Assert.Equal(new SenderRuleInput("newsletter@plattform.example", SenderPlatform.Treatwell, SenderHandling.Automatic, true, "Werbung"), post);
        Assert.Equal(["newsletter@plattform.example", "treatwell.at"], shell.AdminPage.Intake!.SenderRules.Rules.Select(r => r.Pattern).Order(StringComparer.Ordinal));
        Assert.True(Shows(window, "Regel für newsletter@plattform.example angelegt."));
        Assert.Equal("", Named<TextBox>(window, "RulePatternField").Text);
    });

    [Fact]
    public Task Absenderregel_loeschen_fragt_nach_und_sendet_DELETE() => RunIntake("verwaltung-postfach-regel-loeschen", async (window, main, shell, api) =>
    {
        await ClickScrolled(window, "DeleteRuleButton");
        Assert.Equal("Regel löschen?", Assert.IsType<ConfirmDialogViewModel>(main.DialogHost.Current).Title);
        Assert.Equal(0, CallsTo(api, $"DELETE /api/intake/sender-rules/{TreatwellRuleId}"));
        ClickCenter(window, DialogButton(window, "ConfirmButton"));
        await Pump(Settling);

        Assert.Equal(1, CallsTo(api, $"DELETE /api/intake/sender-rules/{TreatwellRuleId}"));
        Assert.Empty(shell.AdminPage.Intake!.SenderRules.Rules);
    });

    [Fact]
    public Task Rezeptionistin_sieht_kein_Postfach_keine_KI_und_kein_Handbuch() => Render("hell", "verwaltung-rezeption-postfach", async (window, main) =>
    {
        var shell = await OpenAdminPage(window, main);
        Assert.Null(shell.AdminPage.Intake);
        Assert.Null(shell.AdminPage.Ai);
        Assert.Null(shell.AdminPage.Handbook);
        Assert.False(window.GetVisualDescendants().OfType<IntakeView>().Any());
        return shell.AdminPage;
    }, ReceptionApi());

    [Fact]
    public Task Postfach_und_Absenderregeln_melden_keine_Bindungsfehler() => Render("hell", "bindungen-postfach", async (window, main) =>
    {
        await WithBindingLog(async log =>
        {
            var shell = await OpenAdminPage(window, main);
            await AssertNoBindingErrors(log, "Postfach", () =>
            {
                shell.AdminPage.SelectedArea = shell.AdminPage.Areas.Single(a => a.Key == "intake");
                return Task.CompletedTask;
            });
            var intake = shell.AdminPage.Intake!;
            await Pump(Settling);
            await AssertNoBindingErrors(log, "Leiste", () => intake.Mailboxes[0].EditCommand.ExecuteAsync(null));
            await AssertNoBindingErrors(log, "Eingabe", () => { intake.Editor.Address = "x@y.example"; intake.Editor.Secret = "x"; intake.Editor.SendReplies = true; return Task.CompletedTask; });
            await AssertNoBindingErrors(log, "Ohne Kopie", () => { intake.Editor.SaveSentCopy = false; return Task.CompletedTask; });
            await AssertNoBindingErrors(log, "Microsoft 365", () => { intake.Editor.Kind = intake.Editor.MailboxKinds[1]; return Task.CompletedTask; });
            await AssertNoBindingErrors(log, "Verworfen", () => { intake.Discard(); return Task.CompletedTask; });
            await AssertNoBindingErrors(log, "Regel", () => { intake.SenderRules.NewPattern = "x.example"; intake.SenderRules.Rules[0].Active = false; return Task.CompletedTask; });
            await AssertNoBindingErrors(log, "Anderer Bereich", () =>
            {
                shell.AdminPage.SelectedArea = shell.AdminPage.Areas.Single(a => a.Key == "treatments");
                return Task.CompletedTask;
            });
            log.AssertClean();
            return shell.AdminPage;
        });
        return true;
    }, IntakeApi());

    [Fact]
    public Task Jede_Seite_Postfach_hat_fuer_jedes_bedienbare_Element_einen_lesbaren_Namen() => RunIntake("verwaltung-postfach-namen", async (window, main, shell, api) =>
    {
        var intake = await EditFirstMailbox(shell);
        var problems = new SortedSet<string>(StringComparer.Ordinal);

        void Scan(string state)
        {
            ScanNames(window, state, problems, onlyEnabled: true);
        }

        Scan("IMAP");
        intake.Editor.SendReplies = true;
        await Pump(Settling);
        Scan("Antworten aus dem Postfach");
        intake.Editor.Kind = intake.Editor.MailboxKinds[1];
        await Pump(Settling);
        Scan("Microsoft 365");

        Assert.True(problems.Count == 0, $"{problems.Count} Elemente:{Environment.NewLine}{string.Join(Environment.NewLine, problems)}");
    });

    [Fact]
    public Task Tab_erreicht_in_der_Postfachzeile_Schalter_Pruefen_und_Bearbeiten() => RunIntake("verwaltung-postfach-tastatur", async (window, main, shell, api) =>
    {
        Assert.True(Named<ToggleSwitch>(window, "FetchSwitch").Focus(NavigationMethod.Tab));
        var reached = new List<string?>();
        for (var i = 0; i < 3; i++)
        {
            Press(window, PhysicalKey.Tab);
            await Pump(Settling);
            reached.Add((window.FocusManager?.GetFocusedElement() as Control)?.Name);
        }

        Assert.Equal(["RowCheckButton", "EditButton"], reached.Where(n => n is "RowCheckButton" or "EditButton"));
    });

    [Fact]
    public Task Pflichtfelder_tragen_den_Stern_und_Ordner_stehen_unter_Weitere_Angaben()
    {
        var api = IntakeApi().On($"PUT /api/intake/mailboxes/{IntakeMailboxId}", new { errors = new { host = ServerMissing } }, System.Net.HttpStatusCode.BadRequest);
        return Render("hell", "verwaltung-postfach-eingabe", async (window, main) =>
        {
            var shell = await OpenIntake(window, main);
            await EditFirstMailbox(shell);
            bool Required(string field) => Named<Control>(window, field).GetVisualAncestors().OfType<FormField>().First().IsRequired;
            Assert.True(Required("HostField"));
            Assert.True(Required("UserNameField"));
            Assert.False(Required("SecretField"));
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<TextBox>(), t => t.Name == "FolderField" && t.IsEffectivelyVisible);
            shell.AdminPage.Intake!.Editor.Host = "";
            await Pump(Settling);
            PressSave(window);
            await Pump(Settling);
            Assert.True(Shows(window, "Server fehlt."));
            return shell.AdminPage;
        }, api);
    }

    [Fact]
    public Task Gescheiterte_Pruefung_steht_unter_dem_Knopf_der_Zeile()
    {
        var api = IntakeApi().On($"POST /api/intake/mailboxes/{IntakeMailboxId}/check", new { title = "Die Prüfung ließ sich nicht starten." }, System.Net.HttpStatusCode.BadRequest);
        return Render("hell", "verwaltung-postfach-pruefung-fehler", async (window, main) =>
        {
            var shell = await OpenIntake(window, main);
            var button = Named<Button>(window, "RowCheckButton");
            ClickCenter(window, button);
            await Pump(Settling);
            var notice = Named<InfoBar>(window, "RowActionNotice");
            Assert.True(notice.IsEffectivelyVisible);
            Assert.True(notice.TranslatePoint(default, window)!.Value.Y >= button.TranslatePoint(new(0, button.Bounds.Height), window)!.Value.Y);
            return shell.AdminPage;
        }, api);
    }
}
