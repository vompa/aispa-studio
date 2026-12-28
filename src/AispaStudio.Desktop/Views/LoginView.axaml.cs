using System.ComponentModel;
using AispaStudio.Desktop.ViewModels;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Views;

public partial class LoginView : UserControl
{
    private LoginViewModel? _login;

    public LoginView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            Watch(DataContext as LoginViewModel);
            FocusSignIn();
        };
        QuickSwitchSteps.AddHandler(KeyDownEvent, OnQuickSwitchKey, RoutingStrategies.Tunnel);
        // Erst mit einer Größe ist die Maske sichtbar: Beim Abmelden hält das Fenster sie verborgen, und ein verborgenes Feld nimmt keinen Fokus an.
        SizeChanged += (_, e) =>
        {
            if (e.PreviousSize == default)
            {
                FocusSetupField();
                FocusSignIn();
            }
        };
    }

    private void Watch(LoginViewModel? login)
    {
        if (_login is not null)
        {
            _login.PropertyChanged -= OnLoginPropertyChanged;
        }

        _login = login;
        if (_login is not null)
        {
            _login.PropertyChanged += OnLoginPropertyChanged;
        }
    }

    private void OnLoginPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(LoginViewModel.SetupStage) or nameof(LoginViewModel.ShowSetupForm))
        {
            FocusSetupField();
        }
        else if (e.PropertyName is nameof(LoginViewModel.ShowPasswordLogin) or nameof(LoginViewModel.ShowCodeForm) or nameof(LoginViewModel.IsQuickSwitch)
                 or nameof(LoginViewModel.Person) or nameof(LoginViewModel.IsLoadingPeople))
        {
            FocusSignIn();
        }
    }

    /// <summary>Nach dem Abmelden und beim Wechsel der Anmeldung steht der Fokus auf dem ersten Feld, am Empfangsgerät auf der ersten Person.</summary>
    private void FocusSignIn() => Dispatcher.UIThread.Post(() =>
    {
        // Wer schon in einem sichtbaren Feld tippt, bleibt dort: Module und Gerät laden erst nach dem Öffnen.
        if (_login is not { ShowSetupForm: false } login || this.GetVisualDescendants().OfType<TextBox>().Any(b => b.IsFocused && b.IsEffectivelyVisible))
        {
            return;
        }

        if (login is { IsQuickSwitch: true, ShowPasswordLogin: false, ShowRecovery: false, ChangePasswordRequired: false, ShowCodeForm: false })
        {
            if (login.IsPinStep)
            {
                PinStep.FocusPin();
            }
            else
            {
                PeoplePicker.FocusPeople(login.LastPerson);
            }

            return;
        }

        Control? target = login.ShowPasswordLogin ? UserNameBox
            : login.ShowRecovery ? RecoveryUserNameBox
            : login.ChangePasswordRequired ? ChangePasswordBox
            : login.ShowCodeForm ? CodeBox
            : null;
        target?.Focus();
    }, DispatcherPriority.Background);

    /// <summary>Esc in der PIN-Abfrage leert erst das Feld und führt dann zurück zu den Personen.</summary>
    private void OnQuickSwitchKey(object? sender, KeyEventArgs e)
    {
        if (e is { Key: Key.Escape, KeyModifiers: KeyModifiers.None } && _login is { IsPinStep: true } login)
        {
            e.Handled = true;
            login.StepBackCommand.Execute(null);
        }
    }

    /// <summary>Beim Schrittwechsel von „Spa einrichten“ geht der Fokus auf das erste Feld des Schritts.</summary>
    private void FocusSetupField()
    {
        if (_login is not { ShowSetupForm: true })
        {
            return;
        }

        var field = _login.SetupStage switch
        {
            SetupStep.Spa => SetupSpaNameBox,
            SetupStep.Location => SetupLocationBox,
            _ => SetupOwnerBox,
        };
        Dispatcher.UIThread.Post(() => field.Focus(), DispatcherPriority.Background);
    }
}
