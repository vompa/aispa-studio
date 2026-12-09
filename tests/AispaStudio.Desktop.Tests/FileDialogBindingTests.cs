using System.Runtime.CompilerServices;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.ViewModels;
using AispaStudio.Desktop.Views;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>
/// Datei-Dialoge und Kontaktaktionen nach einem Seitenwechsel (T-252): das ViewModel lebt länger als die Ansicht, die Windows-Adapter müssen deshalb am Fenster hängen.
/// Dazu E2: Esc schließt den Kunden-Import auch nach den Schritten, die auf den Server warten.
/// </summary>
public sealed class FileDialogBindingTests
{
    private static CustomersViewModel Customers() => new(new StubApi().Client(), TimeProvider.System);

    /// <summary>Zeigt eine Ansicht, nimmt sie weg und zeigt eine neue mit demselben ViewModel, wie beim Wechsel der Seite.</summary>
    private static void SwitchPage(Window window, Func<Control> view)
    {
        window.Content = view();
        window.Show();
        Dispatcher.UIThread.RunJobs();
        window.Content = null;
        Dispatcher.UIThread.RunJobs();
        window.Content = view();
        Dispatcher.UIThread.RunJobs();
    }

    [Fact]
    public Task Nach_einem_Seitenwechsel_erreichen_Dateiauswahl_und_Kopieren_das_Fenster() => ViewTests.Session.Dispatch(async () =>
    {
        var customers = Customers();
        var window = new Window();
        try
        {
            SwitchPage(window, () => new CustomersView { DataContext = customers });
            var asked = 0;
            WindowStorage(window) = ViewTests.MemoryStorageProxy.For<IStorageProvider>(member => member switch
            {
                "get_CanOpen" => true,
                nameof(IStorageProvider.OpenFilePickerAsync) => Opened(ref asked),
                _ => throw new NotSupportedException(member),
            });

            await customers.FilePicker!.PickFileAsync("Datei", "CSV", ["*.csv"], 10);
            await customers.ContactActions!.CopyAsync("+43 664 1234567");

            Assert.Equal(1, asked);
            Assert.Equal("+43 664 1234567", await window.Clipboard!.TryGetTextAsync());
        }
        finally
        {
            window.Close();
        }

        return true;
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task Nach_einem_Seitenwechsel_oeffnet_der_Export_den_Speicherdialog() => ViewTests.Session.Dispatch(async () =>
    {
        var export = new ExportViewModel(new StubApi().Client(), []);
        var window = new Window();
        try
        {
            SwitchPage(window, () => new ExportButton { DataContext = export });
            var asked = 0;
            WindowStorage(window) = ViewTests.MemoryStorageProxy.For<IStorageProvider>(member => member switch
            {
                "get_CanSave" => true,
                nameof(IStorageProvider.SaveFilePickerAsync) => Cancelled(ref asked),
                _ => throw new NotSupportedException(member),
            });

            await export.Files!.SaveAsync("Liste.xlsx", "Excel", ["*.xlsx"], [1]);

            Assert.Equal(1, asked);
        }
        finally
        {
            window.Close();
        }

        return true;
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task Ein_gesetzter_Ersatz_bleibt_beim_Anzeigen_erhalten() => ViewTests.Session.Dispatch(() =>
    {
        var picker = new FakeFilePicker();
        var actions = new CustomerCardCopyTests.Clipboard();
        var customers = Customers();
        customers.FilePicker = picker;
        customers.ContactActions = actions;
        var window = new Window();
        try
        {
            SwitchPage(window, () => new CustomersView { DataContext = customers });

            Assert.Same(picker, customers.FilePicker);
            Assert.Same(actions, customers.ContactActions);
        }
        finally
        {
            window.Close();
        }

        return true;
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task Esc_schliesst_den_Kunden_Import_auch_in_Schritt_3() => ViewTests.Session.Dispatch(async () =>
    {
        var api = new StubApi().On("POST /api/customers/import/preview", CustomerImportFlowTests.Preview());
        var picker = new FakeFilePicker { Picked = new PickedBytes("kunden.csv", 3, [1, 2, 3]) };
        var host = new ConfirmDialogHost();
        var window = new Window { Content = new ConfirmDialogView { DataContext = host }, Width = 900, Height = 800 };
        window.Show();
        try
        {
            var running = host.ShowAsync(answer => new CustomerImportViewModel(api.Client(), picker, () => null, answer));
            var dialog = (CustomerImportViewModel)host.Current!;
            await Until(() => window.FocusManager!.GetFocusedElement() is Button { Name: "ConfirmButton" });

            window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
            await Until(() => dialog is { Step: CustomerImportStep.Mapping, IsBusy: false });
            window.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "ConfirmButton").Focus(NavigationMethod.Tab);
            window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
            await Until(() => dialog is { Step: CustomerImportStep.Review, IsBusy: false });
            Dispatcher.UIThread.RunJobs();

            window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();

            Assert.Null(host.Current);
            Assert.Equal(ConfirmChoice.Cancelled, (await running).Choice);
        }
        finally
        {
            window.Close();
        }

        return true;
    }, TestContext.Current.CancellationToken);

    private static Task<IReadOnlyList<IStorageFile>> Opened(ref int asked)
    {
        asked++;
        return Task.FromResult<IReadOnlyList<IStorageFile>>([]);
    }

    private static Task<IStorageFile?> Cancelled(ref int asked)
    {
        asked++;
        return Task.FromResult<IStorageFile?>(null);
    }

    private static async Task Until(Func<bool> done)
    {
        for (var i = 0; i < 200; i++)
        {
            Dispatcher.UIThread.RunJobs();
            if (done())
            {
                return;
            }

            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        throw new TimeoutException("Der Zustand kam nicht.");
    }

    // Avalonia bietet am einzelnen Fenster nur einen Getter (wie in StorageFileSaverLifetimeTests).
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_storageProvider")]
    private static extern ref IStorageProvider? WindowStorage(TopLevel window);
}
