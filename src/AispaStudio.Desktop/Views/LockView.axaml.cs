using System.ComponentModel;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.ViewModels;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Views;

/// <summary>Sperrbild, PIN-Abfrage und Dialog „PIN festlegen“ (Design-Brief 5.37). Die Ansicht kümmert sich nur um den Fokus und reicht Esc und die erste Ziffer weiter.</summary>
public partial class LockView : UserControl
{
    private LockViewModel? _lock;
    private LoginViewModel? _people;

    public LockView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Watch(DataContext as LockViewModel);
        AddHandler(KeyDownEvent, OnKey, RoutingStrategies.Tunnel);
        AddHandler(TextInputEvent, OnText, RoutingStrategies.Tunnel);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        PostFocus();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        Watch(null);
    }

    private void Watch(LockViewModel? value)
    {
        if (_lock is { } old)
        {
            old.PropertyChanged -= OnLockChanged;
            old.Shell.FocusRequested -= FocusShellField;
        }

        _lock = value;
        if (_lock is { } current)
        {
            current.PropertyChanged += OnLockChanged;
            current.Shell.FocusRequested += FocusShellField;
        }

        WatchPeople(_lock?.People);
    }

    private void WatchPeople(LoginViewModel? people)
    {
        _people?.PropertyChanged -= OnPeopleChanged;
        _people = people;
        _people?.PropertyChanged += OnPeopleChanged;
    }

    private void OnPeopleChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(LoginViewModel.Person))
        {
            PostFocus();
        }
        else if (e.PropertyName == nameof(LoginViewModel.IsLoadingPeople) && _people is { IsLoadingPeople: false })
        {
            // Bis die Personen da waren, stand der Fokus auf „Zurück“.
            Dispatcher.UIThread.Post(() => FocusPeople(), DispatcherPriority.Loaded);
        }
    }

    private void OnLockChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(LockViewModel.People))
        {
            WatchPeople(_lock?.People);
        }
        else if (e.PropertyName == nameof(LockViewModel.Stage))
        {
            PostFocus();
        }
    }

    /// <summary>Holt den Fokus auf das erste Element des Schritts, wenn er nicht schon in der Sperre steht.</summary>
    public void FocusStage()
    {
        if (TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is Control { IsEffectivelyVisible: true, IsEffectivelyEnabled: true } focused && this.IsVisualAncestorOf(focused))
        {
            return;
        }

        switch (_lock?.Stage)
        {
            case LockStage.SetPin:
                LockPinInput.Focus();
                break;
            case LockStage.Cover:
                LockCover.Focus();
                break;
            case LockStage.Pin:
                LockPin.FocusPin();
                break;
            case LockStage.People when _people is { IsPinStep: true }:
                InPeopleCard<PinEntryView>()?.FocusPin();
                break;
            case LockStage.People when !FocusPeople():
                InPeopleCard<Button>(b => b.Name == "LockBack")?.Focus();
                break;
        }
    }

    private bool FocusPeople() => _lock?.Stage == LockStage.People && InPeopleCard<QuickSwitchPicker>()?.FocusPeople(_people?.LastPerson) == true;

    /// <summary>Raster und PIN-Abfrage der anderen entstehen aus der Vorlage.</summary>
    private T? InPeopleCard<T>(Func<T, bool>? which = null)
        where T : Control => LockPeopleCard.GetVisualDescendants().OfType<T>().FirstOrDefault(which ?? (_ => true));

    // Erst nach den Bindungen ist der Schritt sichtbar; ein verborgenes Element nimmt keinen Fokus an.
    private void PostFocus() => Dispatcher.UIThread.Post(FocusStage, DispatcherPriority.Loaded);

    private void FocusShellField(string name) => Dispatcher.UIThread.Post(() => (name == ShellViewModel.PinRepeatField ? LockPinRepeat : LockPinInput).Focus(), DispatcherPriority.Loaded);

    /// <summary>Ein Esc führt immer einen Schritt zurück; die Reihenfolge kennt das ViewModel.</summary>
    private void OnKey(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && _lock is { } current)
        {
            e.Handled = true;
            current.BackCommand.Execute(null);
        }
    }

    /// <summary>Eine Ziffer auf dem Sperrbild ist die erste der PIN; weitere hängen sich an.</summary>
    private void OnText(object? sender, TextInputEventArgs e)
    {
        if (_lock is { Stage: LockStage.Cover } current && e.Text is { Length: 1 } digit && char.IsAsciiDigit(digit[0]))
        {
            e.Handled = true;
            current.ShowPinCommand.Execute(digit);
            UpdateLayout();
            LockPin.ContinueTyping();
        }
    }
}
