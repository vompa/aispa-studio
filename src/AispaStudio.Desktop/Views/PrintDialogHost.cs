using System.ComponentModel;
using System.Runtime.InteropServices;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.ViewModels;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform;

namespace AispaStudio.Desktop.Views;

/// <summary>
/// Unsichtbares Fenster mit einem WebView2, das ein PDF lädt und den Druckdialog von Windows dafür öffnet (ADR 0101). Es liegt außerhalb des Bildschirms
/// und ohne Eintrag in der Taskleiste; der Nutzer sieht nur den Dialog. Ein Fenster für die ganze Laufzeit der App: der Dialog meldet nicht, wann er zugeht,
/// und schlösse das Fenster vorher, ginge der Dialog mit. Es schließt mit dem Hauptfenster, damit es die App nicht am Leben hält, und beim Sperren, damit der Dialog
/// nicht über dem Sperrbild steht; der nächste Druck legt dann ein neues an.
/// </summary>
internal sealed class PrintDialogHost
{
    private static readonly TimeSpan LoadTimeout = TimeSpan.FromSeconds(20);

    // Der PDF-Betrachter zeichnet nach „geladen“ noch; zu früh gedruckt wäre die Seite leer (Probe T-099: 1,5 s reichen).
    private static readonly TimeSpan RenderTime = TimeSpan.FromSeconds(1.5);

    private readonly Window _window;
    private readonly NativeWebView _browser;
    private readonly TaskCompletionSource _adapterReady = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private TaskCompletionSource<bool>? _loaded;

    public PrintDialogHost(ITranslator translator)
    {
        // Ohne die Vorgabe wählt das Paket unter Windows auch WebView1, und das bricht beim Laden mit E_ABORT ab (Probe T-099).
        _browser = new NativeWebView { AdapterPreference = [WebViewAdapterType.WebView2] };
        _browser.EnvironmentRequested += (_, e) =>
        {
            e.EnableDevTools = false;
            if (e is WindowsWebView2EnvironmentRequestedEventArgs webView2)
            {
                webView2.UserDataFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AispaStudio", "druck");
                webView2.IsInPrivateModeEnabled = true;
                webView2.Language = "de-AT";
            }
        };
        _browser.AdapterCreated += (_, _) => _adapterReady.TrySetResult();
        _browser.NavigationCompleted += (_, e) => _loaded?.TrySetResult(e.IsSuccess);
        _window = new Window
        {
            Title = translator.Translate(TextKeys.Keys.Document.Print.WindowTitle),
            Width = 300,
            Height = 200,
            ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.Manual,
            Position = new PixelPoint(-4000, -4000),
            Content = _browser,
        };
        _window.Closed += (_, _) => IsClosed = true;
        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime { MainWindow: { } main })
        {
            CloseWith(main, _window);
        }
    }

    /// <summary>Das Fenster ist zu und zeigt keinen Dialog mehr.</summary>
    public bool IsClosed { get; private set; }

    private static bool IsAppLocked =>
        Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime { MainWindow.DataContext: MainViewModel { IsLocked: true } };

    /// <summary>Schließt <paramref name="window"/> mit dem Hauptfenster und sobald sich die App sperrt.</summary>
    internal static void CloseWith(Window main, Window window)
    {
        var app = main.DataContext as MainViewModel;
        main.Closed += OnMainClosed;
        app?.PropertyChanged += OnAppChanged;
        window.Closed += (_, _) =>
        {
            main.Closed -= OnMainClosed;
            app?.PropertyChanged -= OnAppChanged;
        };

        void OnMainClosed(object? sender, EventArgs e) => window.Close();

        void OnAppChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(MainViewModel.IsLocked) && app?.IsLocked == true)
            {
                window.Close();
            }
        }
    }

    /// <summary>Lädt das PDF und öffnet den Druckdialog; false, wenn das nicht gelingt. Kehrt zurück, sobald der Dialog aufgeht, nicht wenn er schließt.</summary>
    public async Task<bool> ShowAsync(Uri pdf, CancellationToken ct)
    {
        // Das PDF kann erst nach dem Sperren angekommen sein.
        if (IsAppLocked)
        {
            return false;
        }

        try
        {
            if (!_window.IsVisible)
            {
                _window.Show();
            }

            await _adapterReady.Task.WaitAsync(LoadTimeout, ct).ConfigureAwait(true);
            if (IsClosed)
            {
                return false;
            }

            var loaded = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            _loaded = loaded;
            _browser.Navigate(pdf);
            if (!await loaded.Task.WaitAsync(LoadTimeout, ct).ConfigureAwait(true))
            {
                return false;
            }

            await Task.Delay(RenderTime, ct).ConfigureAwait(true);
            return !IsClosed && OperatingSystem.IsWindows() && WebView2PrintDialog.TryShow(_browser);
        }
        catch (TimeoutException)
        {
            return false;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
        catch (COMException)
        {
            return false;
        }
    }
}
