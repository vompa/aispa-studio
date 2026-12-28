using System.ComponentModel;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.ViewModels;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Views;

/// <summary>
/// Karten in eigenen Fenstern (<see cref="CardPopup"/>) und die Rückfragen des Hauptfensters: Eine Karte liegt nie über einem Dialog, und Esc schließt sie wie jede andere
/// Fläche (Design-Brief 5.21).
/// </summary>
public partial class MainWindow
{
    private readonly HashSet<CardPopup> _cardsBehindDialog = [];

    private void OnDialogHostChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(ConfirmDialogHost.HasDialog) || _main is not { } main)
        {
            return;
        }

        if (main.DialogHost.HasDialog)
        {
            foreach (var card in _openPopups.OfType<CardPopup>().ToList())
            {
                HoldBehindDialog(card);
            }

            return;
        }

        var cards = _cardsBehindDialog.Where(c => GetTopLevel(c) == this).ToList();
        _cardsBehindDialog.Clear();
        foreach (var card in cards)
        {
            card.Release();
        }
    }

    private void HoldBehindDialog(CardPopup card)
    {
        _cardsBehindDialog.Add(card);
        card.Hold();
    }

    /// <summary>
    /// Esc schließt die offene Karte, bevor etwas dahinter die Taste bekommt. Eine Klappliste oder ein Menü darüber und ein geändertes Feld (5.16) gehen vor.
    /// </summary>
    private bool TryCloseCard(KeyEventArgs e)
    {
        if (e is not { Key: Key.Escape, KeyModifiers: KeyModifiers.None }
            || _openPopups.OfType<CardPopup>().FirstOrDefault(c => c.CloseCommand is not null) is not { } card
            || _openPopups.Any(p => p is not CardPopup && p.Child is not ToolTip))
        {
            return false;
        }

        var focused = FocusManager?.GetFocusedElement();
        var wasInside = focused is Visual inside && card.Child?.IsVisualAncestorOf(inside) == true;
        if (wasInside && FieldBehaviors.HasPendingChange(focused))
        {
            return false;
        }

        card.CloseCommand!.Execute(null);
        if (wasInside)
        {
            // Der Fokus geht an den Knopf zurück, an dem die Karte hängt.
            card.PlacementTarget?.Focus(NavigationMethod.Tab);
        }

        return true;
    }
}
