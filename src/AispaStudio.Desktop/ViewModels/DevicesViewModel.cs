using System.Collections.ObjectModel;
using System.Text;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Auswahl „kein Terminal“ oder ein Kartenterminal im Netz.</summary>
public sealed record TerminalChoice(string Title, PaymentTerminalDto? Terminal);

/// <summary>Protokoll eines neuen Terminals, wie es der Zahlungsdienstleister eingerichtet hat.</summary>
public sealed record ProtocolChoice(string Title, TerminalProtocol Protocol);

/// <summary>Wartezeit bis zur automatischen Sperre; 0 Minuten heißt aus.</summary>
public sealed record AutoLockChoice(string Title, int Minutes);

/// <summary>
/// Geräte an diesem Empfangs-PC: Bondrucker im Netz und das Kartenterminal, das dieser PC ansteuert.
/// Gespeichert wird je Arbeitsplatz (einstellungen.json), nicht je Person.
/// </summary>
public partial class DevicesViewModel(
    IWorkstationApi api,
    ISettingsStore settings,
    Func<string, IReceiptPrinter>? printer = null,
    Func<PaymentTerminalDto, ICardTerminalDriver>? driver = null,
    ITranslator? translator = null) : LocalizedViewModel(translator, nameof(SharedDeviceText)), IAsyncDisposable, ITakesNewLocation
{
    private readonly Func<string, IReceiptPrinter>? _printer = printer;
    private readonly Func<PaymentTerminalDto, ICardTerminalDriver>? _driver = driver;
    private Task? _initialization;

    public ObservableCollection<TerminalChoice> Terminals { get; } = [];

    // ---------- Empfangsgerät (Schnellwechsel per PIN, ADR 0042) ----------

    /// <summary>Nur mit Recht „Zugänge verwalten“ (Inhaber, Standortleitung) lässt sich dieser PC als Empfangsgerät anmelden.</summary>
    public bool CanManageDevice { get; init; }

    /// <summary>Nach Anmelden oder Abmelden des Empfangsgeräts: Leerlauf-Abmeldung und „Person wechseln“ nachziehen.</summary>
    public Action<SharedDeviceDto?>? DeviceChanged { get; init; }

    public ObservableCollection<LocationDto> Locations { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSharedDevice), nameof(SharedDeviceText))]
    public partial SharedDeviceDto? SharedDevice { get; set; }

    public bool IsSharedDevice => SharedDevice is not null;

    public string SharedDeviceText => SharedDevice is { } d
        ? T(TextKeys.Keys.Devices.View.SharedDeviceText, new { name = d.Name, locationName = d.LocationName, idleMinutes = d.IdleMinutes })
        : "";

    /// <summary>Namen der Felder (<c>x:Name</c>) für <see cref="FocusRequested"/>: das erste ungültige Feld bekommt nach dem Klick den Fokus (masken.md, R8).</summary>
    public const string DeviceNameField = "DeviceNameBox";

    public const string DeviceLocationField = "DeviceLocationBox";

    public const string NewTerminalNameField = "NewTerminalName";

    public const string NewTerminalLocationField = "NewTerminalLocationBox";

    public const string NewTerminalAddressField = "NewTerminalAddress";

    public const string DisplayCodeField = "DisplayCode";

    public const string DisplayNameField = "DisplayNameBox";

    public const string DisplayLocationField = "DisplayLocationBox";

    /// <summary>Die Ansicht setzt den Fokus in das Feld dieses Namens.</summary>
    public event Action<string>? FocusRequested;

    [ObservableProperty]
    public partial string DeviceName { get; set; } = "Empfang";

    [ObservableProperty]
    public partial LocationDto? DeviceLocation { get; set; }

    /// <summary>Fehler an den Feldern des Empfangsgeräts; jeder verschwindet mit der nächsten Eingabe im Feld.</summary>
    [ObservableProperty]
    public partial string? DeviceNameError { get; private set; }

    [ObservableProperty]
    public partial string? DeviceLocationError { get; private set; }

    partial void OnDeviceNameChanged(string value) => DeviceNameError = null;

    partial void OnDeviceLocationChanged(LocationDto? value) => DeviceLocationError = null;

    public IReadOnlyList<int> IdleChoices { get; } = [2, 5, 10, 15, 30, 60];

    [ObservableProperty]
    public partial int DeviceIdleMinutes { get; set; } = SharedDeviceInput.DefaultIdleMinutes;

    [ObservableProperty]
    public partial string? DeviceError { get; private set; }

    private bool CanRegisterDevice => CanManageDevice;

    [RelayCommand(CanExecute = nameof(CanRegisterDevice))]
    private async Task RegisterDeviceAsync()
    {
        DeviceNameError = DeviceName.Trim().Length == 0 ? T(TextKeys.Keys.Devices.View.DeviceNameError) : null;
        DeviceLocationError = DeviceLocation is null ? T(TextKeys.Keys.Devices.View.DeviceLocationError) : null;
        if (DeviceNameError is not null || DeviceLocationError is not null)
        {
            FocusRequested?.Invoke(DeviceNameError is not null ? DeviceNameField : DeviceLocationField);
            return;
        }

        await ChangeDeviceAsync(() => api.RegisterDeviceAsync(new SharedDeviceInput(DeviceName.Trim(), DeviceLocation!.Id, DeviceIdleMinutes)))
            .ConfigureAwait(true);
    }

    [RelayCommand]
    private Task RevokeDeviceAsync() => ChangeDeviceAsync(() => api.RevokeDeviceAsync());

    private async Task ChangeDeviceAsync<TResult>(Func<Task<ApiResult<TResult>>> change)
    {
        DeviceError = null;
        try
        {
            var result = await change().ConfigureAwait(true);
            DeviceError = result.Error;
            if (result.Ok && api.DeviceAccess is { IsConfirmed: true } confirmed)
            {
                SharedDevice = confirmed.Device;
                DeviceChanged?.Invoke(confirmed.Device);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or AggregateException)
        {
            DeviceError = T(TextKeys.Keys.Devices.View.DeviceError);
        }
    }

    // ---------- Automatische Sperre dieses PCs (T-477) ----------

    /// <summary>Nach dem Speichern: Die neue Wartezeit gilt ohne Neustart.</summary>
    public Action<int>? AutoLockChanged { get; init; }

    private static readonly int[] AutoLockMinutes = [0, 2, 5, 10, 15, 30];

    private IReadOnlyList<AutoLockChoice>? _autoLockChoices;

    public IReadOnlyList<AutoLockChoice> AutoLockChoices => CachedChoices(ref _autoLockChoices, _ =>
        [.. AutoLockMinutes.Select(minutes => new AutoLockChoice(
            minutes == 0 ? T(TextKeys.Keys.Devices.AutoLock.Off) : T(TextKeys.Keys.Devices.AutoLock.Minutes, new { count = minutes }), minutes))]);

    /// <summary>Wie <see cref="NewTerminalProtocol"/>: leer ist die Wahl nur vor dem Laden.</summary>
    public AutoLockChoice? AutoLock
    {
        get;
        set
        {
            if (value is not null && SetProperty(ref field, value))
            {
                SaveAutoLockCommand.NotifyCanExecuteChanged();
            }
        }
    }

    /// <summary>Gespeicherte Wartezeit; null bis zum Laden.</summary>
    private int? _savedAutoLock;

    private bool HasAutoLockChanges => _savedAutoLock is not null && AutoLock is { } choice && choice.Minutes != _savedAutoLock;

    /// <summary>Bestätigung von „Speichern“ im Abschnitt Sperre.</summary>
    [ObservableProperty]
    public partial string? AutoLockSavedText { get; private set; }

    /// <summary>„Speichern“ im Abschnitt Sperre: nur die Wartezeit, sie gilt sofort.</summary>
    [RelayCommand(CanExecute = nameof(HasAutoLockChanges))]
    private void SaveAutoLock()
    {
        var minutes = AutoLock!.Minutes;
        settings.Save(settings.Load() with { AutoLockMinutes = minutes });
        _savedAutoLock = minutes;
        SaveAutoLockCommand.NotifyCanExecuteChanged();
        AutoLockChanged?.Invoke(minutes);
        AutoLockSavedText = T(TextKeys.Keys.Devices.View.SavedText);
    }

    // ---------- Kartenterminal anlegen (Recht „Standort verwalten“) ----------

    public bool CanManageTerminals { get; init; }

    /// <summary>Das Webmodul Dashboard ist eingeschaltet (ADR 0041, Slice 105); sonst gibt es keine Anzeigen zu koppeln.</summary>
    public bool DashboardOn { get; init; } = true;

    public bool CanManageDisplays => CanManageTerminals && DashboardOn;

    private IReadOnlyList<ProtocolChoice>? _protocols;

    public IReadOnlyList<ProtocolChoice> Protocols => CachedChoices(ref _protocols, _ =>
    [
        new(T(TextKeys.Keys.Devices.Terminal.ProtocolZvt), TerminalProtocol.Zvt),
        new(T(TextKeys.Keys.Devices.Terminal.ProtocolOpi), TerminalProtocol.Opi),
    ]);

    protected override void RenewChoiceLists()
    {
        var protocol = NewTerminalProtocol is { } chosen ? PositionOf(_protocols, chosen, -1) : -1;
        _protocols = null;
        OnPropertyChanged(nameof(Protocols));
        if (protocol >= 0)
        {
            NewTerminalProtocol = Protocols[protocol];
        }

        var autoLock = AutoLock?.Minutes;
        _autoLockChoices = null;
        OnPropertyChanged(nameof(AutoLockChoices));
        AutoLock = AutoLockChoices.FirstOrDefault(c => c.Minutes == autoLock);
    }

    [ObservableProperty]
    public partial string NewTerminalName { get; set; } = "Empfang";

    [ObservableProperty]
    public partial LocationDto? NewTerminalLocation { get; set; }

    /// <summary>Wie <c>SetChoice</c>: das <c>null</c> der ComboBox beim Tausch der Liste bleibt ohne Wirkung; leer ist die Wahl nur vor dem ersten Laden.</summary>
    public ProtocolChoice? NewTerminalProtocol
    {
        get;
        set
        {
            if (value is not null)
            {
                SetProperty(ref field, value);
            }
        }
    }

    [ObservableProperty]
    public partial string NewTerminalAddress { get; set; } = "";

    /// <summary>Fehler an den Feldern des neuen Terminals; jeder verschwindet mit der nächsten Eingabe im Feld.</summary>
    [ObservableProperty]
    public partial string? NewTerminalNameError { get; private set; }

    [ObservableProperty]
    public partial string? NewTerminalLocationError { get; private set; }

    [ObservableProperty]
    public partial string? NewTerminalAddressError { get; private set; }

    partial void OnNewTerminalNameChanged(string value) => NewTerminalNameError = null;

    partial void OnNewTerminalLocationChanged(LocationDto? value) => NewTerminalLocationError = null;

    partial void OnNewTerminalAddressChanged(string value) => NewTerminalAddressError = null;

    [ObservableProperty]
    public partial string? TerminalText { get; private set; }

    private bool CanAddTerminal => CanManageTerminals;

    /// <summary>Terminal im Netz am Server anlegen und hier auswählen; angesteuert wird es nach „Speichern“ von diesem PC.</summary>
    [RelayCommand(CanExecute = nameof(CanAddTerminal))]
    private async Task AddTerminalAsync()
    {
        NewTerminalNameError = NewTerminalName.Trim().Length == 0 ? T(TextKeys.Keys.Devices.View.NewTerminalNameError) : null;
        NewTerminalLocationError = NewTerminalLocation is null ? T(TextKeys.Keys.Devices.View.NewTerminalLocationError) : null;
        NewTerminalAddressError = NewTerminalAddress.Trim().Length == 0 ? T(TextKeys.Keys.Devices.View.NewTerminalAddressError) : null;
        if (NewTerminalNameError is not null || NewTerminalLocationError is not null || NewTerminalAddressError is not null)
        {
            FocusRequested?.Invoke(NewTerminalNameError is not null ? NewTerminalNameField
                : NewTerminalLocationError is not null ? NewTerminalLocationField : NewTerminalAddressField);
            return;
        }

        var location = NewTerminalLocation!;
        var result = await api.PostAsync<PaymentTerminalDto>("api/pos/terminals", new PaymentTerminalInput(location.Id, NewTerminalName.Trim(),
            TerminalProvider.Local, NewTerminalAddress.Trim(), NewTerminalProtocol?.Protocol ?? TerminalProtocol.Zvt)).ConfigureAwait(true);
        if (result.Value is not { } terminal)
        {
            TerminalText = result.Error;
            return;
        }

        var choice = Choice(terminal, location);
        Terminals.Add(choice);
        Terminal = choice;
        NewTerminalAddress = "";
        TerminalText = T(TextKeys.Keys.Devices.View.TerminalText, new { name = terminal.Name });
    }

    private bool CanRemoveTerminal => CanManageTerminals && Terminal?.Terminal is not null;

    /// <summary>„Gewähltes Terminal entfernen“ fragt nach (Rückfragedialog, Design-Brief 5.27).</summary>
    [RelayCommand(CanExecute = nameof(CanRemoveTerminal))]
    private async Task AskRemoveTerminalAsync()
    {
        if (Terminal is not { Terminal: { } terminal })
        {
            return;
        }

        var answer = await AskAsync(new ConfirmRequest(T(TextKeys.Keys.Devices.View.Text),
            T(TextKeys.Keys.Devices.View.Text2, new { name = terminal.Name }), T(TextKeys.Keys.Common.Action.Remove))).ConfigureAwait(true);
        if (answer.IsConfirmed)
        {
            await RemoveTerminalAsync().ConfigureAwait(true);
        }
    }

    /// <summary>Gewähltes Terminal stilllegen; es steht danach an keinem PC und in keiner Kassa mehr zur Wahl.</summary>
    [RelayCommand(CanExecute = nameof(CanRemoveTerminal))]
    private async Task RemoveTerminalAsync()
    {
        if (Terminal is not { Terminal: { } terminal } choice)
        {
            return;
        }

        var result = await api.DeleteAsync<object>($"api/pos/terminals/{terminal.Id}").ConfigureAwait(true);
        if (!result.Ok)
        {
            TerminalText = result.Error;
            return;
        }

        Terminal = Terminals[0];
        Terminals.Remove(choice);
        TerminalText = T(TextKeys.Keys.Devices.View.TerminalRemoved, new { name = terminal.Name });
        await SaveTerminalAsync().ConfigureAwait(true);
    }

    partial void OnTerminalChanged(TerminalChoice? value)
    {
        RemoveTerminalCommand.NotifyCanExecuteChanged();
        AskRemoveTerminalCommand.NotifyCanExecuteChanged();
    }

    // ---------- Anzeigen im Pausenraum (Recht „Standort verwalten“, Slice 104) ----------

    /// <summary>Gekoppelte Anzeigen aller Standorte; die Anzeige selbst zeigt einen Code, den die Leitung hier eintippt.</summary>
    public ObservableCollection<DisplayDeviceDto> Displays { get; } = [];

    public bool HasDisplays => Displays.Count > 0;

    [ObservableProperty]
    public partial string DisplayCode { get; set; } = "";

    [ObservableProperty]
    public partial string DisplayName { get; set; } = "Pausenraum";

    [ObservableProperty]
    public partial LocationDto? DisplayLocation { get; set; }

    /// <summary>Fehler an den Feldern der Kopplung; jeder verschwindet mit der nächsten Eingabe im Feld.</summary>
    [ObservableProperty]
    public partial string? DisplayCodeError { get; private set; }

    [ObservableProperty]
    public partial string? DisplayNameError { get; private set; }

    [ObservableProperty]
    public partial string? DisplayLocationError { get; private set; }

    partial void OnDisplayCodeChanged(string value) => DisplayCodeError = null;

    partial void OnDisplayNameChanged(string value) => DisplayNameError = null;

    partial void OnDisplayLocationChanged(LocationDto? value) => DisplayLocationError = null;

    [ObservableProperty]
    public partial string? DisplayError { get; private set; }

    [ObservableProperty]
    public partial string? DisplayText { get; private set; }

    private bool CanPairDisplay => CanManageDisplays;

    [RelayCommand(CanExecute = nameof(CanPairDisplay))]
    private async Task PairDisplayAsync()
    {
        DisplayCodeError = DisplayCode.Trim().Length == 0 ? T(TextKeys.Keys.Devices.View.DisplayCodeError) : null;
        DisplayNameError = DisplayName.Trim().Length == 0 ? T(TextKeys.Keys.Devices.View.DisplayNameError) : null;
        DisplayLocationError = DisplayLocation is null ? T(TextKeys.Keys.Devices.View.DisplayLocationError) : null;
        if (DisplayCodeError is not null || DisplayNameError is not null || DisplayLocationError is not null)
        {
            FocusRequested?.Invoke(DisplayCodeError is not null ? DisplayCodeField : DisplayNameError is not null ? DisplayNameField : DisplayLocationField);
            return;
        }

        var result = await api.PostAsync<DisplayDeviceDto>("api/displays",
            new DisplayPairInput(DisplayCode.Trim(), DisplayName.Trim(), DisplayLocation!.Id)).ConfigureAwait(true);
        DisplayError = result.Error;
        if (result.Value is not { } display)
        {
            return;
        }

        Displays.Add(display);
        OnPropertyChanged(nameof(HasDisplays));
        DisplayCode = "";
        DisplayText = T(TextKeys.Keys.Devices.View.DisplayText, new { name = display.Name });
    }

    /// <summary>„Kopplung aufheben“ fragt nach; die Anzeige meldet sich danach bei ihrer nächsten Anfrage ab.</summary>
    [RelayCommand]
    private async Task AskRevokeDisplayAsync(DisplayDeviceDto display)
    {
        var answer = await AskAsync(new ConfirmRequest(T(TextKeys.Keys.Devices.View.Text3),
            T(TextKeys.Keys.Devices.View.Text4, new { name = display.Name }), T(TextKeys.Keys.Devices.View.Text5))).ConfigureAwait(true);
        if (!answer.IsConfirmed)
        {
            return;
        }

        var result = await api.DeleteAsync<object>($"api/displays/{display.Id}").ConfigureAwait(true);
        DisplayError = result.Error;
        if (result.Ok)
        {
            Displays.Remove(display);
            OnPropertyChanged(nameof(HasDisplays));
            DisplayText = T(TextKeys.Keys.Devices.View.DisplayText2, new { name = display.Name });
        }
    }

    private static TerminalChoice Choice(PaymentTerminalDto terminal, LocationDto location) =>
        new($"{terminal.Name} · {location.Name} · {CardTerminalDrivers.ProtocolName(terminal.Protocol)} {terminal.Address}", terminal);

    public IReadOnlyList<int> Widths { get; } = [42, 48, 32];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SavePrinterCommand))]
    public partial string PrinterAddress { get; set; } = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SavePrinterCommand))]
    public partial int PrinterWidth { get; set; } = 42;

    /// <summary>Wie dieser PC den Drucker anspricht (T-210, ADR 0114); der Probedruck nimmt schon die noch nicht gespeicherte Wahl.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PrinterConnectionIndex))]
    [NotifyCanExecuteChangedFor(nameof(SavePrinterCommand))]
    public partial ReceiptPrinterConnection PrinterConnection { get; set; }

    /// <summary>Für die Auswahl „Anschluss“: 0 = Netzwerk (Port 9100), 1 = Epson ePOS (HTTPS), in der Reihenfolge der Einträge.</summary>
    public int PrinterConnectionIndex
    {
        get => (int)PrinterConnection;
        set => PrinterConnection = value == 1 ? ReceiptPrinterConnection.EposHttps : ReceiptPrinterConnection.Raw;
    }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SavePrinterCommand))]
    public partial bool PrintAutomatically { get; set; } = true;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveTerminalCommand))]
    public partial TerminalChoice? Terminal { get; set; }

    /// <summary>Die Werte des Druckers, so wie „Speichern“ sie schreibt; Vergleich mit dem gespeicherten Stand.</summary>
    private sealed record PrinterValues(string? Address, int Width, ReceiptPrinterConnection Connection, bool PrintAutomatically);

    /// <summary>Gespeicherter Stand des Druckers; null bis zum Laden.</summary>
    private PrinterValues? _savedPrinter;

    /// <summary>Gespeicherte Wahl des Terminals, so wie sie nach dem Laden angezeigt wird.</summary>
    private Guid? _savedTerminalId;

    private bool HasPrinterChanges => _savedPrinter is not null && EnteredPrinter() != _savedPrinter;

    private bool HasTerminalChanges => Terminal?.Terminal?.Id != _savedTerminalId;

    private PrinterValues EnteredPrinter()
    {
        var address = PrinterAddress.Trim();
        return new(address.Length == 0 ? null : address, PrinterWidth, PrinterConnection, PrintAutomatically);
    }

    [ObservableProperty]
    public partial string? PrinterText { get; private set; }

    /// <summary>Der Drucker des letzten Probedrucks, dessen Zertifikat nicht zum gemerkten passt (T-222); <c>null</c> = nichts zu bestätigen.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanTrustPrinter))]
    private partial RejectedPrinter? Rejected { get; set; }

    /// <summary>„Diesem Drucker vertrauen“ steht nur nach einer Abweichung da und nur für die Leitung.</summary>
    public bool CanTrustPrinter => Rejected is not null && CanManageDevice;

    private sealed record RejectedPrinter(string Address, string Certificate);

    partial void OnPrinterAddressChanged(string value) => Rejected = null;

    /// <summary>Bestätigung von „Speichern“ im Abschnitt Bondrucker.</summary>
    [ObservableProperty]
    public partial string? PrinterSavedText { get; private set; }

    /// <summary>Bestätigung von „Speichern“ im Abschnitt Kartenterminal.</summary>
    [ObservableProperty]
    public partial string? TerminalSavedText { get; private set; }

    /// <summary>Läuft, wenn dieser PC ein Terminal ansteuert.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAgent))]
    public partial TerminalAgent? Agent { get; private set; }

    public bool HasAgent => Agent is not null;

    /// <summary>Einstellungen laden und, falls hier ein Terminal gewählt ist, die Ansteuerung starten.</summary>
    public Task InitializeAsync() => InitializeForSessionAsync(default);

    public void AddLocation(LocationDto location)
    {
        if (Locations.Count > 0 && Locations.All(l => l.Id != location.Id))
        {
            Locations.Add(location);
        }
    }

    internal Task InitializeForSessionAsync(CancellationToken ct) => _initialization ??= LoadAsync(ct);

    private async Task LoadAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var current = settings.Load();
        PrinterAddress = current.PrinterAddress ?? "";
        PrinterWidth = current.PrinterWidth;
        PrinterConnection = current.PrinterConnection;
        PrintAutomatically = current.PrintAutomatically;
        _savedPrinter = EnteredPrinter();
        SavePrinterCommand.NotifyCanExecuteChanged();
        _savedAutoLock = current.AutoLockMinutes;
        AutoLock = AutoLockChoices.FirstOrDefault(c => c.Minutes == current.AutoLockMinutes);

        Terminals.Clear();
        Terminals.Add(new TerminalChoice(T(TextKeys.Keys.Devices.View.TerminalChoiceTitle), null));
        var locations = await api.GetAsync<List<LocationDto>>("api/locations", ct).ConfigureAwait(true);
        ct.ThrowIfCancellationRequested();
        Locations.Clear();
        foreach (var location in locations.Value ?? [])
        {
            Locations.Add(location);
        }

        DeviceLocation ??= Locations.FirstOrDefault(l => l.Id == SharedDevice?.LocationId) ?? Locations.FirstOrDefault();
        NewTerminalLocation ??= DeviceLocation;
        NewTerminalProtocol ??= Protocols[0];
        DisplayLocation ??= DeviceLocation;
        await LoadDisplaysAsync(ct).ConfigureAwait(true);
        foreach (var location in locations.Value ?? [])
        {
            ct.ThrowIfCancellationRequested();
            var terminals = await api.GetAsync<List<PaymentTerminalDto>>($"api/pos/terminals?locationId={location.Id}", ct).ConfigureAwait(true);
            ct.ThrowIfCancellationRequested();
            foreach (var terminal in (terminals.Value ?? []).Where(t => t.Provider == TerminalProvider.Local))
            {
                Terminals.Add(Choice(terminal, location));
            }
        }

        ct.ThrowIfCancellationRequested();
        Terminal = Terminals.FirstOrDefault(t => t.Terminal?.Id == current.TerminalId) ?? Terminals[0];
        _savedTerminalId = Terminal.Terminal?.Id;
        SaveTerminalCommand.NotifyCanExecuteChanged();
        await RestartAgentAsync(Terminal.Terminal, ct).ConfigureAwait(true);
    }

    private async Task LoadDisplaysAsync(CancellationToken ct)
    {
        Displays.Clear();
        if (!CanManageDisplays)
        {
            return;
        }

        foreach (var location in Locations)
        {
            ct.ThrowIfCancellationRequested();
            var displays = await api.GetAsync<List<DisplayDeviceDto>>($"api/locations/{location.Id}/displays", ct).ConfigureAwait(true);
            ct.ThrowIfCancellationRequested();
            foreach (var display in displays.Value ?? [])
            {
                Displays.Add(display);
            }
        }

        OnPropertyChanged(nameof(HasDisplays));
    }

    /// <summary>„Speichern“ im Abschnitt Bondrucker: nur die Werte des Druckers, die Wahl des Terminals bleibt.</summary>
    [RelayCommand(CanExecute = nameof(HasPrinterChanges))]
    private void SavePrinter()
    {
        var entered = EnteredPrinter();
        settings.Save(settings.Load() with
        {
            PrinterAddress = entered.Address,
            PrinterWidth = entered.Width,
            PrinterConnection = entered.Connection,
            PrintAutomatically = entered.PrintAutomatically,
        });
        _savedPrinter = entered;
        SavePrinterCommand.NotifyCanExecuteChanged();
        PrinterSavedText = T(TextKeys.Keys.Devices.View.SavedText);
    }

    /// <summary>„Speichern“ im Abschnitt Kartenterminal: nur die Wahl des Terminals, danach startet die Ansteuerung neu.</summary>
    [RelayCommand(CanExecute = nameof(HasTerminalChanges))]
    private async Task SaveTerminalAsync()
    {
        settings.Save(settings.Load() with { TerminalId = Terminal?.Terminal?.Id });
        _savedTerminalId = Terminal?.Terminal?.Id;
        SaveTerminalCommand.NotifyCanExecuteChanged();
        await RestartAgentAsync(Terminal?.Terminal).ConfigureAwait(true);
        TerminalSavedText = T(TextKeys.Keys.Devices.View.SavedText);
    }

    /// <summary>Kurzer Probedruck direkt an den Drucker, ohne Beleg und ohne Server.</summary>
    [RelayCommand]
    private async Task TestPrintAsync()
    {
        var address = PrinterAddress.Trim();
        if (address.Length == 0)
        {
            PrinterText = T(TextKeys.Keys.Devices.View.PrinterText);
            return;
        }

        Rejected = null;
        PrinterText = T(TextKeys.Keys.Common.State.Printing);
        var logo = await ReceiptLogo.FetchAsync(api, SharedDevice?.LocationId, PrinterWidth).ConfigureAwait(true);
        var printer = _printer?.Invoke(address) ?? ReceiptPrinters.Create(address, PrinterConnection, Translator, settings);
        PrinterText = await AppLog.Current.WatchPrintAsync("Bondrucker", printer.PrintAsync(TestPage(Translator, logo), CancellationToken.None))
            .ConfigureAwait(true) ?? T(TextKeys.Keys.Devices.View.PrinterText2);
        Rejected = printer.RejectedCertificate is { } certificate && PrinterAddress.Trim() == address ? new RejectedPrinter(address, certificate) : null;
    }

    /// <summary>Nach einem Tausch oder Zurücksetzen: genau das beim Probedruck gesehene Zertifikat gilt ab jetzt.</summary>
    [RelayCommand]
    private void TrustPrinter()
    {
        if (!CanTrustPrinter || Rejected is not { } rejected)
        {
            return;
        }

        if (!ReceiptPrinters.Trust(settings, rejected.Address, rejected.Certificate))
        {
            PrinterText = T(TextKeys.Keys.Devices.Printer.NotTrusted);
            return;
        }

        Rejected = null;
        PrinterText = T(TextKeys.Keys.Devices.Printer.Trusted);
    }

    private async Task RestartAgentAsync(PaymentTerminalDto? terminal, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        if (Agent is { } running)
        {
            if (running.TerminalId == terminal?.Id)
            {
                return;
            }

            Agent = null;
            await running.DisposeAsync().ConfigureAwait(true);
            ct.ThrowIfCancellationRequested();
        }

        if (terminal is not null)
        {
            var driver = _driver?.Invoke(terminal)
                ?? CardTerminalDrivers.Create(terminal, Locations.FirstOrDefault(l => l.Id == terminal.LocationId)?.Currency ?? "EUR");
            ct.ThrowIfCancellationRequested();
            var agent = new TerminalAgent(api, terminal.Id, driver, translator: Translator);
            agent.Start();
            Agent = agent;
        }
    }

    /// <summary>ESC/POS: Initialisieren, ggf. der Logo-Block der API, zentriert, Text, Vorschub und Schnitt.</summary>
    internal static byte[] TestPage(ITranslator translator, byte[] logo)
    {
        List<byte> bytes = [0x1B, 0x40];
        bytes.AddRange(logo);
        bytes.AddRange([0x1B, 0x61, 0x01]);
        bytes.AddRange(Encoding.Latin1.GetBytes("AISPA Studio\n" + translator.Translate(TextKeys.Keys.Devices.Printer.TestPrint) + "\n" + DateTime.Now.ToString("dd.MM.yyyy HH:mm", System.Globalization.CultureInfo.InvariantCulture) + "\n\n\n\n"));
        bytes.AddRange([0x1D, 0x56, 0x42, 0x00]);
        return [.. bytes];
    }

    public async ValueTask DisposeAsync()
    {
        if (Agent is { } agent)
        {
            Agent = null;
            await agent.DisposeAsync().ConfigureAwait(true);
        }

        GC.SuppressFinalize(this);
    }
}
