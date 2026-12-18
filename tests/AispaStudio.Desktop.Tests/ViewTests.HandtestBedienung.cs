using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.ViewModels;
using AispaStudio.Desktop.Views;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>Bedienfehler aus dem Handtest zu T-155 (P11a), nachgestellt mit der echten Ansicht.</summary>
public sealed partial class ViewTests
{
    [Fact]
    public Task Verschieben_auf_einen_vergangenen_Tag_zeigt_den_Grund_am_gesperrten_Knopf_und_die_Felder_bleiben_im_Panel() => Render("hell", "p11a-verschieben", async (window, main) =>
    {
        var calendar = await SignedInCalendar(main);
        calendar.OpenAppointment(SpaSample.Selected);
        var panel = calendar.Selected!;
        panel.AskMoveToDayCommand.Execute(null);
        await Pump();

        var side = SidePanelOf(window);
        var move = side.GetVisualDescendants().OfType<Button>().Single(b => b.IsEffectivelyVisible && Equals(b.Content, "Verschieben") && b.Command == panel.MoveToDayCommand);
        // Eine Fehlermeldung unter dem Datum bricht um; „Beginn“ bleibt im Panel.
        var date = side.GetVisualDescendants().OfType<DateField>().Single(f => f.Name == "MoveDateBox");
        var time = side.GetVisualDescendants().OfType<TimeField>().First(f => f.IsEffectivelyVisible);
        date.Focus(NavigationMethod.Tab);
        window.KeyTextInput("01.01.2020");
        await Blur(side.GetVisualDescendants().OfType<Button>().First(b => b.IsEffectivelyVisible && Equals(b.Content, "Abbrechen")));
        await Pump();
        Assert.NotNull(date.Error);
        Assert.False(move.IsEffectivelyEnabled);
        Assert.Equal("Verfügbar für heute oder einen späteren Tag.", ToolTip.GetTip(move));
        Assert.True(ToolTip.GetShowOnDisabled(move));
        var center = move.TranslatePoint(new Point(move.Bounds.Width / 2, move.Bounds.Height / 2), window)!.Value;
        window.MouseMove(center);
        await Pump(Settling + 10);
        Assert.True(ToolTip.GetIsOpen(move), "Der Grund erscheint beim Daraufzeigen");
        Assert.True(BoundsIn(time, window).Right <= BoundsIn(side, window).Right + 0.5,
            $"Beginn endet bei {BoundsIn(time, window).Right}, das Panel bei {BoundsIn(side, window).Right}");
        return calendar;
    });

    [Fact]
    public Task Buchen_Pille_Keine_Kontaktmoeglichkeit_zeigt_beim_Daraufzeigen_ihren_Hinweis() => Render("hell", "p11a-pille", async (window, main) =>
    {
        var calendar = await SignedInCalendar(main);
        calendar.StartBookingAt(10, calendar.Hours.Single(h => h.Label == "12:00").Top + 1);
        calendar.Booking!.Customer = new CustomerDto(Guid.NewGuid(), "Ohne", "Kontakt", null, null, null, null);
        await Pump(Settling);

        var pill = SidePanelOf(window).GetVisualDescendants().OfType<Border>()
            .Single(b => b.IsEffectivelyVisible && b.Classes.Contains("pill") && ToolTip.GetTip(b) is string tip && tip.StartsWith("Ohne Telefon oder E-Mail", StringComparison.Ordinal));
        var center = pill.TranslatePoint(new Point(pill.Bounds.Width / 2, pill.Bounds.Height / 2), window)!.Value;
        window.MouseMove(center);
        await Pump(Settling + 10);
        Assert.True(ToolTip.GetIsOpen(pill), "Der Hinweis erscheint beim Daraufzeigen");
        return calendar;
    });

    [Fact]
    public Task Krank_melden_aus_dem_Spaltenmenue_legt_den_Fokus_auf_Abbrechen_und_Enter_bricht_ab() => Render("hell", "p11a-krank", async (window, main) =>
    {
        var calendar = await SignedInCalendar(main);
        await Pump();
        var header = window.GetVisualDescendants().OfType<Grid>().First(g => g.IsEffectivelyVisible && g.Bounds.Height > 0 && g.DataContext is CalendarColumn { IsRoom: false, IsDay: false, IsSick: false });
        var at = header.TranslatePoint(new Point(header.Bounds.Width / 2, header.Bounds.Height / 2), window)!.Value;
        window.MouseDown(at, MouseButton.Right);
        window.MouseUp(at, MouseButton.Right);
        await Pump(Settling);
        var menu = window.GetVisualDescendants().OfType<ContextMenu>().Single();
        var item = menu.GetVisualDescendants().OfType<MenuItem>().Single(i => HeaderOf(i).EndsWith("krank melden", StringComparison.Ordinal));
        var click = item.TranslatePoint(new Point(item.Bounds.Width / 2, item.Bounds.Height / 2), window)!.Value;
        window.MouseDown(click, MouseButton.Left);
        window.MouseUp(click, MouseButton.Left);
        await Pump(Settling);

        Assert.Same(DialogButton(window, "CancelButton"), Focused(window));
        Press(window, PhysicalKey.Enter, RawInputModifiers.None);
        await Pump(Settling);
        Assert.DoesNotContain(window.GetVisualDescendants().OfType<Border>(), b => b.Name == "DialogCard" && b.IsEffectivelyVisible);
        return calendar;
    });

    [Fact]
    public Task Wochenplan_Esc_schliesst_den_Tag_im_Notizfeld_und_auf_dem_Reiter_und_gibt_der_Zelle_den_Fokus()
    {
        var (api, _) = RosterApi();
        return Render("hell", "p11a-esc", async (window, main) =>
        {
            var team = await OpenWeekPlan(window, main);
            await ClickCell(window, "Lena Huber", "Di.");
            var note = VisibleNamed<Control>(window, "DayEditor").GetVisualDescendants().OfType<TextBox>().First(t => t.IsEffectivelyVisible);
            note.Focus(NavigationMethod.Tab);
            Press(window, PhysicalKey.Escape, RawInputModifiers.None);
            await Pump(Settling);
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<Control>(), c => c.Name == "DayEditor" && c.IsEffectivelyVisible);
            Assert.Same(RosterCellButton(window, "Lena Huber", "Di."), Focused(window));

            await ClickCell(window, "Lena Huber", "Mi.");
            VisibleNamed<Control>(window, "CloseDayButton").Focus(NavigationMethod.Tab);
            Press(window, PhysicalKey.Escape, RawInputModifiers.None);
            await Pump(Settling);
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<Control>(), c => c.Name == "DayEditor" && c.IsEffectivelyVisible);
            return team;
        }, api);
    }

    [Fact]
    public Task Verlauf_Enter_auf_der_gewaehlten_Zeile_oeffnet_das_Panel() => Render("hell", "p11a-verlauf-enter", async (window, main) =>
    {
        var calendar = await SignedInCalendar(main);
        var shell = (ShellViewModel)main.Content!;
        await OpenActivity(shell);
        var activity = shell.Activity;
        var page = window.GetVisualDescendants().OfType<ActivityView>().Single();
        var row = activity.Rows.OfType<ActivityRow>().First(r => r.Entry.Kind == ActivityKind.Booked);
        activity.SelectedItem = row;
        await Pump(Settling);
        var list = Named<ListBox>(page, "List");

        (list.ContainerFromItem(row) as Control)!.Focus(NavigationMethod.Tab);
        Press(window, PhysicalKey.Enter, RawInputModifiers.None);
        await Pump(Settling);
        Assert.True(activity.HasPanel, $"Enter mit Fokus auf der Zeile öffnet das Panel; Fokus {Focused(window)?.GetType().Name}");
        return calendar;
    }, Api().On(ActivityToday, ActivitySample(leadership: true)));

    [Fact]
    public Task Verlauf_Alle_Standorte_nennt_den_Standort_auch_in_der_Zeile_Beleg_storniert() => Render("hell", "p11a-verlauf-standort", async (window, main) =>
    {
        var calendar = await SignedInCalendar(main);
        var shell = (ShellViewModel)main.Content!;
        await OpenActivity(shell);
        var activity = shell.Activity;
        activity.LocationChoice = activity.Locations[0];
        await OpenActivity(shell, () => activity.Rows.Count > 0 && activity.IsAllLocations);
        var voided = activity.Rows.OfType<ActivityRow>().First(r => r.Entry.Kind == ActivityKind.ReceiptVoided);

        Assert.True(voided.HasSecondLine);
        Assert.Equal("Wien Innere Stadt", voided.LocationAfter);
        return calendar;
    }, Api().On(ActivityToday, ActivitySample(leadership: true, rich: true))
        .On("GET /api/history?from=2026-10-19&until=2026-10-19", ActivitySample(leadership: true, rich: true)));

    [Fact]
    public Task Verlauf_Strg_F_fokussiert_die_Suche_mit_Fokus_auf_einer_Zeile_und_auf_einem_Chip() => Render("hell", "p11a-verlauf-strgf", async (window, main) =>
    {
        var calendar = await SignedInCalendar(main);
        var shell = (ShellViewModel)main.Content!;
        await OpenActivity(shell);
        var page = window.GetVisualDescendants().OfType<ActivityView>().Single();
        var search = Named<SearchField>(page, "SearchBox");

        shell.Activity.SelectedItem = shell.Activity.Rows.OfType<ActivityRow>().First();
        var item = page.GetVisualDescendants().OfType<ListBoxItem>().First(i => i.IsEffectivelyVisible && i.Focusable);
        item.Focus(NavigationMethod.Tab);
        Press(window, PhysicalKey.F, RawInputModifiers.Control);
        await Pump(Settling);
        Assert.True(search.IsFocused, $"Strg+F aus der Liste; Fokus {Focused(window)?.GetType().Name}");

        page.GetVisualDescendants().OfType<Button>().First(b => b.Name == "KindChip" && b.IsEffectivelyVisible).Focus(NavigationMethod.Tab);
        Press(window, PhysicalKey.F, RawInputModifiers.Control);
        await Pump(Settling);
        Assert.True(search.IsFocused, "Strg+F von einem Chip");
        window.KeyTextInput("bar");
        Assert.Equal("bar", search.Text);

        // Hat nichts den Fokus, landet die Taste im Fenster und kommt trotzdem an.
        TopLevel.GetTopLevel(window)!.FocusManager!.Focus(null);
        search.Text = "";
        Press(window, PhysicalKey.F, RawInputModifiers.Control);
        await Pump(Settling);
        Assert.True(search.IsFocused, "Strg+F ohne Fokus");

        // Nach dem Öffnen der Seite liegt der Fokus in der Navigation, also außerhalb der Seite (Handtest 30.11.2026).
        var outside = window.GetVisualDescendants().OfType<Control>().First(c =>
            c.Focusable && c.IsEffectivelyVisible && c.IsEffectivelyEnabled && c is not TextBox && !page.IsVisualAncestorOf(c) && !ReferenceEquals(c, page));
        outside.Focus(NavigationMethod.Tab);
        Assert.False(search.IsFocused);
        Press(window, PhysicalKey.F, RawInputModifiers.Control);
        await Pump(Settling);
        Assert.True(search.IsFocused, $"Strg+F mit Fokus außerhalb der Seite ({outside.GetType().Name})");
        return calendar;
    }, Api().On(ActivityToday, ActivitySample(leadership: true)));
}
