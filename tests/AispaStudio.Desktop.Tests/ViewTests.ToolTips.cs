using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.ViewModels;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>Fluent 2 F17: Tooltip nach Design-Brief 5.22 (250 ms, Höchstbreite 240, Radius 8, Esc blendet aus, Tastaturfokus zeigt ihn).</summary>
public sealed partial class ViewTests
{
    private const string LongTip = "Ein ziemlich langer Hinweis, der umbrechen soll, wenn die Höchstbreite erreicht ist, und der nicht abgeschnitten werden darf.";

    [Fact]
    public Task Tooltip_Standardwerte_250_ms_Abstand_4_unter_dem_Ziel() => Session.Dispatch(() =>
    {
        var button = new Button();
        ToolTip.SetTip(button, "Hinweis");
        Assert.Equal(250, ToolTip.GetShowDelay(button));
        Assert.Equal(250, ToolTip.GetBetweenShowDelay(button));
        Assert.Equal(PlacementMode.Bottom, ToolTip.GetPlacement(button));
        Assert.Equal(4, ToolTip.GetVerticalOffset(button));

        // Ein am Steuerelement gesetzter Wert gewinnt (Hover-Karten im Kalender: 500 ms).
        var card = new Border();
        ToolTip.SetShowDelay(card, 500);
        ToolTip.SetTip(card, "Karte");
        Assert.Equal(500, ToolTip.GetShowDelay(card));
        return true;
    }, CancellationToken.None);

    [Theory]
    [InlineData("hell")]
    [InlineData("dunkel")]
    public Task Tooltip_hat_die_Flaeche_der_Meldung_Radius_8_und_bricht_bei_240_um(string theme) =>
        InWindow(theme, () =>
        {
            var button = new Button { Content = "Speichern" };
            ToolTip.SetTip(button, LongTip);
            var disabled = new Button { Content = "Gesperrt", IsEnabled = false };
            ToolTip.SetTip(disabled, "Verfügbar, sobald ein Name eingetragen ist.");
            ToolTip.SetShowOnDisabled(disabled, true);
            return new StackPanel { Margin = new Thickness(40, 20), Spacing = 70, Children = { button, disabled } };
        }, 520, 260, async window =>
        {
            var panel = (StackPanel)window.Content!;
            ToolTip.SetIsOpen(panel.Children[0], true);
            ToolTip.SetIsOpen(panel.Children[1], true);
            await Pump();

            var tips = window.GetVisualDescendants().OfType<ToolTip>().ToList();
            Assert.Equal(2, tips.Count);
            var tip = tips.Single(t => t.Content as string == LongTip);
            Assert.Equal(ColorOf(window, "ToastBrush"), ColorOf(tip.Background));
            Assert.Equal(ColorOf(window, "ToastFgBrush"), ColorOf(tip.Foreground));
            Assert.Equal(new CornerRadius(8), tip.CornerRadius);
            Assert.Equal(new Thickness(10, 6), tip.Padding);
            Assert.Equal(SizeOf(window, "FontSizeSmall"), tip.FontSize);
            Assert.Equal(240, tip.MaxWidth);
            Assert.True(tip.Bounds.Width <= 240.5, $"Breite {tip.Bounds.Width}");
            Assert.True(tip.Bounds.Height > 40, "Der lange Text bricht um, statt abgeschnitten zu werden");
            // Text auf der Fläche: 4,5:1 (Brief 2.6).
            Assert.True(Contrast(ColorOf(tip.Background), ColorOf(tip.Foreground)) >= 4.5);
        }, "tooltip");

    [Fact]
    public Task Esc_und_Strg_blenden_den_Tooltip_aus() => InWindow("hell", () => new Button { Content = "Anker" }, 300, 200, async window =>
    {
        var anchor = (Button)window.Content!;
        ToolTip.SetTip(anchor, "Hinweis");
        ToolTip.SetIsOpen(anchor, true);
        await Pump();
        Assert.True(ToolTip.GetIsOpen(anchor));

        Press(window, PhysicalKey.Escape);
        await Pump();
        Assert.False(ToolTip.GetIsOpen(anchor));

        ToolTip.SetIsOpen(anchor, true);
        await Pump();
        Press(window, PhysicalKey.ControlLeft);
        await Pump();
        Assert.False(ToolTip.GetIsOpen(anchor));
    });

    [Fact]
    public Task Klick_auf_das_Ziel_schliesst_den_Tooltip_bis_die_Maus_das_Ziel_verlaesst() =>
        InWindow("hell", () => new StackPanel { Children = { new Button { Content = "Ziel" }, new Button { Content = "Daneben" } } }, 300, 200, async window =>
        {
            var panel = (StackPanel)window.Content!;
            var target = (Button)panel.Children[0];
            ToolTip.SetTip(target, "Hinweis zum Ziel");
            var center = target.TranslatePoint(new Point(target.Bounds.Width / 2, target.Bounds.Height / 2), window)!.Value;
            var outside = new Point(280, 190);

            window.MouseMove(center);
            await PumpRealTime();
            Assert.True(ToolTip.GetIsOpen(target), "Der Hinweis erscheint beim Daraufzeigen");

            ClickCenter(window, target);
            await Pump();
            Assert.False(ToolTip.GetIsOpen(target), "Der Klick schließt den Hinweis");

            window.MouseMove(new Point(center.X + 3, center.Y));
            await PumpRealTime();
            Assert.False(ToolTip.GetIsOpen(target), "Eine kleine Bewegung auf dem Ziel öffnet ihn nicht wieder");

            window.MouseMove(outside);
            await Pump();
            window.MouseMove(center);
            await PumpRealTime();
            Assert.True(ToolTip.GetIsOpen(target), "Nach dem Verlassen erscheint er wieder");
        });

    [Fact]
    public Task Knopf_der_nach_einem_Klick_unter_den_ruhenden_Zeiger_rueckt_zeigt_seinen_Hinweis_erst_nach_dem_Wegbewegen() =>
        InWindow("hell", () => new Panel { Children = { new Button { Content = "Nachrücker", Width = 200, Height = 60 }, new Button { Content = "Geklickt", Width = 200, Height = 60 } } }, 300, 200, async window =>
        {
            var panel = (Panel)window.Content!;
            var moved = (Button)panel.Children[0];
            var clicked = (Button)panel.Children[1];
            ToolTip.SetTip(moved, "Hinweis zum Nachrücker");
            clicked.Click += (_, _) => clicked.IsVisible = false;
            var center = clicked.TranslatePoint(new Point(clicked.Bounds.Width / 2, clicked.Bounds.Height / 2), window)!.Value;

            window.MouseMove(center);
            ClickCenter(window, clicked);
            await Pump();
            // Der Klick lässt den anderen Knopf unter den Zeiger rücken; die Plattform meldet das als Bewegung an derselben Stelle.
            window.MouseMove(center);
            await PumpRealTime();
            Assert.False(ToolTip.GetIsOpen(moved), "Der Zeiger ruht seit dem Klick: kein Hinweis über dem Inhalt");

            window.MouseMove(new Point(280, 190));
            await Pump();
            window.MouseMove(center);
            await PumpRealTime();
            Assert.True(ToolTip.GetIsOpen(moved), "Nach dem Wegbewegen erscheint er wie immer");
        });

    [Fact]
    public Task Given_ein_sofortiger_Klick_nach_dem_Betreten_When_die_Verzoegerung_ablaeuft_Then_oeffnet_der_Hinweis_nicht() =>
        InWindow("hell", () => new StackPanel { Children = { new Button { Content = "Ziel" }, new Button { Content = "Daneben" } } }, 300, 200, async window =>
        {
            var panel = (StackPanel)window.Content!;
            var target = (Button)panel.Children[0];
            ToolTip.SetTip(target, "Hinweis zum Ziel");
            var center = target.TranslatePoint(new Point(target.Bounds.Width / 2, target.Bounds.Height / 2), window)!.Value;

            // Wie unter der Computersteuerung: Zeiger springt auf das Ziel und klickt gleich, die 250 ms laufen erst danach ab.
            window.MouseMove(center);
            ClickCenter(window, target);
            await PumpRealTime();
            Assert.False(ToolTip.GetIsOpen(target), "Nach dem Klick öffnet sich der Hinweis nicht mehr");

            window.MouseMove(new Point(280, 190));
            await Pump();
            window.MouseMove(center);
            await PumpRealTime();
            Assert.True(ToolTip.GetIsOpen(target), "Nach dem Verlassen erscheint er wieder");
        });

    [Fact]
    public Task Klick_auf_Mehr_im_Terminpanel_schliesst_dessen_Tooltip_bis_die_Maus_den_Knopf_verlaesst() => Render("hell", "tooltip-mehr", async (window, main) =>
    {
        var calendar = await SignedInCalendar(main);
        calendar.OpenAppointment(SpaSample.Selected);
        await Pump();
        var more = window.GetVisualDescendants().OfType<Avalonia.Controls.Primitives.ToggleButton>().Single(t => t.Name == "MoreToggle");
        var center = more.TranslatePoint(new Point(more.Bounds.Width / 2, more.Bounds.Height / 2), window)!.Value;

        window.MouseMove(center);
        await PumpRealTime();
        Assert.True(ToolTip.GetIsOpen(more), "Der Hinweis erscheint beim Daraufzeigen");

        ClickCenter(window, more);
        await Pump();
        Assert.True(more.IsChecked);
        Assert.False(ToolTip.GetIsOpen(more), "Der Klick schließt den Hinweis");

        window.MouseMove(new Point(center.X + 3, center.Y));
        await PumpRealTime();
        Assert.False(ToolTip.GetIsOpen(more), "Eine kleine Bewegung auf dem Knopf öffnet ihn nicht wieder");
        return calendar;
    });

    [Fact]
    public Task Aufgeklapptes_Mehr_im_Terminpanel_zeigt_beim_erneuten_Daraufzeigen_keinen_Hinweis_ueber_den_Zeilen() => Render("hell", "tooltip-mehr-offen", async (window, main) =>
    {
        var calendar = await SignedInCalendar(main);
        calendar.OpenAppointment(SpaSample.Selected);
        await Pump();
        var more = window.GetVisualDescendants().OfType<Avalonia.Controls.Primitives.ToggleButton>().Single(t => t.Name == "MoreToggle");
        var center = more.TranslatePoint(new Point(more.Bounds.Width / 2, more.Bounds.Height / 2), window)!.Value;
        ClickCenter(window, more);
        await Pump();
        Assert.True(more.IsChecked);

        window.MouseMove(new Point(center.X, center.Y + 300));
        await Pump();
        window.MouseMove(center);
        await PumpRealTime();
        Assert.False(ToolTip.GetIsOpen(more), "Aufgeklappt liegt der Hinweis nicht über „Erledigt“ und „Nicht erschienen“");

        ClickCenter(window, more);
        await Pump();
        window.MouseMove(new Point(center.X, center.Y + 300));
        await Pump();
        window.MouseMove(center);
        await PumpRealTime();
        Assert.True(ToolTip.GetIsOpen(more), "Zugeklappt erscheint der Hinweis wie zuvor");
        return calendar;
    });

    [Fact]
    public Task Tastaturfokus_zeigt_den_Tooltip_nach_250_ms_und_der_Fokusverlust_blendet_ihn_aus() =>
        InWindow("hell", () => new StackPanel { Children = { new Button { Content = "Vorher" }, new Button { Content = "Ziel" }, new Button { Content = "Nachher" } } }, 300, 200, async window =>
        {
            var panel = (StackPanel)window.Content!;
            var before = (Button)panel.Children[0];
            var target = (Button)panel.Children[1];
            ToolTip.SetTip(target, "Hinweis zum Ziel");
            before.Focus(NavigationMethod.Pointer);
            await Pump();

            // Mausfokus zeigt nichts.
            target.Focus(NavigationMethod.Pointer);
            await Pump(20);
            Assert.False(ToolTip.GetIsOpen(target));

            before.Focus(NavigationMethod.Pointer);
            target.Focus(NavigationMethod.Tab);
            Assert.False(ToolTip.GetIsOpen(target), "Nicht sofort, erst nach der Verzögerung");
            await Task.Delay(400);
            await Pump();
            Assert.True(ToolTip.GetIsOpen(target));

            before.Focus(NavigationMethod.Tab);
            await Pump();
            Assert.False(ToolTip.GetIsOpen(target));
        });

    [Fact]
    public Task Per_Enter_geoeffnete_Seitenleiste_zeigt_keinen_Tooltip_erst_das_Weiterschalten_mit_Tab() =>
        InWindow("hell", () =>
        {
            var first = new Button { Content = "Erster" };
            ToolTip.SetTip(first, "Hinweis zum ersten Knopf");
            var second = new Button { Content = "Zweiter" };
            ToolTip.SetTip(second, "Hinweis zum zweiten Knopf");
            var side = new SidePanel { Title = "Leiste", Body = new StackPanel { Children = { first, second } } };
            var opener = new Button { Content = "Öffnen" };
            opener.Click += (_, _) => side.IsOpen = true;
            return new StackPanel { Children = { opener, side } };
        }, 520, 400, async window =>
        {
            var panel = (StackPanel)window.Content!;
            var side = (SidePanel)panel.Children[1];
            var buttons = (StackPanel)side.Body!;
            var first = (Button)buttons.Children[0];
            var second = (Button)buttons.Children[1];
            ((Button)panel.Children[0]).Focus(NavigationMethod.Tab);

            Press(window, PhysicalKey.Enter);
            await Pump();
            await Task.Delay(400);
            await Pump();
            Assert.True(first.IsFocused, "Der Fokus liegt auf dem ersten Knopf der Leiste");
            Assert.False(ToolTip.GetIsOpen(first), "Beim Öffnen verdeckt kein Hinweis den zweiten Knopf");

            Press(window, PhysicalKey.Tab);
            await Pump();
            await Task.Delay(400);
            await Pump();
            Assert.True(second.IsFocused);
            Assert.True(ToolTip.GetIsOpen(second), "Weiterschalten mit Tab zeigt den Hinweis");

            Press(window, PhysicalKey.Tab, RawInputModifiers.Shift);
            await Pump();
            await Task.Delay(400);
            await Pump();
            Assert.True(ToolTip.GetIsOpen(first), "Zurück auf dem ersten Knopf erscheint auch sein Hinweis");
        });

    [Fact]
    public Task Verlauf_Panel_per_Enter_geoeffnet_zeigt_keinen_Hinweis_am_fokussierten_Knopf() => Render("hell", "verlauf-panel-enter-ohne-hinweis", async (window, main) =>
    {
        await SignedInCalendar(main);
        var shell = (ShellViewModel)main.Content!;
        await OpenActivity(shell);
        shell.Activity.SelectedItem = shell.Activity.Rows[1];
        await Pump(Settling);
        var list = Named<ListBox>(window.GetVisualDescendants().OfType<AispaStudio.Desktop.Views.ActivityView>().Single(), "List");
        list.ContainerFromItem(shell.Activity.SelectedItem!)!.Focus(NavigationMethod.Tab);

        Press(window, PhysicalKey.Enter, RawInputModifiers.None);
        await Pump(Settling);
        await Task.Delay(400);
        await Pump(Settling);

        var focused = Assert.IsAssignableFrom<Button>(TopLevel.GetTopLevel(window)!.FocusManager!.GetFocusedElement());
        Assert.NotNull(ToolTip.GetTip(focused));
        Assert.False(ToolTip.GetIsOpen(focused), "Der Hinweis verdeckt nach dem Öffnen nicht den nächsten Knopf");
        return shell.Calendar;
    }, PanelApi());

    [Fact]
    public Task Gesperrter_Knopf_mit_Tooltip_zeigt_ihn_beim_Ueberfahren() =>
        InWindow("hell", () => new StackPanel { Children = { new Button { Content = "Bon drucken", IsEnabled = false } } }, 300, 200, async window =>
        {
            var button = (Button)((StackPanel)window.Content!).Children[0];
            ToolTip.SetTip(button, "Bondrucker unter „Geräte“ einrichten");

            window.MouseMove(button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), window)!.Value);
            await Pump(Settling + 10);
            await Task.Delay(400);
            await Pump(Settling);

            Assert.True(ToolTip.GetIsOpen(button), "Auch gesperrt erscheint der Hinweis");
        });

    [Fact]
    public Task Reicher_Inhalt_wird_zur_hellen_Hover_Karte_Text_bleibt_der_schlichte_Tooltip() => InWindow("hell", () => new StackPanel
    {
        Children = { new Button { Content = "Termin" }, new Button { Content = "Text" } },
    }, 600, 300, async window =>
    {
        var panel = (StackPanel)window.Content!;
        var rich = (Button)panel.Children[0];
        var plain = (Button)panel.Children[1];
        ToolTip.SetTip(rich, new TextBlock { Text = LongTip, TextWrapping = Avalonia.Media.TextWrapping.Wrap, Width = 400 });
        ToolTip.SetTip(plain, "Nur Text");
        ToolTip.SetIsOpen(rich, true);
        ToolTip.SetIsOpen(plain, true);
        await Pump();

        var tips = window.GetVisualDescendants().OfType<ToolTip>().ToList();
        var card = tips.Single(t => t.Content is TextBlock);
        var text = tips.Single(t => t.Content is string);
        Assert.Contains("hovercard", card.Classes);
        Assert.DoesNotContain("hovercard", text.Classes);
        Assert.Equal(420, card.MaxWidth);
        Assert.Equal(ColorOf(window, "SurfaceBrush"), ColorOf(card.Background));
        Assert.Equal(ColorOf(window, "FgBrush"), ColorOf(card.Foreground));
        Assert.Equal(240, text.MaxWidth);
    });
}
