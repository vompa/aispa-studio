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
            Box(wish, nameof(wish.Reasons), nameof(wish.Reason), 2),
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
        Assert.Equal([2, 1, 5, 2, 1, 3, 1, 2], chosen);
        Assert.Equal(chosen, boxes.Select(b => b.SelectedIndex));
        Assert.All(boxes.Zip(before), pair => Assert.NotEqual(pair.Second, pair.First.SelectedItem));
        Assert.Equal(
            [appointment.ConsentMailLanguage, appointment.AnamnesisLanguage, appointment.SeriesInterval, customers.DiscountScope, customers.NewSalutation,
                analysis.SelectedFocus, devices.NewTerminalProtocol, (object?)wish.Reason],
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

    private static ComboBox Box(object source, string items, string selected, int index)
    {
        var box = new ComboBox { DataContext = source, Tag = selected };
        box.Bind(ItemsControl.ItemsSourceProperty, new ReflectionBinding(items));
        box.Bind(SelectingItemsControl.SelectedItemProperty, new ReflectionBinding(selected) { Mode = BindingMode.TwoWay });
        box.SelectedIndex = index;
        return box;
    }
}
