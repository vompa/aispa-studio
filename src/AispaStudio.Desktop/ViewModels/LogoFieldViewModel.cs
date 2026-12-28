using System.Net;
using System.Net.Http.Headers;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>
/// Das Feld „Logo“ mit Vorschau (T-336, ADR 0120): wiederverwendbar für die Firmendaten (<c>api/tenant/logo</c>) und den Standort (<c>api/locations/{id}/logo</c>).
/// Die App zeigt nur an: Die Vorschau ist die Variante „color“ aus der API, geprüft und umgerechnet wird beim Hochladen am Server. Hochladen und Entfernen
/// wirken sofort (eigener Aufruf wie die Abschnitte unter dem Standort-Formular), sie sind keine Eingabe der Maske und zählen nicht zu den ungespeicherten Änderungen.
/// </summary>
public sealed partial class LogoFieldViewModel : LocalizedViewModel
{
    /// <summary>Höchstgröße der Datei (Auftraggeber, 13.12.2026); der Server prüft sie erneut.</summary>
    public const long MaxBytes = 2 * 1024 * 1024;

    private static readonly string[] Patterns = ["*.png", "*.jpg", "*.jpeg"];

    private readonly IWorkstationApi _api;
    private readonly Guid? _locationId;
    private readonly ToastState _toast;

    public LogoFieldViewModel(IWorkstationApi api, Guid? locationId, bool canChange, ToastState? toast = null, ITranslator? translator = null)
        : base(translator, nameof(StatusText))
    {
        _api = api;
        _locationId = locationId;
        CanChange = canChange;
        _toast = toast ?? new ToastState(TimeProvider.System);
    }

    /// <summary>Wer das Logo ändern darf (<c>ManageOrganization</c>); der Server setzt es durch, die Maske blendet die Knöpfe nur aus.</summary>
    public bool CanChange { get; }

    /// <summary>Der Dateidialog des Fensters; die Ansicht setzt ihn.</summary>
    public IFilePicker? Files { get; set; }

    private bool IsLocation => _locationId is not null;

    /// <summary>Wo das Logo beschrieben und angezeigt wird: am Standort das geltende (eigenes, sonst das des Betriebs).</summary>
    private string ReadPath => IsLocation ? $"api/locations/{_locationId}/effective-logo" : "api/tenant/logo";

    private string WritePath => IsLocation ? $"api/locations/{_locationId}/logo" : "api/tenant/logo";

    [ObservableProperty]
    public partial bool IsLoaded { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowEmpty), nameof(StatusText), nameof(ShowRemove), nameof(CanRemove))]
    [NotifyCanExecuteChangedFor(nameof(RemoveCommand))]
    public partial bool HasLogo { get; private set; }

    /// <summary>Am Standort: Das Logo gehört dem Betrieb, der Standort hat kein eigenes.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText), nameof(ShowRemove), nameof(CanRemove))]
    [NotifyCanExecuteChangedFor(nameof(RemoveCommand))]
    public partial bool IsInherited { get; private set; }

    /// <summary>Die Vorschau (Variante „color“); sie hat höchstens 600 Punkte Breite, die Ansicht zeigt sie bis 240 × 120.</summary>
    [ObservableProperty]
    public partial Bitmap? Preview { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? Error { get; private set; }

    public bool HasError => Error is not null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanChoose), nameof(CanRemove))]
    [NotifyCanExecuteChangedFor(nameof(ChooseCommand), nameof(RemoveCommand))]
    public partial bool IsBusy { get; private set; }

    public bool ShowEmpty => IsLoaded && !HasLogo;

    public bool CanChoose => CanChange && !IsBusy;

    /// <summary>„Entfernen“ steht nur bei einem eigenen Logo da (am Standort nicht, wenn das des Betriebs gilt), sonst ist der Knopf ausgeblendet.</summary>
    public bool ShowRemove => HasLogo && !IsInherited;

    public bool CanRemove => CanChange && !IsBusy && ShowRemove;

    /// <summary>Was zum Bild gesagt wird: kein Logo, das des Betriebs (am Standort) oder das eigene Logo des Standorts.</summary>
    public string StatusText => !IsLoaded ? ""
        : !HasLogo ? T(TextKeys.Keys.Logo.Field.Empty)
        : IsInherited ? T(TextKeys.Keys.Logo.Field.Inherited)
        : IsLocation ? T(TextKeys.Keys.Logo.Field.Own)
        : "";

    /// <summary>Lädt Angaben und Vorschau; „kein Logo“ (404) ist ein gültiger Stand, jeder andere Fehler steht am Feld.</summary>
    [RelayCommand]
    public async Task LoadAsync()
    {
        Error = null;
        var info = await _api.GetAsync<BusinessLogoDto>(ReadPath).ConfigureAwait(true);
        if (info.Status == HttpStatusCode.NotFound)
        {
            Show(null, false);
            return;
        }

        if (info.Value is not { } logo)
        {
            Error = info.Error ?? T(TextKeys.Keys.Logo.Field.NotLoaded);
            return;
        }

        var image = await _api.GetBytesAsync($"{ReadPath}/color").ConfigureAwait(true);
        if (image.Value is not { } bytes || !TryDecode(bytes, out var bitmap))
        {
            Error = image.Error ?? T(TextKeys.Keys.Logo.Field.NotLoaded);
            return;
        }

        Show(bitmap, logo.Inherited);
    }

    private static bool TryDecode(byte[] bytes, out Bitmap? bitmap)
    {
        try
        {
            using var stream = new MemoryStream(bytes);
            bitmap = new Bitmap(stream);
            return true;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidDataException or IOException or NotSupportedException)
        {
            bitmap = null;
            return false;
        }
    }

    private void Show(Bitmap? bitmap, bool inherited)
    {
        Preview = bitmap;
        IsInherited = bitmap is not null && inherited;
        HasLogo = bitmap is not null;
        IsLoaded = true;
        OnPropertyChanged(nameof(StatusText));
    }

    [RelayCommand(CanExecute = nameof(CanChoose))]
    private async Task ChooseAsync()
    {
        if (Files is null)
        {
            return;
        }

        var picked = await Files.PickFileAsync(T(TextKeys.Keys.Logo.Field.PickerTitle), T(TextKeys.Keys.Logo.Field.PickerType), Patterns, MaxBytes).ConfigureAwait(true);
        if (picked is null)
        {
            return;
        }

        Error = null;
        if (picked.Size > MaxBytes)
        {
            Error = T(TextKeys.Keys.Logo.Field.TooLarge);
            return;
        }

        IsBusy = true;
        try
        {
            using var form = new MultipartFormDataContent();
            var file = new ByteArrayContent(picked.Content);
            var jpeg = picked.Name.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) || picked.Name.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase);
            file.Headers.ContentType = new MediaTypeHeaderValue(jpeg ? "image/jpeg" : "image/png");
            form.Add(file, "file", jpeg ? "logo.jpg" : "logo.png");
            var result = await _api.PutAsync<BusinessLogoDto>(WritePath, form).ConfigureAwait(true);
            if (result.Value is null)
            {
                Error = result.Error ?? T(TextKeys.Keys.Logo.Field.NotSaved);
                return;
            }
        }
        finally
        {
            IsBusy = false;
        }

        _toast.Show(T(TextKeys.Keys.Common.State.Saved));
        await LoadAsync().ConfigureAwait(true);
    }

    [RelayCommand(CanExecute = nameof(CanRemove))]
    private async Task RemoveAsync()
    {
        var answer = await AskAsync(new ConfirmRequest(T(TextKeys.Keys.Logo.Field.RemoveTitle),
            T(IsLocation ? TextKeys.Keys.Logo.Field.RemoveLocationText : TextKeys.Keys.Logo.Field.RemoveCompanyText),
            T(TextKeys.Keys.Common.Action.Remove))).ConfigureAwait(true);
        if (!answer.IsConfirmed)
        {
            return;
        }

        Error = null;
        IsBusy = true;
        try
        {
            var result = await _api.DeleteAsync<object>(WritePath).ConfigureAwait(true);
            if (!result.Ok)
            {
                Error = result.Error ?? T(TextKeys.Keys.Logo.Field.NotRemoved);
                return;
            }
        }
        finally
        {
            IsBusy = false;
        }

        _toast.Show(T(TextKeys.Keys.Logo.Field.Removed));
        await LoadAsync().ConfigureAwait(true);
    }

    [RelayCommand]
    private void CloseError() => Error = null;
}
