using AispaStudio.Desktop.ViewModels;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;

namespace AispaStudio.Desktop.Views;

/// <summary>Maske „Protokolle“; das Verhalten steht im <see cref="LogViewModel"/>, der Speicherdialog für den Export kommt vom Fenster.</summary>
public partial class LogView : UserControl
{
    /// <summary>Unsichtbare Umbruchstelle nach den Punkten langer Bezeichner, nur für die Anzeige; beim Kopieren fällt sie weg.</summary>
    private const string Break = "\u200B";

    private const int LongWord = 30;

    public static readonly FuncValueConverter<string?, string?> BreakAtDots = new(text => text is null
        ? null
        : string.Join(' ', text.Split(' ').Select(word => word.Length > LongWord ? word.Replace(".", "." + Break, StringComparison.Ordinal) : word)));

    public LogView()
    {
        InitializeComponent();
        AttachedToVisualTree += (_, _) => BindFileSaver();
        DataContextChanged += (_, _) => BindFileSaver();
        KeyDown += OnKeyDown;
    }

    /// <summary>F5 liest neu, Esc schließt das Seitenpanel (steht im Tooltip von „Aktualisieren“ und des Kreuzes).</summary>
    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (DataContext is not LogViewModel model || e.KeyModifiers != KeyModifiers.None)
        {
            return;
        }

        if (e.Key == Key.F5)
        {
            model.RefreshCommand.Execute(null);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && model.HasPanel)
        {
            model.ClosePanelCommand.Execute(null);
            this.FindControl<ListBox>("List")?.Focus();
            e.Handled = true;
        }
    }

    private async void OnCopyingWithoutBreaks(object? sender, RoutedEventArgs e)
    {
        if (sender is SelectableTextBlock block && TopLevel.GetTopLevel(this)?.Clipboard is { } clipboard)
        {
            e.Handled = true;
            await clipboard.SetTextAsync(block.SelectedText.Replace(Break, string.Empty, StringComparison.Ordinal));
        }
    }

    private void BindFileSaver()
    {
        if (DataContext is LogViewModel model && TopLevel.GetTopLevel(this) is { } window)
        {
            StorageFileSaver.BindWindow(model, window);
        }
    }
}
