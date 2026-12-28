using System.Net;
using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels;
using AispaStudio.Desktop.Views;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Platform.Storage;

namespace AispaStudio.Desktop.Tests;

/// <summary>Stille Sperre (Design-Brief 5.37, T-477) am echten Fenster: Scanner, Dateidialog und Druckfenster.</summary>
public sealed partial class ViewTests
{
    private static async Task<(MainWindow Window, MainViewModel Main)> OpenWithClockAsync(StubApi stub, IdleTime time)
    {
        var main = new MainViewModel(stub.Client(), time: time, theme: new ThemeController(new MemorySettingsStore()));
        var window = new MainWindow { DataContext = main, Width = 1440, Height = 900 };
        window.Show();
        await main.StartAsync();
        await Pump();
        Assert.IsType<ShellViewModel>(main.Content);
        return (window, main);
    }

    private static async Task LockByTimeAsync(MainViewModel main, IdleTime time)
    {
        time.Now += TimeSpan.FromMinutes(5);
        await main.TickAsync();
        await Pump();
        Assert.True(main.IsLocked);
    }

    [Fact]
    public Task Sperre_nimmt_nach_dem_stillen_Sperren_zwei_Sekunden_keine_Taste_an_auch_nicht_vom_Scanner() => Session.Dispatch(async () =>
    {
        var stub = LockApi().On(VerifyPin, null, HttpStatusCode.Unauthorized);
        var time = new IdleTime { Now = SpaSample.At(11, 40) };
        var (window, main) = await OpenWithClockAsync(stub, time);
        try
        {
            await LockByTimeAsync(main, time);
            for (var scan = 0; scan < 5; scan++)
            {
                foreach (var digit in "9002975302102")
                {
                    window.KeyTextInput(digit.ToString());
                }

                Press(window, PhysicalKey.Enter);
                await Pump();

                // Zwischen den Scans vergeht Zeit: Jede verschluckte Taste beginnt die Pause neu.
                time.Now += TimeSpan.FromSeconds(1.5);
            }

            Assert.Equal((LockStage.Cover, 0), (main.Lock?.Stage, stub.Calls.Count(c => c.Route == VerifyPin)));

            // Ein Klick kommt von einem Menschen: Die PIN-Abfrage geht gleich auf und nimmt die PIN an.
            ClickCenter(window, Named<Button>(window, "LockCover"));
            await Pump(Settling);
            Assert.Equal(LockStage.Pin, main.Lock?.Stage);
            stub.On(VerifyPin, null, HttpStatusCode.NoContent);
            window.KeyTextInput("123456");
            await Pump(Settling);
            Assert.Null(main.Lock);

            await LockByTimeAsync(main, time);
            time.Now += TimeSpan.FromSeconds(2);
            Press(window, PhysicalKey.Enter);
            await Pump();
            Assert.Equal(LockStage.Pin, main.Lock?.Stage);
        }
        finally
        {
            window.Close();
        }

        return true;
    }, TestContext.Current.CancellationToken);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Sperre_und_Abmeldung_warten_solange_ein_Dateidialog_offen_ist(bool saving) => Session.Dispatch(async () =>
    {
        var stub = LockApi().OnDeviceCheck(QuickSwitchTests.Device, []).On("POST /api/auth/logout", null, HttpStatusCode.NoContent);
        var time = new IdleTime { Now = SpaSample.At(11, 40) };
        var (window, main) = await OpenWithClockAsync(stub, time);
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task<IStorageFile?> SaveDialogAsync()
        {
            await closed.Task;
            return null;
        }

        async Task<IReadOnlyList<IStorageFile>> OpenDialogAsync()
        {
            await closed.Task;
            return [];
        }

        try
        {
            WindowStorage(window) = MemoryStorageProxy.For<IStorageProvider>(member => member switch
            {
                "get_CanSave" or "get_CanOpen" => true,
                nameof(IStorageProvider.SaveFilePickerAsync) => SaveDialogAsync(),
                nameof(IStorageProvider.OpenFilePickerAsync) => OpenDialogAsync(),
                _ => throw new NotSupportedException(member),
            });
            Task dialog = saving ? new StorageFileSaver(window).SaveAsync("Beleg.pdf", "PDF", ["*.pdf"], [1])
                : new StorageFilePicker(window).PickFileAsync("Datei wählen", "PDF", ["*.pdf"], 100);
            Assert.False(dialog.IsCompleted);
            time.Now += TimeSpan.FromMinutes(5);
            await main.TickAsync();
            Assert.Null(main.Lock);
            Assert.Equal((true, false), (main.Content is ShellViewModel, main.IsIdleWarning));

            // Die Zeit beginnt mit dem Schließen neu und läuft dann wie immer.
            closed.SetResult();
            await dialog;
            time.Now += TimeSpan.FromMinutes(4);
            await main.TickAsync();
            Assert.IsType<ShellViewModel>(main.Content);
            time.Now += TimeSpan.FromMinutes(1);
            await main.TickAsync();
            Assert.IsType<LoginViewModel>(main.Content);
        }
        finally
        {
            closed.TrySetResult();
            window.Close();
        }

        return true;
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task Sperre_schliesst_das_Druckfenster() => Session.Dispatch(async () =>
    {
        var time = new IdleTime { Now = SpaSample.At(11, 40) };
        var (window, main) = await OpenWithClockAsync(LockApi(), time);
        // Steht für das Fenster mit WebView2, das es ohne Bildschirm nicht gibt.
        var print = new Window();
        try
        {
            PrintDialogHost.CloseWith(window, print);
            print.Show();
            Assert.True(print.IsVisible);
            await LockByTimeAsync(main, time);
            Assert.False(print.IsVisible);
        }
        finally
        {
            print.Close();
            window.Close();
        }

        return true;
    }, TestContext.Current.CancellationToken);
}
