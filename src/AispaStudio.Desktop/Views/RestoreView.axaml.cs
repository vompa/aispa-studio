using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.ViewModels;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;

namespace AispaStudio.Desktop.Views;

public partial class RestoreView : UserControl
{
    public RestoreView()
    {
        InitializeComponent();
    }

    /// <summary>Beim Aufklappen verschwindet der Knopf; der Fokus geht auf das erste Feld.</summary>
    private void FocusFirstField(object? sender, RoutedEventArgs e) => Dispatcher.UIThread.Post(() => DumpFileBox.Focus(), DispatcherPriority.Background);

    /// <summary>Nach dem Zuklappen steht der Fokus wieder auf dem Knopf, der die Karte geöffnet hat, statt im Nichts.</summary>
    private void ReturnFocus(object? sender, RoutedEventArgs e) => Dispatcher.UIThread.Post(() => OpenButton.Focus(), DispatcherPriority.Background);

    /// <summary>Enter in einem Feld des Bereichs stellt wieder her; „Weiter“ ist bei offenem Bereich kein Standardknopf.</summary>
    private void SubmitOnEnter(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && e.Source is TextBox && DataContext is RestoreViewModel restore && restore.RestoreCommand.CanExecute(null))
        {
            restore.RestoreCommand.Execute(null);
            e.Handled = true;
        }
    }

    /// <summary>Datei-Dialog von Windows; der Pfad landet im Eingabefeld.</summary>
    private async void PickFile(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not RestoreViewModel restore || TopLevel.GetTopLevel(this)?.StorageProvider is not { CanOpen: true } storage)
        {
            return;
        }

        var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = Translations.Current.Translate(TextKeys.Keys.Startup.Restore.File.DialogTitle),
            AllowMultiple = false,
            FileTypeFilter = [new FilePickerFileType(Translations.Current.Translate(TextKeys.Keys.Startup.Restore.File.DialogType)) { Patterns = ["aispa-*.dump"] }],
        });
        if (files is [var file] && file.TryGetLocalPath() is { } path)
        {
            restore.DumpFile = path;
        }
    }
}
