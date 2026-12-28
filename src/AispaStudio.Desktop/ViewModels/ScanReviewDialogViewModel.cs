using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Eine Frage im Prüfdialog: der Vorschlag der KI; gelb markiert, bis jemand die Antwort angefasst hat.</summary>
public sealed partial class ScanQuestionRow : ObservableObject
{
    private readonly AnamnesisQuestion _question;
    private readonly string? _reason;
    private readonly ITranslator _translator;
    private readonly Action _changed;

    public ScanQuestionRow(AnamnesisQuestion question, ExtractedAnswer? suggestion, Action changed, ITranslator? translator = null)
    {
        _translator = translator ?? Translations.German;
        _question = question;
        _reason = suggestion?.Reason;
        _changed = () => { };
        Yes = suggestion?.Yes;
        Details = suggestion?.Details ?? "";
        IsUncertain = suggestion?.Uncertain == true;
        _changed = changed;
    }

    public string Key => _question.Key;

    public string Label => _question.Label;

    public string DetailsLabel => _question.DetailsLabel ?? _translator.Translate(TextKeys.Keys.Anamnesis.ScanReview.Answer);

    public bool IsYesNo => _question.Kind == AnamnesisQuestionKind.YesNo;

    public bool IsMissing => IsYesNo && Yes is null;

    public string UncertainText => _reason is null ? _translator.Translate(TextKeys.Keys.Anamnesis.ScanReview.UncertainCompare) : _translator.Translate(TextKeys.Keys.Anamnesis.ScanReview.Uncertain, new { reason = _reason });

    public string YesName => _translator.Translate(TextKeys.Keys.Anamnesis.ScanReview.YesName, new { label = Label });

    public string NoName => _translator.Translate(TextKeys.Keys.Anamnesis.ScanReview.NoName, new { label = Label });

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(YesChecked), nameof(NoChecked), nameof(IsMissing))]
    public partial bool? Yes { get; private set; }

    /// <summary>Fehler an der Frage, solange „Übernehmen“ keine Antwort gefunden hat (masken.md, R8); verschwindet mit der Antwort.</summary>
    [ObservableProperty]
    public partial string? MissingError { get; set; }

    partial void OnYesChanged(bool? value) => MissingError = null;

    [ObservableProperty]
    public partial string Details { get; set; }

    [ObservableProperty]
    public partial bool IsUncertain { get; private set; }

    public bool YesChecked
    {
        get => Yes == true;
        set => Choose(value, true);
    }

    public bool NoChecked
    {
        get => Yes == false;
        set => Choose(value, false);
    }

    public AnamnesisAnswer ToAnswer() => new(Key, IsYesNo ? Yes : null, Details.Length == 0 ? null : Details);

    private void Choose(bool isChecked, bool answer)
    {
        if (isChecked)
        {
            Yes = answer;
            Touch();
        }
    }

    partial void OnDetailsChanged(string value) => Touch();

    private void Touch()
    {
        IsUncertain = false;
        _changed();
    }
}

/// <summary>
/// Prüfen eines fotografierten Papierbogens: links das Foto, rechts der Vorschlag der KI. Gespeichert wird nur mit „Übernehmen“; die Prüfungen liegen beim Server,
/// die Sperre des Knopfs führt nur vorab durch den Bogen. Die Antworten und das Foto bleiben im Speicher, bis der Dialog geschlossen ist.
/// </summary>
public sealed partial class ScanReviewDialogViewModel : ConfirmDialogViewModel, IDisposable
{
    private static readonly TimeSpan ReadingPause = TimeSpan.FromSeconds(2);

    private readonly IWorkstationApi _api;
    private readonly string _path;
    private readonly TimeProvider _time;
    private readonly ITranslator _text;
    private readonly CancellationTokenSource _closing = new();
    private readonly CancellationToken _closingToken;

    public ScanReviewDialogViewModel(IWorkstationApi api, string anamnesisPath, Guid scanId, TimeProvider time, Action<ConfirmResult> answer, ITranslator? translator = null)
        : base(DialogRequest(translator ?? Translations.German), answer)
    {
        _text = translator ?? Translations.German;
        PhotoStatus = _text.Translate(TextKeys.Keys.Confirm.ScanReview.PhotoLoading);
        _api = api;
        _path = $"{anamnesisPath}/scans/{scanId}";
        _time = time;
        _closingToken = _closing.Token;
    }

    private static ConfirmRequest DialogRequest(ITranslator text) => new(
        text.Translate(TextKeys.Keys.Confirm.ScanReview.Title), text.Translate(TextKeys.Keys.Ai.Label.Disclaimer), text.Translate(TextKeys.Keys.Common.Action.Apply),
        CancelText: text.Translate(TextKeys.Keys.Common.Action.Close));

    [ObservableProperty]
    public partial Bitmap? Photo { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPhotoStatus))]
    public partial string? PhotoStatus { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasForm))]
    [NotifyPropertyChangedFor(nameof(CanAccept))]
    public partial IReadOnlyList<ScanQuestionRow> Questions { get; private set; } = [];

    [ObservableProperty]
    public partial bool IsReading { get; private set; } = true;

    [ObservableProperty]
    public partial string ReaderText { get; private set; } = "";

    [ObservableProperty]
    public partial bool IsReadByAi { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNote))]
    public partial string? Note { get; private set; }

    /// <summary>Namen der Felder (<c>x:Name</c>): das erste fehlende Feld bekommt nach „Übernehmen“ den Fokus.</summary>
    public const string AnswerField = "ScanYes";

    public const string SignatureField = "ScanSignature";

    public const string SignedField = "ScanSignedBox";

    public const string ConsentField = "ScanConsentBox";

    [ObservableProperty]
    public partial string Signature { get; set; } = "";

    /// <summary>Fehler an Unterschrift, Unterschriftsfeld und Einwilligung (masken.md, R8); jeder verschwindet mit der nächsten Eingabe.</summary>
    [ObservableProperty]
    public partial string? SignatureError { get; private set; }

    [ObservableProperty]
    public partial string? SignedError { get; private set; }

    [ObservableProperty]
    public partial string? ConsentError { get; private set; }

    partial void OnIsSignedChanged(bool value) => SignedError = null;

    partial void OnHasConsentOnPaperChanged(bool value) => ConsentError = null;

    [ObservableProperty]
    public partial bool IsSignatureUncertain { get; private set; }

    [ObservableProperty]
    public partial bool IsSigned { get; set; }

    [ObservableProperty]
    public partial bool HasConsentOnPaper { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanAccept))]
    public partial bool IsBusy { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? Error { get; private set; }

    public bool HasForm => Questions.Count > 0;

    public bool HasPhotoStatus => PhotoStatus is not null;

    public bool HasNote => !string.IsNullOrEmpty(Note);

    public bool HasError => Error is not null;

    private int MissingCount => Questions.Count(q => q.IsMissing);

    private int OpenCount => Questions.Count(q => q.IsUncertain) + (IsSignatureUncertain ? 1 : 0);

    public string MissingText => MissingCount > 0 ? _text.Translate(TextKeys.Keys.Confirm.ScanReview.Missing, new { count = MissingCount }) : "";

    public string OpenText => OpenCount > 0 ? _text.Translate(TextKeys.Keys.Confirm.ScanReview.Open, new { count = OpenCount }) : "";

    public bool HasMissing => MissingCount > 0;

    public bool HasOpen => OpenCount > 0;

    public bool CanAccept => HasForm && !IsBusy;

    /// <summary>Solange die KI liest, fragt der Dialog alle zwei Sekunden nach; das Hochladen selbst wartet nicht darauf.</summary>
    public async Task LoadAsync()
    {
        _ = LoadPhotoAsync();
        try
        {
            var result = await _api.GetAsync<AnamnesisScanDto>(_path, _closingToken).ConfigureAwait(true);
            while (result.Value is { Status: AnamnesisScanStatus.Reading })
            {
                await Task.Delay(ReadingPause, _time, _closingToken).ConfigureAwait(true);
                result = await _api.GetAsync<AnamnesisScanDto>(_path, _closingToken).ConfigureAwait(true);
            }

            var form = await _api.GetAsync<AnamnesisFormDefinition>("api/online/anamnesis/form?language=de", _closingToken).ConfigureAwait(true);
            if (_closing.IsCancellationRequested)
            {
                return;
            }

            if (result.Value is not { } scan || form.Value is not { } definition)
            {
                IsReading = false;
                Error = _text.Translate(TextKeys.Keys.Confirm.ScanReview.Error.NotLoaded);
                return;
            }

            Show(scan, definition);
        }
        catch (OperationCanceledException) when (_closing.IsCancellationRequested)
        {
            // Der Dialog ist zu; es wartet niemand mehr auf den Bogen.
        }
    }

    private void Show(AnamnesisScanDto scan, AnamnesisFormDefinition form)
    {
        IsReading = false;
        IsReadByAi = scan.Reader != "Manuell";
        ReaderText = IsReadByAi ? _text.Translate(TextKeys.Keys.Confirm.ScanReview.Reader.Ai, new { reader = scan.Reader }) : _text.Translate(TextKeys.Keys.Confirm.ScanReview.Reader.Manual);
        Note = scan.Note;
        Signature = scan.Signature ?? "";
        HasConsentOnPaper = scan.ConsentChecked == true;
        IsSignatureUncertain = scan.SignatureUncertain;
        Questions = [.. form.Questions.Select(q => new ScanQuestionRow(q, scan.Answers.FirstOrDefault(a => a.Key == q.Key), RefreshCounts, _text))];
        RefreshCounts();
    }

    private async Task LoadPhotoAsync()
    {
        try
        {
            var image = await _api.GetBytesAsync($"{_path}/image", _closingToken).ConfigureAwait(true);
            if (_closing.IsCancellationRequested)
            {
                return;
            }

            if (image.Value is not { } bytes)
            {
                PhotoStatus = _text.Translate(TextKeys.Keys.Confirm.ScanReview.PhotoFailed);
                return;
            }

            using var stream = new MemoryStream(bytes);
            Photo = new Bitmap(stream);
            PhotoStatus = null;
        }
        catch (OperationCanceledException)
        {
            // Ist der Dialog zu, braucht das Foto niemand mehr; sonst lief das Zeitlimit ab.
            if (!_closing.IsCancellationRequested)
            {
                PhotoStatus = _text.Translate(TextKeys.Keys.Confirm.ScanReview.PhotoFailed);
            }
        }
    }

    protected override bool CanCancel() => !IsBusy;

    partial void OnIsBusyChanged(bool value) => CancelCommand.NotifyCanExecuteChanged();

    partial void OnSignatureChanged(string value)
    {
        SignatureError = null;
        if (HasForm)
        {
            IsSignatureUncertain = false;
            RefreshCounts();
        }
    }

    private void RefreshCounts()
    {
        OnPropertyChanged(nameof(MissingText));
        OnPropertyChanged(nameof(OpenText));
        OnPropertyChanged(nameof(HasMissing));
        OnPropertyChanged(nameof(HasOpen));
    }

    [RelayCommand]
    private async Task AcceptAsync()
    {
        foreach (var question in Questions)
        {
            question.MissingError = question.IsMissing ? _text.Translate(TextKeys.Keys.Confirm.ScanReview.Error.AnswerMissing) : null;
        }

        SignatureError = string.IsNullOrWhiteSpace(Signature) ? _text.Translate(TextKeys.Keys.Confirm.ScanReview.Error.SignatureMissing) : null;
        SignedError = IsSigned ? null : _text.Translate(TextKeys.Keys.Confirm.ScanReview.Error.SignedMissing);
        ConsentError = HasConsentOnPaper ? null : _text.Translate(TextKeys.Keys.Confirm.ScanReview.Error.ConsentMissing);
        if (MissingCount > 0 || SignatureError is not null || SignedError is not null || ConsentError is not null)
        {
            Error = _text.Translate(TextKeys.Keys.Confirm.ScanReview.Error.MarkedMissing);
            RequestFocus(MissingCount > 0 ? AnswerField : SignatureError is not null ? SignatureField : SignedError is not null ? SignedField : ConsentField);
            return;
        }

        IsBusy = true;
        Error = null;
        var confirmation = new AnamnesisScanConfirmation([.. Questions.Select(q => q.ToAnswer())], HasConsentOnPaper, IsSigned, Signature, null);
        var result = await _api.PostAsync<AnamnesisRecordDto>($"{_path}/confirm", confirmation).ConfigureAwait(true);
        IsBusy = false;
        if (result.Error is null)
        {
            Answer(new ConfirmResult(ConfirmChoice.Confirmed));
        }
        else
        {
            Error = (int)result.Status is < 400 or >= 500 || string.IsNullOrWhiteSpace(result.Error)
                ? _text.Translate(TextKeys.Keys.Confirm.ScanReview.Error.NotAccepted)
                : _text.Translate(TextKeys.Keys.Confirm.ScanReview.Error.NotAcceptedReason, new { reason = result.Error });
        }
    }

    [RelayCommand]
    private async Task DiscardAsync()
    {
        IsBusy = true;
        Error = null;
        var result = await _api.DeleteAsync<object>(_path).ConfigureAwait(true);
        IsBusy = false;
        if (result.Error is null)
        {
            Answer(new ConfirmResult(ConfirmChoice.Alternative));
        }
        else
        {
            Error = _text.Translate(TextKeys.Keys.Confirm.ScanReview.Error.PhotoNotDiscarded);
        }
    }

    public void Dispose()
    {
        _closing.Cancel();
        _closing.Dispose();
        var photo = Photo;
        Photo = null;
        photo?.Dispose();
    }
}
