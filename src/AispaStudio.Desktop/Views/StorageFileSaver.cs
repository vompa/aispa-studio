using AispaStudio.Desktop.ViewModels;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace AispaStudio.Desktop.Views;

/// <summary>Der Speicherdialog von Windows für die Masken der Verwaltung: fragt nach dem Ort und schreibt die Bytes unverändert.</summary>
public sealed class StorageFileSaver(Visual host) : IFileSaver, IReportsSavedPath, IWindowDefault
{
    public string? LastSavedPath { get; private set; }
    private WindowOwner? Owner { get; init; }
    WindowOwner? IWindowDefault.Owner => Owner;

    internal static void BindWindow(ISavesFiles model, TopLevel window) => BindWindow(model.Files, model, window, saver => model.Files = saver);

    internal static void BindWindow(IFileSaver? current, object model, TopLevel window, Action<IFileSaver> set) =>
        WindowBinding.Bind(current, model, window, owner => new StorageFileSaver(owner.Window) { Owner = owner }, set);

    private TopLevel? Window => TopLevel.GetTopLevel(host);
    private bool CanSave => Owner?.IsCurrent != false;

    public async Task<bool> SaveAsync(string suggestedName, string typeName, IReadOnlyList<string> patterns, byte[] content)
    {
        LastSavedPath = null;
        if (!CanSave || Window?.StorageProvider is not { CanSave: true } storage)
        {
            return false;
        }

        using var file = await Window.WhileFileDialogOpenAsync(() => storage.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            SuggestedFileName = suggestedName,
            FileTypeChoices = [new FilePickerFileType(typeName) { Patterns = [.. patterns] }],
        })).ConfigureAwait(true);
        if (file is null || !CanSave)
        {
            return false;
        }

        await using (var stream = await file.OpenWriteAsync().ConfigureAwait(true))
        {
            if (!CanSave)
            {
                return false;
            }
            await stream.WriteAsync(content).ConfigureAwait(true);
        }
        if (!CanSave)
        {
            return false;
        }
        LastSavedPath = file.TryGetLocalPath();
        return true;
    }
}
