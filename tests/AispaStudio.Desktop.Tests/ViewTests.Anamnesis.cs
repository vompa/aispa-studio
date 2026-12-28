using System.Net;
using AispaStudio.Contracts;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>Anamnese am Termin (Runde R05, Slice 127: Ä300; Slice 128: Ä304): Bogen lesen, Tablet-Link, Papierbogen, Foto mit Prüfen und Bestätigen; Antworten und Prüfen nur mit „Anamnese lesen“.</summary>
public sealed partial class ViewTests
{
    private static readonly string AnamnesisRoute = $"/api/customers/{SpaSample.Selected.CustomerId}/anamnesis";

    /// <summary>Den Bogen holt das Panel mit dem Termin, damit das Protokoll ihn nennt.</summary>
    private static readonly string RecordRoute = $"{AnamnesisRoute}?appointmentId={SpaSample.Selected.Id}";

    private static readonly Guid ScanId = Guid.Parse("00000000-0000-0000-0000-00000000a127");

    private static readonly string[] AnamnesisFlowButtons = ["TabletLinkButton", "PaperSheetButton", "UploadPhotoButton"];

    /// <summary>Oben und unten im Abschnitt Anamnese: nach dem Sprung müssen beide im Bild sein (T-022).</summary>
    private static readonly string[] AnamnesisJumpTargets = ["AnamnesisLanguageBox", "UploadPhotoButton"];

    private static readonly byte[] TinyPng = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M/wHwAEBgIApD5fRAAAAABJRU5ErkJggg==");

    private static readonly AnamnesisFormDefinition SampleForm = new("2", "de", "Bitte ausfüllen.", "Ich willige ein.",
    [
        new("allergies", AnamnesisQuestionKind.YesNo, "Haben Sie Allergien?", "Welche?", true),
        new("skin", AnamnesisQuestionKind.YesNo, "Haben Sie Hautprobleme?", "Welche?", true),
        new("other", AnamnesisQuestionKind.Text, "Sonstiges", null, false),
    ]);

    private static AnamnesisOverview NoSheet() => new(null, null, null, []);

    private static AnamnesisOverview SheetOnFile() => new(SpaSample.At(9), "Papier", SpaSample.At(9).AddYears(10), []);

    private static AnamnesisOverview OpenScan() => new(null, null, null, [new(ScanId, AnamnesisScanStatus.ReadyForReview, SpaSample.At(9))]);

    private static AnamnesisRecordDto SampleRecord() => new(Guid.NewGuid(), SpaSample.Selected.CustomerId, null, "2", "Papier", SpaSample.At(9), "Brigitte Müller",
        [new("allergies", true, "Nüsse"), new("skin", false, null), new("other", null, null)]);

    private static AnamnesisScanDto Scan(AnamnesisScanStatus status = AnamnesisScanStatus.ReadyForReview) => new(ScanId, SpaSample.Selected.CustomerId, SpaSample.Selected.Id, status,
        SpaSample.At(9), "Claude", status == AnamnesisScanStatus.Reading ? [] :
        [
            new("allergies", true, "Nüsse", false, null),
            new("skin", null, null, true, "Beide Kästchen angekreuzt"),
            new("other", null, null, false, null),
        ], "Brigitte Müller", false, true, null, null);

    private static StubApi ScanApi(AnamnesisScanStatus status = AnamnesisScanStatus.ReadyForReview) => Api()
        .On($"GET {AnamnesisRoute}/overview", NoSheet())
        .On($"POST {AnamnesisRoute}/scans", Scan(AnamnesisScanStatus.Reading), HttpStatusCode.Accepted)
        .On($"GET {AnamnesisRoute}/scans/{ScanId}", Scan(status))
        .OnBytes($"GET {AnamnesisRoute}/scans/{ScanId}/image", TinyPng)
        .On("GET /api/online/anamnesis/form?language=de", SampleForm);

    private static async Task<ViewModels.CalendarViewModel> OpenWithPhoto(Window window, ViewModels.MainViewModel main)
    {
        var calendar = await SignedInCalendar(main);
        calendar.Files = new FakeFilePicker { Bytes = TinyPng };
        calendar.OpenAppointment(SpaSample.Selected);
        await Pump(Settling);
        await ClickScrolled(window, "UploadPhotoButton");
        await Pump(Settling);
        return calendar;
    }

    private static List<string> DialogTexts(Window window) => VisibleTexts(Named<Border>(window, "DialogCard"));

    private static async Task AnswerSkinAndConfirmPaper(Window window)
    {
        var no = window.GetVisualDescendants().OfType<RadioButton>().First(r => r.Name == "ScanNo" && r.DataContext is ViewModels.ScanQuestionRow { Key: "skin" });
        no.BringIntoView();
        await Pump(Settling);
        ClickCenter(window, no);
        await Pump(Settling);
        await ClickScrolled(window, "ScanSignedBox");
        await Pump(Settling);
    }

    [Fact]
    public Task Inhaberin_klickt_Ansehen_und_liest_die_Antworten()
    {
        var stub = Api()
            .On($"GET {AnamnesisRoute}/overview", SheetOnFile())
            .On($"GET {RecordRoute}", SampleRecord());
        return Render("hell", "termin-anamnese-antworten", async (window, main) =>
        {
            var calendar = await OpenSelected(main);
            Assert.Contains("Liegt vor: auf Papier am 19.10.2026, gültig bis 19.10.2036.", PanelTexts(window, "AnamnesisCard"));
            Assert.DoesNotContain(stub.Calls, c => c.Route == $"GET {RecordRoute}");

            // Screenreader: der Knopf nennt, was er öffnet.
            Assert.Equal("Antworten ansehen", AutomationProperties.GetName(Named<Button>(window, "ShowRecordButton")));
            await ClickScrolled(window, "ShowRecordButton");

            var texts = PanelTexts(window, "AnamnesisCard");
            Assert.Contains("Allergien", texts);
            Assert.Contains("Ja: Nüsse", texts);
            Assert.Contains("Haut", texts);
            Assert.Contains("Nein", texts);
            return calendar;
        }, stub);
    }

    [Fact]
    public Task Inhaberin_sieht_wer_die_Gesundheitsdaten_wann_abgerufen_hat()
    {
        var stub = Api()
            .On($"GET {AnamnesisRoute}/overview", SheetOnFile())
            .On($"GET {AnamnesisRoute}/accesses", new List<HealthAccessEntry>
            {
                new(SpaSample.At(10, 20), "Lena Huber", HealthAccessPurpose.TreatmentCard, "Hot-Stone-Massage", SpaSample.Selected.Start),
                new(SpaSample.At(9, 5), "Sara Empfang", HealthAccessPurpose.Anamnesis, "Hot-Stone-Massage", SpaSample.Selected.Start),
            });
        return Render("hell", "termin-anamnese-abrufe", async (window, main) =>
        {
            var calendar = await OpenSelected(main);
            Assert.DoesNotContain(stub.Calls, c => c.Route == $"GET {AnamnesisRoute}/accesses");

            await ClickScrolled(window, "ShowHealthAccessesButton");

            var texts = PanelTexts(window, "AnamnesisCard");
            Assert.Contains(texts, t => t.EndsWith("· Lena Huber", StringComparison.Ordinal));
            Assert.Contains(texts, t => t.StartsWith("Behandlungskarte (", StringComparison.Ordinal));
            Assert.Contains(texts, t => t.StartsWith("Bogen im Termin (", StringComparison.Ordinal));
            Named<ItemsControl>(window, "HealthAccessList").BringIntoView();
            await Pump();
            return calendar;
        }, stub);
    }

    [Fact]
    public Task Therapeutin_ohne_Book_liest_die_Antworten_ohne_Knoepfe_fuer_die_Ablaeufe()
    {
        var stub = Api()
            .On("GET /api/auth/me", new CurrentUser("u4", "lena@demo.aispa.test", "Lena Huber", 1,
                new CurrentAccess(Guid.NewGuid(), "Day-Spa Wien", StaffRole.Therapist, true, []), null,
                [AccessRight.ViewCalendar, AccessRight.ChangeStatus, AccessRight.ViewHealthData]))
            .On($"GET {AnamnesisRoute}/overview", SheetOnFile() with { OpenScans = [new(ScanId, AnamnesisScanStatus.ReadyForReview, SpaSample.At(9))] })
            .On($"GET {RecordRoute}", SampleRecord());
        return Render("hell", "termin-anamnese-therapeutin", async (window, main) =>
        {
            var calendar = await OpenSelected(main);

            await ClickScrolled(window, "ShowRecordButton");

            Assert.Contains("Ja: Nüsse", PanelTexts(window, "AnamnesisCard"));
            Assert.Contains("Papierbogen vom 19.10.2026 wartet auf Prüfung.", PanelTexts(window, "AnamnesisCard"));
            Assert.True(IsShown(window, "ReviewScanButton"));
            foreach (var button in AnamnesisFlowButtons)
            {
                Assert.False(IsShown(window, button), button);
            }
            // Das Abrufprotokoll ist der Leitung vorbehalten.
            Assert.False(IsShown(window, "ShowHealthAccessesButton"));

            return calendar;
        }, stub);
    }

    /// <summary>Ein Zugang, der buchen darf, aber nicht „Anamnese lesen“; seit Ä309 hat jede Rolle mit Kalender das Recht, die App blendet trotzdem nach der Rechteliste aus.</summary>
    private static CurrentUser UserWithoutHealthRight() => new("u5", "rita@demo.aispa.test", "Rita Berger", 1,
        new CurrentAccess(Guid.NewGuid(), "Day-Spa Wien", StaffRole.Reception, true, []), null,
        [AccessRight.ViewCalendar, AccessRight.Book, AccessRight.ChangeStatus]);

    [Fact]
    public Task Ohne_Recht_Anamnese_lesen_sieht_man_den_Stand_ohne_Ansehen_und_ohne_Pruefen_und_laedt_ein_Foto_hoch_ohne_Pruefdialog()
    {
        var stub = ScanApi()
            .On("GET /api/auth/me", UserWithoutHealthRight())
            .On($"GET {AnamnesisRoute}/overview", SheetOnFile() with { OpenScans = [new(ScanId, AnamnesisScanStatus.ReadyForReview, SpaSample.At(9))] });
        return Render("hell", "termin-anamnese-ohne-recht", async (window, main) =>
        {
            // Die Dateiauswahl gehört vor dem Öffnen des Termins ans Kalender-Modell, später kommt sie im Panel nicht mehr an.
            var calendar = await SignedInCalendar(main);
            calendar.Files = new FakeFilePicker { Bytes = TinyPng };
            calendar.OpenAppointment(SpaSample.Selected);
            await Pump(Settling);

            var texts = PanelTexts(window, "AnamnesisCard");
            Assert.Contains("Liegt vor: auf Papier am 19.10.2026, gültig bis 19.10.2036.", texts);
            Assert.Contains("Papierbogen vom 19.10.2026 wartet auf Prüfung.", texts);
            Assert.False(IsShown(window, "ShowRecordButton"));
            Assert.False(IsShown(window, "ReviewScanButton"));
            Assert.True(IsShown(window, "UploadPhotoButton"));
            Assert.DoesNotContain(stub.Calls, c => c.Route == $"GET {RecordRoute}");

            // Ein Foto hochladen geht trotzdem, nur ohne Prüfdialog und mit dem Hinweis.
            await ClickScrolled(window, "UploadPhotoButton");
            await PumpUntil(() => !string.IsNullOrEmpty(calendar.Toast.Text));
            Assert.Contains(stub.Calls, c => c.Route == $"POST {AnamnesisRoute}/scans");
            Assert.Null(main.DialogHost.Current);
            Assert.DoesNotContain(stub.Calls, c => c.Route.StartsWith($"GET {AnamnesisRoute}/scans/", StringComparison.Ordinal));
            Assert.Equal("Foto hochgeladen. Prüfen kann, wer Anamnesen lesen darf", calendar.Toast.Text);
            return calendar;
        }, stub);
    }

    [Fact]
    public Task Haken_zur_Einwilligung_geht_mit_dem_Foto_mit_und_gilt_nicht_fuer_das_naechste()
    {
        var stub = ScanApi().On("GET /api/auth/me", UserWithoutHealthRight());
        return Render("hell", "termin-anamnese-einwilligung-foto", async (window, main) =>
        {
            var calendar = await SignedInCalendar(main);
            calendar.Files = new FakeFilePicker { Bytes = TinyPng };
            calendar.OpenAppointment(SpaSample.Selected);
            await Pump(Settling);
            Assert.False(Named<CheckBox>(window, "PhotoConsentBox").IsChecked);

            await ClickScrolled(window, "PhotoConsentBox");
            await ClickScrolled(window, "UploadPhotoButton");
            await PumpUntil(() => PhotoConsents(stub).Count == 1);
            await Pump(Settling);
            await ClickScrolled(window, "UploadPhotoButton");
            await PumpUntil(() => PhotoConsents(stub).Count == 2);

            Assert.Equal(["true", "false"], PhotoConsents(stub));
            return calendar;
        }, stub);
    }

    /// <summary>Der gesendete Wert von „consentConfirmed“ je hochgeladenem Foto.</summary>
    private static List<string> PhotoConsents(StubApi stub) =>
        [.. stub.Calls.Where(c => c.Route == $"POST {AnamnesisRoute}/scans")
            .Select(c => System.Text.RegularExpressions.Regex.Match(c.Body ?? "", "name=\"?consentConfirmed\"?\\s+(\\w+)").Groups[1].Value)];

    [Fact]
    public Task Auftrag_Bogen_senden_zeigt_den_Abschnitt_Anamnese_mit_den_drei_Wegen_im_Bild()
    {
        var stub = Api().On($"GET {AnamnesisRoute}/overview", NoSheet());
        return Render("hell", "termin-anamnese-auftrag", async (window, main) =>
        {
            var calendar = await SignedInCalendar(main);
            await Pump(Settling);
            var shell = Assert.IsType<ViewModels.ShellViewModel>(main.Content);
            shell.SelectedPage = shell.Pages.First(p => p.Page != calendar);
            await Pump(Settling);
            var selected = SpaSample.Selected;

            // Wie aus „KI und Hilfe“ auf einer anderen Seite: die Shell wechselt zum Kalender und öffnet gleich danach den Termin.
            await shell.OpenAssistantOrderAsync(new AssistantSuggestion(AssistantSuggestionKind.SendQuestionnaire, "Termin mit Anamnese öffnen", SpaSample.LocationId,
                null, null, selected.CustomerId, selected.Id, selected.Start));
            await Pump(Settling);

            Assert.Equal("AnamnesisLanguageBox", (TopLevel.GetTopLevel(window)!.FocusManager!.GetFocusedElement() as Control)?.Name);
            var scroll = window.GetVisualDescendants().OfType<Border>().First(b => b.Name == "SidePanel")
                .GetVisualDescendants().OfType<ScrollViewer>().First(s => s.IsEffectivelyVisible);
            foreach (var name in AnamnesisJumpTargets)
            {
                var control = window.GetVisualDescendants().OfType<Control>().First(c => c.Name == name);
                var top = control.TranslatePoint(new Point(0, 0), scroll)!.Value.Y;
                Assert.True(top >= 0 && top + control.Bounds.Height <= scroll.Viewport.Height, $"{name} liegt bei {top} außerhalb von {scroll.Viewport.Height}");
            }

            return calendar;
        }, stub);
    }

    [Fact]
    public Task Termin_ohne_Bogen_Klick_auf_Tablet_zeigt_den_Link_der_API_und_Klick_auf_Papierbogen_oeffnet_den_Bogen()
    {
        const string Url = "https://spa.example.test/#/anamnese/abc?lang=de";
        var stub = Api()
            .On($"GET {AnamnesisRoute}/overview", NoSheet())
            .On($"POST {AnamnesisRoute}/tablet", new AnamnesisTabletLink(Url, SpaSample.At(11)))
            .On($"POST {AnamnesisRoute}/paper", new AnamnesisPaperSheet(SampleForm, "Brigitte Müller", "Wien", "Massage", SpaSample.At(10), "Europe/Vienna",
                "https://spa.example.test/#/anamnese/xyz", SpaSample.At(10).AddDays(1)));
        return Render("hell", "termin-anamnese-tablet", async (window, main) =>
        {
            var calendar = await SignedInCalendar(main);
            var actions = new RecordingActions();
            calendar.ContactActions = actions;
            calendar.OpenAppointment(SpaSample.Selected);
            await Pump(Settling);
            Assert.Contains("Fehlt noch.", PanelTexts(window, "AnamnesisCard"));

            await ClickScrolled(window, "TabletLinkButton");

            var call = Assert.Single(stub.Calls, c => c.Route == $"POST {AnamnesisRoute}/tablet");
            Assert.Contains($"\"appointmentId\":\"{SpaSample.Selected.Id}\"", call.Body, StringComparison.Ordinal);
            Assert.Contains("\"language\":\"de\"", call.Body, StringComparison.Ordinal);
            var texts = PanelTexts(window, "AnamnesisCard");
            Assert.Contains(Url, texts);
            Assert.Contains("Gültig bis 11:00 Uhr, nur einmal.", texts);
            Assert.NotNull(Named<Image>(window, "TabletQr").Source);

            await ClickScrolled(window, "PaperSheetButton");

            Assert.Single(stub.Calls, c => c.Route == $"POST {AnamnesisRoute}/paper");
            var file = Assert.Single(actions.Launched);
            Assert.True(file.IsFile);
            var html = await File.ReadAllTextAsync(file.LocalPath);
            File.Delete(file.LocalPath);
            Assert.Contains("Haben Sie Allergien?", html, StringComparison.Ordinal);
            Assert.Contains("Brigitte Müller", html, StringComparison.Ordinal);
            Assert.Contains("window.print()", html, StringComparison.Ordinal);
            return calendar;
        }, stub);
    }

    [Fact]
    public Task Foto_mit_Vorschlag_Enter_bleibt_im_Dialog_Uebernehmen_meldet_Pflichtangaben_und_Esc_waehrend_des_Speicherns_laesst_ihn_offen()
    {
        Window? open = null;
        var canCancelWhileSaving = true;
        var confirmed = false;
        var stub = ScanApi()
            .OnJson($"GET {AnamnesisRoute}/overview", _ => confirmed ? SheetOnFile() : NoSheet())
            .OnJson($"POST {AnamnesisRoute}/scans/{ScanId}/confirm", _ =>
            {
                open!.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
                canCancelWhileSaving = ((ViewModels.MainViewModel)open!.DataContext!).DialogHost.Current!.CancelCommand.CanExecute(null);
                confirmed = true;
                return SampleRecord();
            });
        return Render("hell", "termin-anamnese-pruefen", async (window, main) =>
        {
            open = window;
            var calendar = await OpenWithPhoto(window, main);

            // Vorschlag der KI im Dialog.
            Assert.Contains(stub.Calls, c => c.Route == $"POST {AnamnesisRoute}/scans");
            Assert.True(IsShown(window, "DialogCard"));
            var texts = DialogTexts(window);
            Assert.Contains("Haben Sie Allergien?", texts);
            Assert.Contains("Unsicher: Beide Kästchen angekreuzt", texts);
            Assert.True(IsShown(window, "ScanAiPill"));
            Assert.NotNull(Named<Image>(window, "ScanPhoto").Source);

            // Enter im Namensfeld bleibt im Dialog.
            var enter = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter };
            Named<TextBox>(window, "ScanSignature").RaiseEvent(enter);
            Assert.True(enter.Handled, "Enter im Namensfeld wird behandelt");

            // Screenreader: die Antwort nennt die Frage.
            var no = window.GetVisualDescendants().OfType<RadioButton>().First(r => r.Name == "ScanNo" && r.DataContext is ViewModels.ScanQuestionRow { Key: "skin" });
            Assert.EndsWith(": Nein", AutomationProperties.GetName(no), StringComparison.Ordinal);
            Assert.True(AutomationProperties.GetName(no)!.Length > ": Nein".Length);

            // Übernehmen ist aktiv und meldet beim Klick die fehlenden Pflichtangaben.
            var accept = Named<Button>(window, "ConfirmButton");
            Assert.True(accept.IsEffectivelyEnabled);
            Assert.Contains("Noch ohne Ja/Nein: 1 Frage(n).", DialogTexts(window));
            Assert.Contains("Noch gelb: 1 Feld(er).", DialogTexts(window));

            // Der Klick sendet nichts, markiert die fehlende Antwort und sagt es in der Zeile unter den Feldern.
            await ClickVisible(window, "ConfirmButton");
            await Pump(Settling);
            Assert.DoesNotContain(stub.Calls, c => c.Route.Contains("/confirm", StringComparison.Ordinal));
            Assert.Contains("Bitte Ja oder Nein wählen.", DialogTexts(window));
            Assert.Contains("Nicht übernommen. Bitte die markierten Angaben ergänzen.", DialogTexts(window));

            await AnswerSkinAndConfirmPaper(window);

            Assert.True(accept.IsEffectivelyEnabled);
            Assert.DoesNotContain("Unsicher: Beide Kästchen angekreuzt", DialogTexts(window));

            // Bestätigen: Esc während des Übernehmens lässt den Dialog offen, danach liegt der Bogen vor.
            await ClickVisible(window, "ConfirmButton");
            await Pump(Settling);

            await PumpUntil(() => main.DialogHost.Current is null && !string.IsNullOrEmpty(calendar.Toast.Text));
            Assert.False(canCancelWhileSaving, "Abbrechen ist während des Übernehmens gesperrt");
            Assert.True(IsShown(window, "SidePanel"), "Esc während des Übernehmens gehört dem Dialog; der Termin bleibt offen");
            var call = Assert.Single(stub.Calls, c => c.Route == $"POST {AnamnesisRoute}/scans/{ScanId}/confirm");
            Assert.Contains("\"key\":\"skin\",\"yes\":false", call.Body, StringComparison.Ordinal);
            Assert.Contains("\"consentOnPaper\":true", call.Body, StringComparison.Ordinal);
            Assert.Contains("\"signedOnPaper\":true", call.Body, StringComparison.Ordinal);
            Assert.Null(main.DialogHost.Current);
            Assert.Contains("Liegt vor: auf Papier am 19.10.2026, gültig bis 19.10.2036.", PanelTexts(window, "AnamnesisCard"));
            Assert.Equal("Anamnese vom Papierbogen übernommen", calendar.Toast.Text);
            return calendar;
        }, stub);
    }

    [Fact]
    public Task Offener_Bogen_Klick_auf_Pruefen_oeffnet_den_Dialog_Schliessen_speichert_nichts_und_Foto_verwerfen_ruft_DELETE()
    {
        var stub = ScanApi()
            .On($"GET {AnamnesisRoute}/overview", OpenScan())
            .On($"DELETE {AnamnesisRoute}/scans/{ScanId}", null, HttpStatusCode.NoContent);
        return Render("hell", "termin-anamnese-offen", async (window, main) =>
        {
            var calendar = await OpenSelected(main);
            Assert.Contains("Papierbogen vom 19.10.2026 wartet auf Prüfung.", PanelTexts(window, "AnamnesisCard"));

            await ClickScrolled(window, "ReviewScanButton");
            await Pump(Settling);

            Assert.True(IsShown(window, "DialogCard"));
            Assert.Contains("Haben Sie Allergien?", DialogTexts(window));

            // Schließen ohne Bestätigen speichert nichts.
            await ClickVisible(window, "CancelButton");
            await Pump(Settling);
            Assert.Null(main.DialogHost.Current);
            Assert.DoesNotContain(stub.Calls, c => c.Route.Contains("/confirm", StringComparison.Ordinal));
            Assert.DoesNotContain(stub.Calls, c => c.Route.StartsWith("DELETE", StringComparison.Ordinal));

            // Verwerfen ruft DELETE.
            await ClickScrolled(window, "ReviewScanButton");
            await Pump(Settling);
            await ClickVisible(window, "DiscardScanButton");
            await Pump(Settling);

            Assert.Contains(stub.Calls, c => c.Route == $"DELETE {AnamnesisRoute}/scans/{ScanId}");
            Assert.Null(main.DialogHost.Current);
            Assert.Equal("Foto verworfen", calendar.Toast.Text);
            return calendar;
        }, stub);
    }

    [Fact]
    public Task Nicht_lesbares_Foto_meldet_den_Fehler_und_abgelehntes_Foto_den_Text_ohne_Dialog() => Render("hell", "termin-anamnese-lesefehler", async (window, main) =>
    {
        var calendar = await SignedInCalendar(main);
        var picker = new FakeFilePicker { BytesFailure = new IOException("gesperrt") };
        calendar.Files = picker;
        calendar.OpenAppointment(SpaSample.Selected);
        await Pump(Settling);

        // Nicht lesbar: Fehler, kein Absturz.
        await ClickScrolled(window, "UploadPhotoButton");
        await PumpUntil(() => PanelTexts(window, "AnamnesisCard").Contains("Foto konnte nicht hochgeladen werden."));
        Assert.Null(main.DialogHost.Current);
        Assert.Contains("Foto konnte nicht hochgeladen werden.", PanelTexts(window, "AnamnesisCard"));

        // Abgelehnt: der Text der API, kein Dialog.
        // Dieselbe Auswahl liefert jetzt ein Foto; das Panel hat sie beim Öffnen übernommen.
        picker.BytesFailure = null;
        picker.Bytes = TinyPng;
        await ClickScrolled(window, "UploadPhotoButton");
        await PumpUntil(() => PanelTexts(window, "AnamnesisCard").Any(t => t.StartsWith("Foto nicht angenommen.", StringComparison.Ordinal)));
        Assert.Null(main.DialogHost.Current);
        Assert.Contains("Foto nicht angenommen. Erlaubt ist ein Foto als JPEG, PNG oder WebP bis 5 MB.", PanelTexts(window, "AnamnesisCard"));
        return calendar;
    }, ScanApi().On($"POST {AnamnesisRoute}/scans", null, HttpStatusCode.BadRequest));

    [Fact]
    public Task Foto_fehlt_nennt_der_Dialog_den_Fehler()
    {
        var stub = ScanApi().On($"GET {AnamnesisRoute}/scans/{ScanId}/image", null, HttpStatusCode.NotFound);
        return Render("hell", "termin-anamnese-ohne-foto", async (window, main) =>
        {
            var calendar = await OpenWithPhoto(window, main);

            Assert.Contains("Foto nicht geladen. Den Bogen schließen und erneut öffnen.", DialogTexts(window));
            return calendar;
        }, stub);
    }

    [Fact]
    public Task Waehrend_die_KI_liest_fragt_der_Dialog_alle_zwei_Sekunden_nach()
    {
        var clock = new StoppedTime();
        var reading = true;
        var stub = ScanApi().OnJson($"GET {AnamnesisRoute}/scans/{ScanId}", _ => Scan(reading ? AnamnesisScanStatus.Reading : AnamnesisScanStatus.ReadyForReview));
        return Render("hell", "termin-anamnese-liest", async (window, main) =>
        {
            var calendar = await OpenWithPhoto(window, main);
            Assert.Contains("Die KI liest den Bogen …", DialogTexts(window));

            reading = false;
            clock.Advance(TimeSpan.FromSeconds(2));
            await Pump(Settling);

            Assert.Contains("Haben Sie Allergien?", DialogTexts(window));
            return calendar;
        }, stub, time: clock);
    }
}
