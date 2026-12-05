using System.Windows.Input;
using AispaStudio.Desktop.Localization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace AispaStudio.Desktop.Controls;

/// <summary>
/// Fußleiste der Masken in der Verwaltung (R05 Slice 93): „Speichern“ (primär, Strg+S über <see cref="SaveShortcut"/>), „Verwerfen“ (nur mit Änderungen
/// bedienbar). Die Bestätigung nach dem Speichern zeigt der Toast der Shell (<c>ToastState</c>). Die Maske um die Leiste ist der Bereich für Strg+S
/// (<c>ui:SaveShortcut.IsScope="True"</c>).
/// </summary>
public sealed class SaveBar : StackPanel
{
    public static readonly StyledProperty<ICommand?> SaveCommandProperty = AvaloniaProperty.Register<SaveBar, ICommand?>(nameof(SaveCommand));

    public static readonly StyledProperty<ICommand?> DiscardCommandProperty = AvaloniaProperty.Register<SaveBar, ICommand?>(nameof(DiscardCommand));

    public static readonly StyledProperty<bool> CanDiscardProperty = AvaloniaProperty.Register<SaveBar, bool>(nameof(CanDiscard));

    private readonly Button _save = new() { Name = "SaveButton", };
    private readonly Button _discard = new() { Name = "DiscardButton", };

    static SaveBar()
    {
        SaveCommandProperty.Changed.AddClassHandler<SaveBar>((bar, e) => bar._save.Command = e.NewValue as ICommand);
        DiscardCommandProperty.Changed.AddClassHandler<SaveBar>((bar, e) => bar._discard.Command = e.NewValue as ICommand);
        CanDiscardProperty.Changed.AddClassHandler<SaveBar>((bar, e) => bar._discard.IsEnabled = e.NewValue is true);
    }

    public SaveBar()
    {
        Orientation = Orientation.Horizontal;
        Spacing = 8;
        _save.Bind(Button.ContentProperty, new TExtension(TextKeys.Keys.Controls.SaveBar.Save).ProvideValue());
        _discard.Bind(Button.ContentProperty, new TExtension(TextKeys.Keys.Controls.SaveBar.Discard).ProvideValue());
        _save.Classes.Add("primary");
        SaveShortcut.SetIsSave(_save, true);
        _save.Bind(ToolTip.TipProperty, new TExtension(TextKeys.Keys.Controls.SaveBar.SaveTip).ProvideValue());
        _discard.Classes.Add("ghost");
        _discard.IsEnabled = false;
        _discard.Bind(ToolTip.TipProperty, new TExtension(TextKeys.Keys.Controls.SaveBar.DiscardTip).ProvideValue());
        _discard.Bind(DisabledHint.TextProperty, new TExtension(TextKeys.Keys.Controls.SaveBar.DiscardDisabled).ProvideValue());
        Children.Add(_save);
        Children.Add(_discard);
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

    /// <summary>Es gibt ungespeicherte Änderungen; nur dann lässt sich verwerfen.</summary>
    public bool CanDiscard
    {
        get => GetValue(CanDiscardProperty);
        set => SetValue(CanDiscardProperty, value);
    }
}
