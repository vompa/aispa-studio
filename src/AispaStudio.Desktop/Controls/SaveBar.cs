using System.ComponentModel;
using System.Windows.Input;
using AispaStudio.Desktop.Localization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Layout;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.Controls;

/// <summary>
/// Fußleiste der Masken in der Verwaltung (R05 Slice 93): „Speichern“ (primär, Strg+S über <see cref="SaveShortcut"/>; nur mit Änderungen oder
/// <see cref="SaveAlways"/> bedienbar, Auftraggeber, 15.12.2026), „Verwerfen“ (nur mit Änderungen bedienbar). Die Bestätigung nach dem Speichern steht in der Leiste (<see cref="Confirm"/>,
/// Auftraggeber, 27.12.2026), rechts neben den Knöpfen und ohne Platz dafür in einer Zeile darüber. Die Maske um die Leiste ist der Bereich für Strg+S
/// (<c>ui:SaveShortcut.IsScope="True"</c>). Über den Knöpfen stehen eine Linie (1 px, <c>LineBrush</c>) und 12 Abstand (Brief 5.1); wo schon eine Trennung
/// steht oder die Knöpfe in einer Reihe mit anderen liegen, schaltet <see cref="ShowRule"/> sie ab.
/// </summary>
public sealed class SaveBar : StackPanel
{
    public static readonly StyledProperty<ICommand?> SaveCommandProperty = AvaloniaProperty.Register<SaveBar, ICommand?>(nameof(SaveCommand));

    public static readonly StyledProperty<ICommand?> DiscardCommandProperty = AvaloniaProperty.Register<SaveBar, ICommand?>(nameof(DiscardCommand));

    public static readonly StyledProperty<bool> CanDiscardProperty = AvaloniaProperty.Register<SaveBar, bool>(nameof(CanDiscard));

    public static readonly StyledProperty<bool> SaveAlwaysProperty = AvaloniaProperty.Register<SaveBar, bool>(nameof(SaveAlways));

    public static readonly StyledProperty<bool> ShowRuleProperty = AvaloniaProperty.Register<SaveBar, bool>(nameof(ShowRule), true);

    private readonly Border _rule = new() { Name = "SaveBarRule", };
    private readonly StackPanel _buttons = new() { Orientation = Orientation.Horizontal, Spacing = 8, };
    private readonly Button _save = new() { Name = "SaveButton", };
    private readonly Button _discard = new() { Name = "DiscardButton", };
    private readonly ConfirmationRow _row;
    private BindingExpressionBase? _saveHint;
    private BindingExpressionBase? _discardHint;
    private IAsyncRelayCommand? _watched;
    private int _confirmations;
    private Action? _lost;

    static SaveBar()
    {
        SaveCommandProperty.Changed.AddClassHandler<SaveBar>((bar, e) =>
        {
            bar._save.Command = e.NewValue as ICommand;
            bar.Watch(e.NewValue as IAsyncRelayCommand);
        });
        DiscardCommandProperty.Changed.AddClassHandler<SaveBar>((bar, e) => bar._discard.Command = e.NewValue as ICommand);
        CanDiscardProperty.Changed.AddClassHandler<SaveBar>((bar, e) =>
        {
            bar.UpdateDiscard();
            if (e.NewValue is true)
            {
                // Eine neue Änderung: „Gespeichert“ gilt nicht mehr.
                bar.Dismiss();
            }

            bar.UpdateSave();
        });
        SaveAlwaysProperty.Changed.AddClassHandler<SaveBar>((bar, _) => bar.UpdateSave());
        ShowRuleProperty.Changed.AddClassHandler<SaveBar>((bar, e) => bar._rule.IsVisible = e.NewValue is true);
    }

    public SaveBar()
    {
        Orientation = Orientation.Vertical;
        Spacing = 12;
        _rule.Classes.Add("divider");
        _save.Bind(Button.ContentProperty, new TExtension(TextKeys.Keys.Controls.SaveBar.Save).ProvideValue());
        _discard.Bind(Button.ContentProperty, new TExtension(TextKeys.Keys.Controls.SaveBar.Discard).ProvideValue());
        _save.Classes.Add("primary");
        SaveShortcut.SetIsSave(_save, true);
        _save.Bind(ToolTip.TipProperty, new TExtension(TextKeys.Keys.Controls.SaveBar.SaveTip).ProvideValue());
        _discard.Classes.Add("ghost");
        _discard.IsEnabled = false;
        _discard.Bind(ToolTip.TipProperty, new TExtension(TextKeys.Keys.Controls.SaveBar.DiscardTip).ProvideValue());
        _buttons.Children.Add(_save);
        _buttons.Children.Add(_discard);
        _row = new ConfirmationRow(_buttons);
        Children.Add(_rule);
        Children.Add(_row);
        UpdateSave();
        UpdateDiscard();
    }

    /// <summary>
    /// Zeigt die Bestätigung an der Leiste; eine neue ersetzt die alte. Zurück kommt, was genau diese wieder wegnimmt: Die Dauer bestimmt der Aufrufer
    /// (<c>ToastState</c>, wie beim Toast). Verschwindet die Leiste vorher mit ihrer Fläche oder ihrem Eintrag, ruft sie <paramref name="lost"/>.
    /// </summary>
    public Action Confirm(string text, Action lost)
    {
        var confirmation = ++_confirmations;
        _lost = lost;
        _row.Show(text);
        return () =>
        {
            if (confirmation == _confirmations)
            {
                Dismiss();
            }
        };
    }

    private void Dismiss()
    {
        _lost = null;
        _row.Clear();
    }

    private void Lose()
    {
        var lost = _lost;
        Dismiss();
        lost?.Invoke();
    }

    // Dieselbe Leiste mit einem anderen Eintrag oder nach einem Seitenwechsel zeigt keine alte Bestätigung.
    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        Lose();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        Watch(null);
        Lose();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Watch(SaveCommand as IAsyncRelayCommand);
    }

    // Der Befehl lebt länger als die Leiste; deshalb meldet sie sich beim Entfernen wieder ab.
    private void Watch(IAsyncRelayCommand? command)
    {
        if (_watched is not null)
        {
            _watched.PropertyChanged -= OnSaveRunningChanged;
        }

        _watched = command;
        if (command is not null)
        {
            command.PropertyChanged += OnSaveRunningChanged;
        }

        UpdateDiscard();
    }

    private void OnSaveRunningChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(IAsyncRelayCommand.IsRunning))
        {
            UpdateDiscard();
        }
    }

    /// <summary>
    /// „Verwerfen“ ist bedienbar, wenn etwas geändert ist und nicht gerade gespeichert wird (T-502). Den Grund „Verfügbar, sobald etwas geändert ist.“ trägt der Knopf nur ohne
    /// Änderung.
    /// </summary>
    private void UpdateDiscard()
    {
        _discard.IsEnabled = CanDiscard && _watched is not { IsRunning: true };
        if (CanDiscard)
        {
            _discardHint?.Dispose();
            _discardHint = null;
        }
        else
        {
            _discardHint ??= _discard.Bind(DisabledHint.TextProperty, new TExtension(TextKeys.Keys.Controls.SaveBar.DiscardDisabled).ProvideValue());
        }
    }

    /// <summary>Stellt die Bestätigung links vor die Knöpfe: in einer Kopfzeile, deren Knöpfe rechtsbündig stehen und rechts davon weitere folgen.</summary>
    public bool ConfirmationBefore
    {
        get => _row.Before;
        set => _row.Before = value;
    }

    /// <summary>
    /// „Speichern“ ist bedienbar, wenn etwas geändert ist oder <see cref="SaveAlways"/> gilt; dazu kommt wie bisher <c>CanExecute</c> des Befehls. Den Grund
    /// „Verfügbar, sobald etwas geändert ist.“ trägt der Knopf nur, solange genau diese Sperre greift, damit ein Befehl, der aus anderem Grund nicht kann, keinen falschen
    /// Grund zeigt.
    /// </summary>
    private void UpdateSave()
    {
        var unlocked = CanDiscard || SaveAlways;
        _save.IsEnabled = unlocked;
        if (unlocked)
        {
            _saveHint?.Dispose();
            _saveHint = null;
        }
        else
        {
            _saveHint ??= _save.Bind(DisabledHint.TextProperty, new TExtension(TextKeys.Keys.Controls.SaveBar.SaveDisabled).ProvideValue());
        }
    }

    public ICommand? SaveCommand
    {
        get => GetValue(SaveCommandProperty);
        set => SetValue(SaveCommandProperty, value);
    }

    public ICommand? DiscardCommand
    {
        get => GetValue(DiscardCommandProperty);
        set => SetValue(DiscardCommandProperty, value);
    }

    /// <summary>Die Linie über den Knöpfen; aus, wenn die Maske sie selbst setzt (Kopf der Behandlung, eigene Trennung, Knöpfe in einer Reihe).</summary>
    public bool ShowRule
    {
        get => GetValue(ShowRuleProperty);
        set => SetValue(ShowRuleProperty, value);
    }

    /// <summary>Es gibt ungespeicherte Änderungen; nur dann lässt sich verwerfen.</summary>
    public bool CanDiscard
    {
        get => GetValue(CanDiscardProperty);
        set => SetValue(CanDiscardProperty, value);
    }

    /// <summary>„Speichern“ ist auch ohne Änderung bedienbar: neuer Eintrag oder Erstanlage, die schon mit den Vorgaben gespeichert werden kann.</summary>
    public bool SaveAlways
    {
        get => GetValue(SaveAlwaysProperty);
        set => SetValue(SaveAlwaysProperty, value);
    }
}
