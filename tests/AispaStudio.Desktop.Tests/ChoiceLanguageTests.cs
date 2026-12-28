using System.ComponentModel;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Threading;

namespace AispaStudio.Desktop.Tests;

/// <summary>Gespeicherte Auswahllisten folgen dem Sprachwechsel, die Wahl in der ComboBox bleibt (T-208, ADR 0112).</summary>
public sealed class ChoiceLanguageTests
{
    private static readonly TimeZoneInfo Vienna = TimeZoneInfo.FindSystemTimeZoneById("Europe/Vienna");

    [Fact]
    public Task Auswahllisten_wechseln_die_Sprache_und_die_ComboBox_behaelt_die_Wahl() => ViewTests.Session.Dispatch(() =>
    {
        var translator = new I18NextTranslator();
        var api = new StubApi().Client();
        var appointment = new AppointmentViewModel(api, TestData.Appointment(10, TestData.Anna), "Anna", "Raum Zeder", Vienna, true, true,
            _ => Task.CompletedTask, () => { }, translator: translator);
        var customers = new CustomersViewModel(api, TimeProvider.System, translator: translator);
        var analysis = new ManagementAnalysisViewModel(api, TimeProvider.System, translator);
        var devices = new DevicesViewModel(api, new MemorySettingsStore(), translator: translator);
        var wish = new WaitlistRow(new WaitlistStaffEntry(Guid.NewGuid(), Guid.NewGuid(), "Eva Muster", Guid.NewGuid(), "Massage",
                TestData.Monday, TestData.Monday, DayPart.Any, WaitlistStatus.Waiting, TestData.At(9), 0, null),
            new WaitlistActions(_ => Task.CompletedTask, _ => Task.CompletedTask, null, (_, _) => Task.CompletedTask), translator);

        var contact = new CustomerContactFormViewModel(api, SpaSample.Customers[0], [FiscalCountry.AT], _ => Task.CompletedTask, () => { }, translator);
        var free = new FreeTimeViewModel(api, TestData.Resources, TestData.Monday, Vienna, TestData.At(9), _ => Task.CompletedTask, () => { }, translator: translator);
        var group = new GroupBookingViewModel(api, TestData.Resources, TestData.Monday, Vienna, (_, _) => Task.CompletedTask, () => { }, translator: translator);
        var entry = group.Steps[0].Entries[0];

        // Je Liste ein Eintrag, der nicht die Vorgabe ist; beim Grund der dritte, weil er wie der zweite wirkt.
        ComboBox[] boxes =
        [
            Box(appointment, nameof(appointment.ConsentLanguages), nameof(appointment.ConsentMailLanguage), 2),
            Box(appointment, nameof(appointment.ConsentLanguages), nameof(appointment.AnamnesisLanguage), 1),
            Box(appointment, nameof(appointment.Intervals), nameof(appointment.SeriesInterval), 5),
            Box(customers, nameof(customers.DiscountScopes), nameof(customers.DiscountScope), 2),
            Box(customers, nameof(customers.Salutations), nameof(customers.NewSalutation), 1),
            Box(analysis, nameof(analysis.FocusChoices), nameof(analysis.SelectedFocus), 3),
            Box(devices, nameof(devices.Protocols), nameof(devices.NewTerminalProtocol), 1),
            Box(devices, nameof(devices.AutoLockChoices), nameof(devices.AutoLock), 3),
            Box(wish, nameof(wish.Reasons), nameof(wish.Reason), 2),
            Box(contact, nameof(contact.Salutations), nameof(contact.Salutation), 2),
            Box(free, nameof(free.People), nameof(free.Person), 0),
            Box(free, nameof(free.Genders), nameof(free.Gender), 2),
            Box(free, nameof(free.Parts), nameof(free.Part), 3),
            Box(entry, nameof(entry.Choices), nameof(entry.Choice), 0),
        ];
        var panel = new StackPanel();
        panel.Children.AddRange(boxes);
        var window = new Window { Content = panel };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        // Auch während des Tauschs darf keine Wahl leer sein: Texte wie der Hinweis zur Serie lesen sie.
        var emptied = new List<string>();
        foreach (var (source, selected) in boxes.Select(b => ((INotifyPropertyChanged)b.DataContext!, (string)b.Tag!)))
        {
            source.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == selected && source.GetType().GetProperty(selected)!.GetValue(source) is null)
                {
                    emptied.Add(selected);
                }
            };
        }

        int[] chosen = [.. boxes.Select(b => b.SelectedIndex)];
        object?[] before = [.. boxes.Select(b => b.SelectedItem)];

        translator.ChangeLanguage(I18NextTranslator.PseudoLanguage);
        Dispatcher.UIThread.RunJobs();

        Assert.Empty(emptied);
        Assert.Equal([2, 1, 5, 2, 1, 3, 1, 3, 2, 2, 0, 2, 3, 0], chosen);
        Assert.Equal(chosen, boxes.Select(b => b.SelectedIndex));
        Assert.All(boxes.Zip(before), pair => Assert.NotEqual(pair.Second, pair.First.SelectedItem));
        Assert.Equal(
            [appointment.ConsentMailLanguage, appointment.AnamnesisLanguage, appointment.SeriesInterval, customers.DiscountScope, customers.NewSalutation,
                analysis.SelectedFocus, devices.NewTerminalProtocol, devices.AutoLock, (object?)wish.Reason, contact.Salutation, free.Person, free.Gender, free.Part, entry.Choice],
            boxes.Select(b => b.SelectedItem));
        window.Close();
    }, TestContext.Current.CancellationToken);

    [Fact]
    public void Die_Reiter_des_Fuehrungsberichts_wechseln_die_Sprache_und_behalten_die_Wahl()
    {
        var translator = new I18NextTranslator();
        var report = new ManagementReportViewModel(new StubApi().Client(), TimeProvider.System, translator) { SelectedSection = ReportArea.Revenue };
        var german = report.SectionTabs.Select(t => t.Title).ToList();
        var changed = new List<string?>();
        report.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        translator.ChangeLanguage(I18NextTranslator.PseudoLanguage);

        Assert.Contains(nameof(report.SectionTabs), changed);
        Assert.All(report.SectionTabs.Zip(german), pair => Assert.NotEqual(pair.Second, pair.First.Title));
        Assert.Equal(ReportArea.Revenue, Assert.Single(report.SectionTabs, t => t.IsSelected).Area);
    }

    [Fact]
    public Task Betriebsinfo_wechselt_Kategorien_Gruppenkoepfe_und_Suche_und_behaelt_Wahl_und_Eingaben() => ViewTests.Session.Dispatch(async () =>
    {
        var translator = new I18NextTranslator();
        var info = new BusinessInfoViewModel(ReportSample.AddBusinessInfo(new StubApi()).Client(), TestData.Owner(), translator: translator);
        await info.EnsureLoadedAsync();
        ComboBox[] boxes =
        [
            Box(info, nameof(info.CategoryFilters), nameof(info.CategoryFilter), 1),
            Box(info, nameof(info.CategoryChoices), nameof(info.Category), 2),
        ];
        var panel = new StackPanel();
        panel.Children.AddRange(boxes);
        var window = new Window { Content = panel };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        info.Designation = "Neuer Name";
        var header = Assert.Single(info.Rows).GroupHeader;
        var detail = info.Details[0].Label;
        var filter = info.CategoryFilter;

        translator.ChangeLanguage(I18NextTranslator.PseudoLanguage);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal([1, 2], boxes.Select(b => b.SelectedIndex));
        Assert.NotEqual(filter, info.CategoryFilter);
        Assert.Equal(BusinessContactCategory.Insurance, info.CategoryFilter!.Value);
        Assert.Equal(BusinessContactCategory.Supplier, info.Category!.Value);
        Assert.Same(info.Category, boxes[1].SelectedItem);
        Assert.Equal("Neuer Name", info.Designation);
        Assert.True(info.HasUnsavedChanges);
        Assert.NotEqual(header, Assert.Single(info.Rows).GroupHeader);
        Assert.NotEqual(detail, info.Details[0].Label);
        info.Query = info.CategoryFilter.Name;
        Assert.Single(info.Rows);
        window.Close();
        return true;
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task Fuehrungsbericht_wechselt_Vergleich_und_Schnellwahl_ohne_neu_zu_laden() => ViewTests.Session.Dispatch(async () =>
    {
        var translator = new I18NextTranslator();
        var today = ReportSample.Today;
        var (from, until) = (new DateOnly(2026, 9, 1), new DateOnly(2026, 9, 30));
        var september = ReportSample.ManagementRoute(from, until);
        var septemberByYear = september.Replace("compare=month", "compare=year", StringComparison.Ordinal);
        var api = ReportSample.AddReports(new StubApi())
            .On(september, ReportSample.Management())
            .On(septemberByYear, ReportSample.Management());
        var report = new ManagementReportViewModel(api.Client(), TimeProvider.System, translator);
        report.SetRange(new DateOnly(today.Year, today.Month, 1), today);
        await report.ShowAsync(StockSample.Vienna, today);
        (report.From, report.Until) = (from, until);
        ComboBox[] boxes =
        [
            Box(report, nameof(report.CompareChoices), nameof(report.SelectedComparison), 2),
            Box(report, nameof(report.QuickRanges), nameof(report.SelectedQuickRange), 5),
        ];
        var panel = new StackPanel();
        panel.Children.AddRange(boxes);
        var window = new Window { Content = panel };
        window.Show();
        // Erst zählen, wenn das Nachladen zur Wahl in den ComboBoxen beim Server angekommen ist.
        for (var i = 0; i < 200 && !api.Calls.Any(c => c.Route == septemberByYear); i++)
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        Dispatcher.UIThread.RunJobs();
        Assert.Contains(api.Calls, c => c.Route == septemberByYear);
        Assert.True(report.IsLoaded);
        var calls = api.Calls.Count;
        var comparison = report.SelectedComparison;

        translator.ChangeLanguage(I18NextTranslator.PseudoLanguage);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(calls, api.Calls.Count);
        Assert.Equal((from, until), (report.From!.Value, report.Until!.Value));
        Assert.Equal([2, 5], boxes.Select(b => b.SelectedIndex));
        Assert.NotEqual(comparison, report.SelectedComparison);
        Assert.Equal("year", report.SelectedComparison!.Key);
        Assert.Same(report.CustomRange, report.SelectedQuickRange);
        Assert.Same(report.SelectedQuickRange, boxes[1].SelectedItem);
        window.Close();
        return true;
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task Kassenassistent_wechselt_die_Laender_und_behaelt_Anbieter_und_getippte_Zugangsdaten() => ViewTests.Session.Dispatch(async () =>
    {
        var translator = new I18NextTranslator();
        var provider = new FiscalProviderDto("probe", "Anbieter für den Test", FiscalProviderKind.OnlineService, false,
            [new("key", "Zugangsschlüssel", true)], "kassa-einrichten");
        var api = new StubApi().On("GET /api/locations", new[] { SpaSample.Vienna }).On("GET /api/pos/fiscal/providers?country=CH", new[] { provider });
        var wizard = new RegisterWizardViewModel(api.Client(), TestData.Owner().Access!, SpaSample.LocationId, translator: translator);
        await wizard.LoadAsync();
        var box = Box(wizard, nameof(wizard.Countries), nameof(wizard.Country), 2);
        var window = new Window { Content = box };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        await wizard.NextCommand.ExecuteAsync(null);
        wizard.PracticeMode = true;
        wizard.PracticeConfirmed = true;
        wizard.CredentialFields[0].Value = "attrappe-schluessel";
        var chosen = wizard.Provider;
        var country = wizard.Country;
        var calls = api.Calls.Count;

        translator.ChangeLanguage(I18NextTranslator.PseudoLanguage);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(2, box.SelectedIndex);
        Assert.NotEqual(country, wizard.Country);
        Assert.Equal("CH", wizard.Country.Code);
        Assert.Same(chosen, wizard.Provider);
        Assert.Equal("attrappe-schluessel", wizard.CredentialFields[0].Value);
        Assert.True(wizard.PracticeMode && wizard.PracticeConfirmed);
        Assert.True(wizard.NextCommand.CanExecute(null));
        Assert.Equal(calls, api.Calls.Count);
        window.Close();
        return true;
    }, TestContext.Current.CancellationToken);

    private static ComboBox Box(object source, string items, string selected, int index)
    {
        var box = new ComboBox { DataContext = source, Tag = selected };
        box.Bind(ItemsControl.ItemsSourceProperty, new ReflectionBinding(items));
        box.Bind(SelectingItemsControl.SelectedItemProperty, new ReflectionBinding(selected) { Mode = BindingMode.TwoWay });
        box.SelectedIndex = index;
        return box;
    }
}
