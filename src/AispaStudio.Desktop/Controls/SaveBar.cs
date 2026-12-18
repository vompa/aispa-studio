using System.Windows.Input;
using AispaStudio.Desktop.Localization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Layout;

namespace AispaStudio.Desktop.Controls;

/// <summary>
/// Fußleiste der Masken in der Verwaltung (R05 Slice 93): „Speichern“ (primär, Strg+S über <see cref="SaveShortcut"/>; nur mit Änderungen oder
/// <see cref="SaveAlways"/> bedienbar, Auftraggeber, 15.12.2026), „Verwerfen“ (nur mit Änderungen bedienbar). Die Bestätigung nach dem Speichern zeigt der Toast der Shell (<c>ToastState</c>). Die Maske um die Leiste ist der Bereich für Strg+S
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
    private BindingExpressionBase? _saveHint;

    static SaveBar()
    {
        SaveCommandProperty.Changed.AddClassHandler<SaveBar>((bar, e) => bar._save.Command = e.NewValue as ICommand);
        DiscardCommandProperty.Changed.AddClassHandler<SaveBar>((bar, e) => bar._discard.Command = e.NewValue as ICommand);
        CanDiscardProperty.Changed.AddClassHandler<SaveBar>((bar, e) =>
        {
            bar._discard.IsEnabled = e.NewValue is true;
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
        _discard.Bind(DisabledHint.TextProperty, new TExtension(TextKeys.Keys.Controls.SaveBar.DiscardDisabled).ProvideValue());
        _buttons.Children.Add(_save);
        _buttons.Children.Add(_discard);
        Children.Add(_rule);
        Children.Add(_buttons);
        UpdateSave();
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
