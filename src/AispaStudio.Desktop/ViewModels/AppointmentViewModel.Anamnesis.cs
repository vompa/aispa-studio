using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Eine Antwort des Bogens in der Karte; <c>IsFlagged</c> hebt ein „Ja“ hervor.</summary>
public sealed record AnamnesisAnswerRow(string Question, string Answer, bool IsFlagged);

/// <summary>Ein Abruf der Gesundheitsdaten im Protokoll: Zeitpunkt und Person, darunter wozu.</summary>
public sealed record HealthAccessRow(string Who, string What);

/// <summary>Ein fotografierter Bogen, der noch gelesen wird oder auf Prüfung wartet.</summary>
public sealed record AnamnesisScanRow(string Text, bool CanReview, IRelayCommand Review);

// ---------- Anamnese am Termin (Ä300, Ä304): Stand mit ViewCalendar, Antworten und Prüfen mit ViewHealthData, Abläufe mit Book; der Server prüft alles ----------
public partial class AppointmentViewModel
{
    private const long MaxPhotoBytes = 50 * 1024 * 1024;

    private string PhotoRejected => T(TextKeys.Keys.Appointment.Anamnesis.PhotoRejected);

    private string PhotoFailed => T(TextKeys.Keys.Appointment.Anamnesis.PhotoFailed);

    private string PhotoWaits => T(TextKeys.Keys.Appointment.Anamnesis.PhotoWaits);

    private static readonly string[] PhotoPatterns = ["*.jpg", "*.jpeg", "*.png", "*.webp"];

    /// <summary>Kurztitel für die Übersicht im Termin; der volle Fragetext steht im Bogen.</summary>
    private static readonly Dictionary<string, string> AnamnesisQuestions = new()
    {
        ["allergies"] = TextKeys.Keys.Appointment.AnamnesisQuestion.Allergies,
        ["skin"] = TextKeys.Keys.Appointment.AnamnesisQuestion.Skin,
        ["circulation"] = TextKeys.Keys.Appointment.AnamnesisQuestion.Circulation,
        ["pregnancy"] = TextKeys.Keys.Appointment.AnamnesisQuestion.Pregnancy,
        ["medication"] = TextKeys.Keys.Appointment.AnamnesisQuestion.Medication,
        ["surgery"] = TextKeys.Keys.Appointment.AnamnesisQuestion.Surgery,
        ["other"] = TextKeys.Keys.Appointment.AnamnesisQuestion.Other,
    };

    private string AnamnesisPath => $"api/customers/{Appointment.CustomerId}/anamnesis";

    /// <summary>Der Dateidialog für das Foto des Bogens.</summary>
    public IFilePicker? Files { get; init; }

    /// <summary>Antworten lesen und fotografierte Bögen prüfen (<see cref="AccessRight.ViewHealthData"/>); ohne das Recht nur den Stand.</summary>
    public bool MayReadHealthData { get; init; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAnamnesis), nameof(AnamnesisStateText), nameof(AnamnesisChipText), nameof(AnamnesisChipIsWarn), nameof(HasAnamnesisRecord), nameof(CanReadAnamnesisRecord), nameof(AnamnesisScans),
        nameof(CanSeeHealthAccesses))]
    public partial AnamnesisOverview? AnamnesisOverview { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowRecordText), nameof(ShowRecordName))]
    public partial bool ShowAnamnesisRecord { get; private set; }

    [ObservableProperty]
    public partial IReadOnlyList<AnamnesisAnswerRow> AnamnesisAnswers { get; private set; } = [];

    /// <summary>Abrufprotokoll der Gesundheitsdaten (ADR 0013, Nachtrag 19.11.2026): nur die Leitung (Recht, Personal zu verwalten).</summary>
    public bool MaySeeHealthAccesses { get; init; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowAccessesText), nameof(HasNoHealthAccesses))]
    public partial IReadOnlyList<HealthAccessRow>? HealthAccesses { get; private set; }

    public bool CanSeeHealthAccesses => MaySeeHealthAccesses && HasAnamnesisRecord;

    public bool HasNoHealthAccesses => HealthAccesses is { Count: 0 };

    public string ShowAccessesText => HealthAccesses is null ? T(TextKeys.Keys.Appointment.View.ShowAccessesText) : T(TextKeys.Keys.Appointment.View.ShowAccessesText2);

    public ConsentLanguage AnamnesisLanguage
    {
        get;
        set => SetChoice(ref field, value);
    } = ConsentLanguage.For(translator)[0];

    /// <summary>„Einwilligung auf dem Bogen angekreuzt“: gilt für das nächste Foto. Ohne Haken liest die KI den Bogen nicht.</summary>
    [ObservableProperty]
    public partial bool IsPhotoConsentConfirmed { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAnamnesisMessage))]
    public partial string? AnamnesisMessage { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasTabletLink), nameof(TabletLinkUrl), nameof(TabletLinkValidity), nameof(IsTabletLinkLocal))]
    public partial AnamnesisTabletLink? TabletLink { get; private set; }

    [ObservableProperty]
    public partial Bitmap? TabletQr { get; private set; }

    public bool HasAnamnesis => AnamnesisOverview is not null;

    public bool HasAnamnesisRecord => AnamnesisOverview?.LastSubmittedAt is not null;

    public bool CanReadAnamnesisRecord => MayReadHealthData && HasAnamnesisRecord;

    public bool HasAnamnesisMessage => AnamnesisMessage is not null;

    public bool HasTabletLink => TabletLink is not null;

    /// <summary>Tablet, Papier und Foto brauchen das Recht zum Buchen; der Server prüft es ebenso.</summary>
    public bool CanRunAnamnesisFlows => MayBook;

    public string ShowRecordText => ShowAnamnesisRecord ? T(TextKeys.Keys.Appointment.Anamnesis.HideRecord) : T(TextKeys.Keys.Appointment.Anamnesis.ShowRecord);

    public string ShowRecordName => ShowAnamnesisRecord ? T(TextKeys.Keys.Appointment.View.ShowRecordName) : T(TextKeys.Keys.Appointment.View.ShowRecordName2);

    public string TabletLinkUrl => TabletLink?.Url ?? "";

    /// <summary>Die Adresse gilt nur auf dem PC mit AISPA Studio (Einzelplatz): kein Tablet erreicht sie, also kein QR-Code.</summary>
    public bool IsTabletLinkLocal => LocalAddress.IsLocal(TabletLink?.Url);

    public string TabletLinkValidity => TabletLink is { } link
        ? T(TextKeys.Keys.Appointment.Anamnesis.TabletLinkValidity, new { time = $"{DayLayout.Local(link.ExpiresAt, Zone):HH:mm}" })
        : "";

    public string AnamnesisStateText => AnamnesisOverview switch
    {
        null => "",
        { LastSubmittedAt: { } submitted } overview => SubmittedText(overview, submitted),
        _ => T(TextKeys.Keys.Appointment.View.AnamnesisStateText),
    };

    private string SubmittedText(AnamnesisOverview overview, DateTimeOffset submitted)
    {
        var channel = ChannelText(overview.Channel);
        var date = Day(submitted);
        var valid = overview.ValidUntil > Time.GetUtcNow();
        if (overview.ValidUntil is not { } end)
        {
            return valid
                ? T(TextKeys.Keys.Appointment.Anamnesis.SubmittedValid, new { channel, date })
                : T(TextKeys.Keys.Appointment.Anamnesis.SubmittedExpired, new { channel, date });
        }

        var until = Day(end);
        return valid
            ? T(TextKeys.Keys.Appointment.Anamnesis.SubmittedValidUntil, new { channel, date, until })
            : T(TextKeys.Keys.Appointment.Anamnesis.SubmittedExpiredUntil, new { channel, date, until });
    }

    /// <summary>Kennzeichen oben bei den Chips (Durchsicht, Befund 16): nur der Stand, keine Antworten.</summary>
    public string AnamnesisChipText => AnamnesisOverview switch
    {
        null => "",
        { LastSubmittedAt: not null } overview => overview.ValidUntil > Time.GetUtcNow() ? T(TextKeys.Keys.Appointment.View.AnamnesisChipText) : T(TextKeys.Keys.Appointment.View.AnamnesisChipText2),
        _ => T(TextKeys.Keys.Appointment.View.AnamnesisChipText3),
    };

    /// <summary>Fehlt oder abgelaufen: das Kennzeichen steht in der Warnfarbe, sonst in Grün.</summary>
    public bool AnamnesisChipIsWarn => AnamnesisOverview is not { LastSubmittedAt: not null } overview || overview.ValidUntil <= Time.GetUtcNow();

    public IReadOnlyList<AnamnesisScanRow> AnamnesisScans => AnamnesisOverview is { } overview
        ? [.. overview.OpenScans.Select(s => new AnamnesisScanRow(
            ScanText(s.Status == AnamnesisScanStatus.Reading, Day(s.UploadedAt)),
            MayReadHealthData, new AsyncRelayCommand(() => ReviewScanAsync(s.Id))))]
        : [];

    private string ScanText(bool reading, string date) => reading
        ? T(TextKeys.Keys.Appointment.Anamnesis.ScanReading, new { date })
        : T(TextKeys.Keys.Appointment.Anamnesis.ScanWaiting, new { date });

    private string ChannelText(string? channel) => channel switch
    {
        "Link" => "online",
        "Tablet" => T(TextKeys.Keys.Appointment.Anamnesis.ChannelTablet),
        "Papier" => T(TextKeys.Keys.Appointment.Anamnesis.ChannelPaper),
        _ => channel ?? "",
    };

    /// <summary>Erstes Element der Wege Tablet, Papier und Foto: Sprungziel für „schick … den Bogen“ (T-022, Ä385).</summary>
    public const string AnamnesisLanguageBox = "AnamnesisLanguageBox";

    /// <summary>Die Ladeaufrufe beim Öffnen (Anzahlung, Garantie, Erinnerungen, Einwilligung, Anamnese, Empfehlungen); der Kalender setzt sie.</summary>
    public Task Loads { get; internal set; } = Task.CompletedTask;

    /// <summary>
    /// „schick … den Bogen“ (T-022, Ä385): wartet, bis alle Karten des Panels geladen sind (sonst schöbe eine später sichtbare Karte darüber das Ziel wieder
    /// hinaus), und springt dann zum Abschnitt Anamnese. Ein Gast ohne Namen hat keinen: dort geht es zum Nachtragen des Namens.
    /// </summary>
    public async Task ShowAnamnesisAsync()
    {
        await Loads.ConfigureAwait(true);
        FocusRequested?.Invoke(IsPlaceholder ? CustomerSearchViewModel.SearchBox : AnamnesisLanguageBox);
    }

    /// <summary>Lädt den Stand; bei einem Fehler und bei einem Gast ohne Namen zeigt das Panel die Karte nicht.</summary>
    public async Task LoadAnamnesisAsync()
    {
        if (IsPlaceholder)
        {
            return;
        }

        AnamnesisOverview = (await Api.GetAsync<AnamnesisOverview>($"{AnamnesisPath}/overview").ConfigureAwait(true)).Value;
    }

    /// <summary>Holt den Bogen erst auf Klick: Wer ihn nicht öffnet, lädt keine Gesundheitsdaten.</summary>
    [RelayCommand]
    private async Task ToggleAnamnesisRecordAsync()
    {
        if (ShowAnamnesisRecord)
        {
            ShowAnamnesisRecord = false;
            AnamnesisAnswers = [];
            return;
        }

        var result = await Api.GetAsync<AnamnesisRecordDto>($"{AnamnesisPath}?appointmentId={Appointment.Id}").ConfigureAwait(true);
        if (result.Value is not { } record)
        {
            ShowFailure(T(TextKeys.Keys.Appointment.Anamnesis.RecordNotLoaded), result.Error);
            return;
        }

        AnamnesisAnswers = [.. record.Answers.Select(a => new AnamnesisAnswerRow(
            AnamnesisQuestions.TryGetValue(a.Key, out var question) ? T(question) : a.Key, AnswerText(a, Translator), a.Yes == true))];
        ShowAnamnesisRecord = true;
    }

    /// <summary>Wer die Gesundheitsdaten des Gastes wann wozu gelesen hat; die neuesten zuerst. Der Server liefert nur der Leitung.</summary>
    [RelayCommand]
    private async Task ToggleHealthAccessesAsync()
    {
        if (HealthAccesses is not null)
        {
            HealthAccesses = null;
            return;
        }

        var result = await Api.GetAsync<List<HealthAccessEntry>>($"{AnamnesisPath}/accesses").ConfigureAwait(true);
        if (result.Value is not { } entries)
        {
            ShowFailure(T(TextKeys.Keys.Appointment.Anamnesis.AccessesNotLoaded), result.Error);
            return;
        }

        HealthAccesses = [.. entries.Select(e => new HealthAccessRow(
            $"{DisplayFormats.Current.Date(DayLayout.Local(e.At, Zone))} {DayLayout.Local(e.At, Zone):HH:mm} · {e.Person}",
            PurposeText(e.Purpose) + (e.Treatment is { } treatment && e.AppointmentStart is { } start ? $" ({treatment} am {DisplayFormats.Current.PaddedDayMonth(DayLayout.Local(start, Zone))})" : "")))];
    }

    private string PurposeText(HealthAccessPurpose purpose) => purpose switch
    {
        HealthAccessPurpose.TreatmentCard => T(TextKeys.Keys.Appointment.Anamnesis.PurposeCard),
        HealthAccessPurpose.Anamnesis => T(TextKeys.Keys.Appointment.Anamnesis.PurposeAppointment),
        HealthAccessPurpose.Scan => T(TextKeys.Keys.Appointment.Anamnesis.PurposeScan),
        HealthAccessPurpose.Disclosure => T(TextKeys.Keys.Appointment.Anamnesis.PurposeDisclosure),
        HealthAccessPurpose.Assistant => T(TextKeys.Keys.Appointment.Anamnesis.PurposeAssistant),
        HealthAccessPurpose.AllergyFlag => T(TextKeys.Keys.Appointment.Anamnesis.PurposeAllergyFlag),
        _ => purpose.ToString(),
    };

    private static string AnswerText(AnamnesisAnswer answer, ITranslator translator)
    {
        var yesNo = answer.Yes switch { true => translator.Translate(TextKeys.Keys.Appointment.AnamnesisAnswer.Yes), false => translator.Translate(TextKeys.Keys.Appointment.AnamnesisAnswer.No), null => "" };
        return (yesNo, answer.Details) switch
        {
            ("", null or "") => "–",
            ("", { } details) => details,
            (_, null or "") => yesNo,
            (_, { } details) => $"{yesNo}: {details}",
        };
    }

    [RelayCommand]
    private async Task CreateTabletLinkAsync()
    {
        AnamnesisMessage = null;
        var result = await Api.PostAsync<AnamnesisTabletLink>($"{AnamnesisPath}/tablet", new AnamnesisLinkRequest(Appointment.Id, AnamnesisLanguage.Code)).ConfigureAwait(true);
        if (result.Value is not { } link)
        {
            AnamnesisMessage = T(TextKeys.Keys.Appointment.View.AnamnesisMessage);
            return;
        }

        TabletQr?.Dispose();
        TabletQr = LocalAddress.IsLocal(link.Url) ? null : QrCodeImage.Create(link.Url);
        TabletLink = link;
    }

    [RelayCommand]
    private void CloseTabletLink()
    {
        TabletLink = null;
        var qr = TabletQr;
        TabletQr = null;
        qr?.Dispose();
    }

    [RelayCommand]
    private async Task OpenTabletLinkAsync()
    {
        if (TabletLink is { } link && ContactActions() is { } actions)
        {
            await actions.LaunchAsync(new Uri(link.Url)).ConfigureAwait(true);
        }
    }

    /// <summary>Der Bogen kommt aus der API; der Standardbrowser zeigt ihn und öffnet den Druckdialog.</summary>
    [RelayCommand]
    private async Task PrintPaperSheetAsync()
    {
        AnamnesisMessage = null;
        var result = await Api.PostAsync<AnamnesisPaperSheet>($"{AnamnesisPath}/paper", new AnamnesisLinkRequest(Appointment.Id, AnamnesisLanguage.Code)).ConfigureAwait(true);
        if (result.Value is not { } sheet || ContactActions() is not { } actions)
        {
            AnamnesisMessage = T(TextKeys.Keys.Appointment.View.AnamnesisMessage2);
            return;
        }

        try
        {
            await actions.LaunchAsync(PrintFile.Write(PaperSheetDocument.Html(sheet), Time)).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AnamnesisMessage = T(TextKeys.Keys.Appointment.View.AnamnesisMessage3);
        }
    }

    [RelayCommand]
    private async Task UploadPhotoAsync()
    {
        if (Files is null)
        {
            return;
        }

        try
        {
            if (await Files.PickBytesAsync(T(TextKeys.Keys.Appointment.Anamnesis.PhotoPickerTitle), T(TextKeys.Keys.Appointment.Anamnesis.PhotoType), PhotoPatterns, MaxPhotoBytes).ConfigureAwait(true) is not { } photo)
            {
                return;
            }

            if (photo.Length == 0)
            {
                AnamnesisMessage = PhotoRejected;
                return;
            }

            AnamnesisMessage = T(TextKeys.Keys.Appointment.View.AnamnesisMessage4);
            var shrunk = await Task.Run(() => PhotoShrinker.Shrink(photo)).ConfigureAwait(true);
            using var body = new MultipartFormDataContent();
            var file = new ByteArrayContent(shrunk);
            file.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
            body.Add(file, "file", "bogen.jpg");
            body.Add(new StringContent(Appointment.Id.ToString("D", CultureInfo.InvariantCulture)), "appointmentId");
            body.Add(new StringContent(AnamnesisLanguage.Code), "language");
            body.Add(new StringContent(IsPhotoConsentConfirmed ? "true" : "false"), "consentConfirmed");
            var result = await Api.PostAsync<AnamnesisScanDto>($"{AnamnesisPath}/scans", body).ConfigureAwait(true);
            if (result.Value is not { } scan)
            {
                AnamnesisMessage = result.Status == HttpStatusCode.BadRequest ? PhotoRejected : PhotoFailed;
                return;
            }

            AnamnesisMessage = null;
            IsPhotoConsentConfirmed = false;
            await LoadAnamnesisAsync().ConfigureAwait(true);
            if (!MayReadHealthData)
            {
                ShowToast?.Invoke(PhotoWaits);
                return;
            }

            await ReviewScanAsync(scan.Id).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AnamnesisMessage = PhotoFailed;
        }
    }

    /// <summary>Der Vorschlag der KI gilt erst, wenn jemand aus dem Team ihn übernimmt; Schließen speichert nichts.</summary>
    private async Task ReviewScanAsync(Guid scanId)
    {
        if (Dialogs is not { } dialogs)
        {
            return;
        }

        ScanReviewDialogViewModel? dialog = null;
        var answer = await dialogs.ShowAsync(done =>
        {
            dialog = new ScanReviewDialogViewModel(Api, AnamnesisPath, scanId, Time, done, Translator);
            _ = dialog.LoadAsync();
            return dialog;
        }).ConfigureAwait(true);
        dialog?.Dispose();
        if (answer.Choice == ConfirmChoice.Cancelled)
        {
            return;
        }

        ShowAnamnesisRecord = false;
        AnamnesisAnswers = [];
        ShowToast?.Invoke(answer.IsConfirmed ? T(TextKeys.Keys.Appointment.Anamnesis.ScanApplied) : T(TextKeys.Keys.Appointment.Anamnesis.ScanDiscarded));
        await LoadAnamnesisAsync().ConfigureAwait(true);
    }
}
