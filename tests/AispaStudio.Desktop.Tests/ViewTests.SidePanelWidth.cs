using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels;
using AispaStudio.Desktop.Views;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.Tests;

/// <summary>Trennlinie der Seitenleisten (Design-Brief 5.12, T-341) mit echten Tasten und echter Maus.</summary>
public sealed partial class ViewTests
{
    [Fact]
    public Task Trennlinie_aendert_die_Breite_mit_Pfeiltasten_und_Maus_zwischen_360_und_dem_Fenster()
    {
        var store = new MemorySettingsStore();
        var layout = new SidePanelLayout(store);
        return InWindow("hell", () =>
        {
            var host = HostWithPanel(true);
            SidePanelGrip.SetLayout(host, layout);
            return host;
        }, 1000, 500, async window =>
        {
            var (_, panel) = HostParts(window);
            var grip = panel.GetVisualDescendants().OfType<SidePanelGrip>().Single();
            Assert.False(string.IsNullOrEmpty(AutomationProperties.GetName(grip)));
            grip.Focus(NavigationMethod.Tab);

            window.KeyPressQwerty(PhysicalKey.ArrowLeft, RawInputModifiers.None);
            await Pump();
            Assert.Equal(376, panel.Bounds.Width);
            Assert.Equal(376, store.Load().SidePanelWidth);

            window.KeyPressQwerty(PhysicalKey.ArrowRight, RawInputModifiers.None);
            window.KeyPressQwerty(PhysicalKey.ArrowRight, RawInputModifiers.None);
            await Pump();
            Assert.Equal(360, panel.Bounds.Width);

            // Mit der Maus: die Linie 100 nach links ziehen, gemerkt wird beim Loslassen.
            // Die Kurzinfo vom Tastaturfokus steht jetzt offen und darf die Linie nicht verdecken.
            await Pump(Settling);
            var line = grip.TranslatePoint(new Point(grip.Bounds.Width / 2, grip.Bounds.Height / 2), window)!.Value;
            var hit = window.InputHitTest(line);
            Assert.True(ReferenceEquals(grip, hit), $"Unter dem Zeiger: {hit}, Kurzinfo offen: {ToolTip.GetIsOpen(grip)}, Linie {line}");
            window.MouseDown(line, MouseButton.Left);
            window.MouseMove(line - new Point(100, 0), RawInputModifiers.LeftMouseButton);
            window.MouseUp(line - new Point(100, 0), MouseButton.Left);
            await Pump();
            Assert.Equal(460, panel.Bounds.Width);
            Assert.Equal(460, store.Load().SidePanelWidth);

            layout.Width = 2000;
            await Pump();
            Assert.Equal(1000, panel.Bounds.Width);
        });
    }

    [Fact]
    public Task Volle_Breite_von_KI_und_Hilfe_laesst_Toast_und_Banner_bedienbar_und_verdeckt_die_Seite_auch_fuer_Tab_und_F6() => Session.Dispatch(async () =>
    {
        await WithApp(async (window, shell) =>
        {
            shell.SelectedPage = shell.Pages.First(p => p.Page == shell.Customers);
            shell.Companion.IsOpen = true;
            await Pump(Settling);
            var banner = Named<InfoBar>(window, "DemoBar");
            banner.SetCurrentValue(Visual.IsVisibleProperty, true);
            var page = Named<ContentControl>(window, "PageHost");
            var panel = Named<Border>(window, "CompanionPanel");

            // Im kleinsten Fenster bleibt neben der breiten Leiste zu wenig Platz: sie nimmt die ganze Fläche.
            window.Width = 1100;
            shell.Calendar.PanelLayout.IsWide = true;
            var undone = false;
            shell.Confirmation.Show("Termin verschoben", "Rückgängig", new RelayCommand(() => undone = true));
            await Pump(Settling);

            Assert.Equal(((Control)panel.GetVisualParent()!).Bounds.Width, panel.Bounds.Width);
            Assert.Equal(640, panel.Child!.Bounds.Width);
            Assert.True(banner.IsEffectivelyVisible && banner.Bounds.Width >= panel.Bounds.Width - 32, $"Banner {banner.Bounds.Width}, Leiste {panel.Bounds.Width}");
            Assert.DoesNotContain(page.GetVisualDescendants().OfType<InputElement>(), e => e.Focusable && e.IsEffectivelyVisible);
            ClickCenter(window, Named<Button>(window, "ConfirmToastAction"));
            await Pump();
            Assert.True(undone);

            shell.Calendar.PanelLayout.IsWide = false;
            await Pump(Settling);
            Assert.True(page.IsEffectivelyVisible);
            Assert.Equal(360, panel.Bounds.Width);
        });
        return true;
    }, CancellationToken.None);

    [Fact]
    public Task Volle_Breite_einer_Verwaltungsmaske_verdeckt_den_Inhalt_fuer_Tab_und_F6_und_haelt_die_Inhaltsbreite()
    {
        var layout = new SidePanelLayout(new MemorySettingsStore());
        var content = new TextBox();
        return InWindow("hell", () =>
        {
            var panel = new SidePanel { Title = "Leiste", Body = new TextBox(), IsOpen = true };
            Grid.SetColumn(panel, 1);
            var page = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { content, panel } };
            SidePanelGrip.SetLayout(page, layout);
            return page;
        }, 1000, 500, async window =>
        {
            var panel = window.GetVisualDescendants().OfType<SidePanel>().Single();

            layout.IsWide = true;
            await Pump(Settling);
            Assert.Equal(1000, panel.Bounds.Width);
            Assert.Equal(640, panel.Child!.Bounds.Width);
            Assert.False(content.IsEffectivelyVisible);

            layout.IsWide = false;
            await Pump(Settling);
            Assert.True(content.IsEffectivelyVisible);
            Assert.Equal(360, panel.Bounds.Width);
        });
    }

    [Fact]
    public Task Breite_Leiste_steht_neben_dem_Inhalt_wenn_ihm_780_bleiben_der_Kalender_gibt_530_an()
    {
        var layout = new SidePanelLayout(new MemorySettingsStore());
        TextBox content = null!;
        return InWindow("hell", () =>
        {
            content = new TextBox();
            var panel = new SidePanel { Title = "Leiste", Body = new TextBox(), IsOpen = true };
            Grid.SetColumn(panel, 1);
            var page = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { content, panel } };
            SidePanelGrip.SetLayout(page, layout);
            return page;
        }, 1500, 500, async window =>
        {
            var panel = window.GetVisualDescendants().OfType<SidePanel>().Single();

            layout.IsWide = true;
            await Pump(Settling);
            Assert.Equal(720, panel.Bounds.Width);
            Assert.True(panel.Child!.Bounds.Width > SidePanelLayout.ContentWidth, $"Inhalt der Leiste {panel.Child.Bounds.Width}");
            Assert.True(content.IsEffectivelyVisible);
            Assert.Equal(780, content.Bounds.Width);
            var grip = panel.GetVisualDescendants().OfType<SidePanelGrip>().Single();
            Assert.False(grip.IsEffectivelyVisible);

            // Ein Punkt schmaler bleiben der Seite 779: die Leiste nimmt die ganze Fläche
            window.Width = 1499;
            await Pump(Settling);
            Assert.False(content.IsEffectivelyVisible);
            Assert.Equal(1499, panel.Bounds.Width);

            // Eine Seite, die wie der Kalender mit 530 auskommt, behält die Leiste daneben
            grip.MinBesideWidth = 530;
            await Pump(Settling);
            Assert.True(content.IsEffectivelyVisible);
            Assert.Equal(779, content.Bounds.Width);
        });
    }

    [Fact]
    public Task Breite_Leiste_nimmt_im_Lager_bei_zu_wenig_Platz_die_ganze_Flaeche_und_steht_beim_Verbreitern_wieder_daneben()
    {
        var layout = new SidePanelLayout(new MemorySettingsStore());
        return InWindow("hell", () =>
        {
            var host = HostWithPanel(true);
            host.ReplacesContent = true;
            host.MinContentWidth = 900;
            SidePanelGrip.SetLayout(host, layout);
            return host;
        }, 1620, 500, async window =>
        {
            var (content, panel) = HostParts(window);
            layout.IsWide = true;
            await Pump(Settling);
            Assert.True(content.IsEffectivelyVisible);
            Assert.Equal(new Rect(900, 0, 720, 500), panel.Bounds);

            // Dem Inhalt blieben 880: mehr als 780, aber weniger als seine Mindestbreite 900.
            window.Width = 1600;
            await Pump(Settling);
            Assert.False(content.IsEffectivelyVisible);
            Assert.Equal(new Rect(0, 0, 1600, 500), panel.Bounds);

            window.Width = 1620;
            await Pump(Settling);
            Assert.True(content.IsEffectivelyVisible);
            Assert.Equal(new Rect(900, 0, 720, 500), panel.Bounds);
        });
    }

    [Fact]
    public Task Breite_Leiste_ueber_dem_Inhalt_deckt_ihn_auch_im_breiten_Fenster_ab()
    {
        var layout = new SidePanelLayout(new MemorySettingsStore());
        TextBox content = null!;
        return InWindow("hell", () =>
        {
            content = new TextBox();
            // Wie „Anträge“ im Wochenplan: die Leiste liegt rechts in derselben Zelle wie der Inhalt.
            var panel = new SidePanel { Title = "Leiste", Body = new TextBox(), IsOpen = true, HorizontalAlignment = HorizontalAlignment.Right };
            var page = new Grid { Children = { content, panel } };
            SidePanelGrip.SetLayout(page, layout);
            return page;
        }, 1600, 500, async window =>
        {
            var panel = window.GetVisualDescendants().OfType<SidePanel>().Single();

            layout.IsWide = true;
            await Pump(Settling);
            Assert.Equal(1600, panel.Bounds.Width);
            Assert.Equal(SidePanelLayout.ContentWidth, panel.Child!.Bounds.Width);
            Assert.False(content.IsEffectivelyVisible);
        });
    }

    [Fact]
    public Task Gezogene_Leiste_liegt_bei_zu_wenig_Platz_rechts_ueber_dem_Inhalt_und_behaelt_ihre_Breite()
    {
        var layout = new SidePanelLayout(new MemorySettingsStore());
        TextBox content = null!;
        return InWindow("hell", () =>
        {
            content = new TextBox();
            var panel = new SidePanel { Title = "Leiste", Body = new TextBox(), IsOpen = true };
            Grid.SetColumn(panel, 1);
            var page = new Grid { ColumnDefinitions = new("*,Auto"), Children = { content, panel } };
            SidePanelGrip.SetLayout(page, layout);
            return page;
        }, 1036, 500, async window =>
        {
            var panel = window.GetVisualDescendants().OfType<SidePanel>().Single();

            // Normalbreite: daneben, auch wenn dem Inhalt wenig bleibt.
            await Pump(Settling);
            Assert.Equal((676, new Rect(676, 0, 360, 500)), (content.Bounds.Width, panel.Bounds));

            // Neben 515 blieben 521, weniger als 640: Die Leiste liegt über dem Inhalt, der bleibt so breit wie die Seite und bedienbar.
            layout.Width = 515;
            await Pump(Settling);
            Assert.Equal((1036, new Rect(521, 0, 515, 500)), (content.Bounds.Width, panel.Bounds));
            Assert.True(content.IsEffectivelyVisible);
            Assert.True(panel.IsVisualAncestorOf(window.InputHitTest(new Point(700, 250)) as Visual));

            // Genug Platz: wieder daneben. Mit größerer Schrift braucht der Inhalt mehr.
            window.Width = 1376;
            await Pump(Settling);
            Assert.Equal((861, new Rect(861, 0, 515, 500)), (content.Bounds.Width, panel.Bounds));
            layout.Factor = 1.4;
            await Pump(Settling);
            Assert.Equal(1376, content.Bounds.Width);

            // Geschlossen und wieder auf Normalbreite bleibt nichts vom Darüberliegen zurück.
            layout.Factor = 1;
            window.Width = 1036;
            layout.Width = SidePanelLayout.MinimumWidth;
            await Pump(Settling);
            Assert.Equal((676, new Rect(676, 0, 360, 500)), (content.Bounds.Width, panel.Bounds));
        });
    }

    [Fact]
    public Task Banner_und_Hilfeseite_enden_links_von_der_darueberliegenden_Leiste() => Session.Dispatch(async () =>
    {
        await WithApp(async (window, shell) =>
        {
            shell.SelectedPage = shell.Pages.First(p => p.Page == shell.Customers);
            shell.Companion.IsOpen = true;
            SidePanelGrip.GetLayout(Named<Border>(window, "CompanionPanel"))!.Width = 520;
            window.MinWidth = 0;
            window.Width = 1100;
            await Pump(Settling);
            await Pump(Settling);

            var panelLeft = LeftOf(window, Named<Border>(window, "CompanionPanel"));
            Assert.Equal(580, panelLeft, 1.0);
            Assert.True(RightOf(window, Named<InfoBar>(window, "DemoBar")) <= panelLeft, "Das Banner reicht unter die Leiste.");
            Assert.True(RightOf(window, Named<ContentControl>(window, "PageHost")) > panelLeft, "Die Seite wird gestaucht statt überdeckt.");
            Assert.Equal(520, ((Control)Named<ContentControl>(window, "HelpPageHost").GetVisualParent()!).Margin.Right);

            // Die Leiste blendet 120 ms lang aus und gibt den Rand erst danach frei.
            shell.Companion.IsOpen = false;
            await PumpRealTime();
            Assert.Equal(0, Named<Grid>(window, "Banners").Margin.Right);
        });
        return true;
    }, TestContext.Current.CancellationToken);

    /// <summary>Texte, die links in ihrer Karte beginnen sollten, aber eingerückt stehen (etwa durch eine feste Höchstbreite ohne Ausrichtung links).</summary>
    private static List<string> IndentedTexts(Control root) =>
    [
        .. root.GetVisualDescendants().OfType<TextBlock>()
            .Where(t => t.IsEffectivelyVisible && !string.IsNullOrEmpty(t.Text) && t.HorizontalAlignment == HorizontalAlignment.Stretch && t.Margin.Left == 0
                && t.GetVisualParent() is StackPanel { Orientation: Orientation.Vertical } or ContentPresenter { TemplatedParent: null }
                && t.Bounds.X > 0.5)
            .Select(t => $"{t.Text} ({t.Bounds.X:0.#})"),
    ];

    [Fact]
    public Task Termin_breit_steht_in_zwei_Spalten_neben_dem_Kalender_mit_markiertem_Termin_und_ohne_eingerueckten_Text()
    {
        var stub = Api()
            .On($"GET {AnamnesisRoute}/overview", SheetOnFile())
            .On($"GET /api/appointments/{SpaSample.Selected.Id}/history", SampleHistory());
        return Render("hell", "termin-breit", async (window, main) =>
        {
            // Given 1920 × 1009 bei Schrift „Normal“ und die breite Leiste
            window.Width = 1920;
            window.Height = 1009;
            var calendar = await SignedInCalendar(main);
            calendar.PanelLayout.IsWide = true;

            // When ein Termin gewählt wird
            calendar.OpenAppointment(SpaSample.Selected);
            await Pump(Settling);

            // Then steht der Termin in zwei Spalten: Aktionsblock und Anamnese links untereinander, Kunde rechts
            var columns = Named<CardColumns>(window, "AppointmentColumns");
            Assert.Equal(2, columns.Columns);
            var actions = BoundsIn(Named<Control>(window, "ActionBlock"), window);
            var customer = BoundsIn(Named<Border>(window, "CustomerSection"), window);
            var anamnesis = BoundsIn(Named<Border>(window, "AnamnesisCard"), window);
            Assert.True(customer.Left > actions.Right, $"Kunde {customer}, Aktionsblock {actions}");
            Assert.Equal(actions.Left, anamnesis.Left, 0.5);
            Assert.True(anamnesis.Top > actions.Bottom, $"Anamnese {anamnesis}, Aktionsblock {actions}");
            Assert.Empty(IndentedTexts(columns));

            // Und der markierte Termin steht sichtbar im Kalender links daneben
            var panel = BoundsIn(SidePanelOf(window), window);
            var marked = window.GetVisualDescendants().OfType<AppointmentCard>().Single(c => c.IsSelected);
            var box = BoundsIn(marked, window);
            Assert.True(marked.IsEffectivelyVisible && box.Left >= 0 && box.Right <= panel.Left, $"Termin {box}, Leiste {panel}");

            // When Tab durch die Leiste geht, Then erst die linke Spalte von oben nach unten, dann die rechte, danach die Reiter; Umschalt+Tab genau rückwärts
            var middle = BoundsIn(columns, window).Center.X;
            string Stop(IInputElement? element) => element is Control control && columns.IsVisualAncestorOf(control)
                ? (BoundsIn(control, window).Center.X < middle ? "links " : "rechts ") + Announced(control)
                : Announced(element);
            // „Ansehen“ der Anamnese steht in der Reihenfolge der Kinder hinter den Karten rechts
            var record = Named<Button>(window, "ShowRecordButton");
            Assert.True(record.IsEffectivelyVisible);
            RegionNavigation.Target(SidePanelOf(window))!.Focus(NavigationMethod.Tab);
            await Pump();
            var forward = new List<string> { Stop(Focused(window)) };
            for (var i = 0; i < 80 && !forward[^1].EndsWith("(TabItem)", StringComparison.Ordinal); i++)
            {
                Press(window, PhysicalKey.Tab);
                await Pump(2);
                forward.Add(Stop(Focused(window)));
            }

            var sides = forward.Where(s => s.StartsWith("links ", StringComparison.Ordinal) || s.StartsWith("rechts ", StringComparison.Ordinal)).Select(s => s.Split(' ')[0]).ToList();
            Assert.True(sides.Contains("links") && sides.Contains("rechts") && sides.SkipWhile(s => s == "links").All(s => s == "rechts"), string.Join(" | ", forward));
            Assert.Contains("links " + Announced(record), forward);
            var backward = new List<string> { forward[^1] };
            for (var i = 1; i < forward.Count; i++)
            {
                Press(window, PhysicalKey.Tab, RawInputModifiers.Shift);
                await Pump(2);
                backward.Add(Stop(Focused(window)));
            }

            backward.Reverse();
            Assert.Equal(forward, backward);
            return calendar;
        }, stub);
    }

    [Theory]
    [InlineData(1366, 728, true, TextSize.Normal)]
    [InlineData(1100, 680, false, TextSize.Normal)]
    [InlineData(1600, 900, true, TextSize.Large)]
    [InlineData(1920, 1080, true, TextSize.ExtraLarge)]
    public async Task Kalenderkopf_zeigt_bei_wenig_Platz_neben_der_Leiste_Datum_und_alle_Knoepfe_in_einer_Zeile(int width, int height, bool wide, TextSize size)
    {
        try
        {
            await Render("hell", $"kalender-kopf-{width}{(wide ? "-breit" : "")}-{size}", async (window, main) =>
            {
                // Given ein kleines Fenster mit offener Leiste
                window.Width = width;
                window.Height = height;
                var calendar = await SignedInCalendar(main);
                ChooseTextSize(main, size);
                calendar.PanelLayout.IsWide = wide;

                // When ein Termin gewählt wird
                calendar.OpenAppointment(SpaSample.Selected);
                await Pump(Settling);

                // Then steht die erste Kopfzeile eng in einer Zeile: alle Knöpfe, auch „+ Termin“ mit dem Klappteil, ganz in der Seite links der Leiste
                Control view = window.GetVisualDescendants().OfType<CalendarView>().Single();
                var page = BoundsIn(Named<Grid>(view, "PageMain"), window);
                var panel = BoundsIn(SidePanelOf(window), window);
                Assert.True(panel.Left >= page.Right, $"Die Leiste {panel} steht nicht neben der Seite {page}");
                Assert.True(calendar.IsTightHeader, $"Seite {page.Width:0.#} breit, Kopfzeile nicht eng");
                var row = Named<Grid>(view, "HeaderRow1");
                AssertRowInPage(window, view, row, Math.Min(page.Right, panel.Left), page.Left);

                // Und Titel und kurzes Datum stehen ungekürzt da
                foreach (var text in new[] { Named<TextBlock>(view, "DateTitle"), Named<TextBlock>(view, "DateCompactLine") })
                {
                    var textBox = BoundsIn(text, window);
                    Assert.True(text.IsEffectivelyVisible && textBox.Width > 0, $"{text.Name} fehlt: {textBox}");
                    Assert.DoesNotContain(text.TextLayout.TextLines, l => l.HasCollapsed);
                }

                // When die Suche den Fokus bekommt, Then wird sie breiter und „+ Termin“ bleibt ganz in der Seite
                SaveShot(window, $"kalender-kopf-{width}{(wide ? "-breit" : "")}-{size}-ohne-fokus", "hell");
                var search = Named<SearchField>(view, "SearchBox");
                var narrow = search.Bounds.Width;
                search.Focus();
                await Pump(Settling);
                Assert.True(search.Bounds.Width > narrow + 40, $"Suche mit Fokus {search.Bounds.Width:0.#}, ohne {narrow:0.#}");
                // Handtest T-345: in „Sehr groß“ schnitt die feste Breite von 110 den Platzhalter „Suchen“ ab
                var hint = search.GetVisualDescendants().OfType<TextBlock>().First(t => t.Name == "PART_Placeholder");
                var box = hint.FindAncestorOfType<TextBox>()!;
                var hintEnd = hint.TranslatePoint(new Point(hint.TextLayout.Width, 0), box)!.Value.X;
                var innerEnd = box.Bounds.Width - box.Padding.Right - box.BorderThickness.Right;
                Assert.True(hintEnd <= innerEnd + 0.5, $"Platzhalter endet bei {hintEnd:0.#}, das Feld innen bei {innerEnd:0.#}");
                AssertRowInPage(window, view, row, Math.Min(page.Right, panel.Left), page.Left);
                return calendar;
            });
        }
        finally
        {
            await Session.Dispatch(() =>
            {
                ResetTextSize();
                return Task.FromResult(true);
            }, CancellationToken.None);
        }
    }

    /// <summary>Alle Knöpfe und die Suche der ersten Kopfzeile liegen zwischen <paramref name="left"/> und <paramref name="right"/> und auf einer Linie.</summary>
    private static void AssertRowInPage(Window window, Control view, Grid row, double right, double left)
    {
        var parts = row.GetVisualDescendants().OfType<Control>().Where(c => c.IsEffectivelyVisible && c is Button or SplitButton or SearchField).ToList();
        Assert.Contains(Named<SplitButton>(view, "AppointmentSplit"), parts);
        var middle = BoundsIn(Named<SplitButton>(view, "AppointmentSplit"), window).Center.Y;
        foreach (var part in parts.Where(p => p.TemplatedParent is null))
        {
            var box = BoundsIn(part, window);
            Assert.True(box.Left >= left - 0.5 && box.Right <= right + 0.5, $"{part.Name ?? part.GetType().Name} {box} ragt aus der Seite ({left:0.#} bis {right:0.#})");
            // Der Datumsknopf ist zweizeilig höher und steht mittig in derselben Zeile.
            Assert.True(Math.Abs(box.Center.Y - middle) <= 1.5, $"{part.Name ?? part.GetType().Name} {box} steht nicht in der Zeile von „+ Termin“");
        }
    }

    [Fact]
    public Task Termin_breit_umschalten_haelt_den_markierten_Termin_in_der_rechten_Spalte_im_sichtbaren_Ausschnitt()
    {
        var stub = Api().On($"GET /api/appointments/{SpaSample.Selected.Id}/history", SampleHistory());
        return Render("hell", "termin-breit-scrollt", async (window, main) =>
        {
            // Given ein Termin in der letzten Spalte, den die schmale Leiste noch im Ausschnitt lässt
            window.Width = 1700;
            window.Height = 1009;
            var calendar = await SignedInCalendar(main);
            calendar.OpenAppointment(calendar.Columns[^1].Items.First(i => i.Appointment is not null).Appointment!);
            await Pump(Settling);
            var body = BodyScrollOf(window);
            // Der Termin steht ganz im Ausschnitt, wenn seine Spalte zwischen Versatz und Versatz + Breite liegt
            bool InView() => calendar.MarkedLeft + 8 >= body.Offset.X && calendar.MarkedLeft + calendar.Scale.ColumnWidth <= body.Offset.X + body.Viewport.Width;
            Assert.True(InView(), $"Termin schmal: Spalte {calendar.MarkedLeft}, Versatz {body.Offset.X}, Ausschnitt {body.Viewport.Width}");

            // When die Leiste breit wird und der Ausschnitt um 360 schmaler wird
            calendar.PanelLayout.IsWide = true;
            await Pump(Settling);

            // Then steht der Termin wieder ganz im sichtbaren Ausschnitt
            var viewport = body.Viewport.Width;
            Assert.True(body.Extent.Width > viewport, $"Alle Spalten passen ({body.Extent.Width}, {viewport}): der Test prüft nichts");
            Assert.True(InView(), $"Termin breit: Spalte {calendar.MarkedLeft}, Versatz {body.Offset.X}, Ausschnitt {viewport}");
            return calendar;
        }, stub);
    }

    [Fact]
    public Task Termin_breit_klappt_Kunde_und_Verlauf_auf_normal_zu_derselbe_Termin_behaelt_den_Klappzustand() => Session.Dispatch(async () =>
    {
        var history = $"GET /api/appointments/{SpaSample.Selected.Id}/history";
        var stub = Api().On(history, SampleHistory());
        var calendar = await SignedInCalendar(new MainViewModel(stub.Client(), time: new SampleTime()));
        calendar.OpenAppointment(SpaSample.Selected);
        var panel = calendar.Selected!;
        Assert.False(panel.CustomerSection!.IsOpen || panel.HistorySection.IsOpen);

        // Breit: beide auf, der Verlauf lädt einmal
        calendar.PanelLayout.IsWide = true;
        await Pump();
        Assert.True(panel.CustomerSection.IsOpen && panel.HistorySection.IsOpen);
        Assert.Single(stub.Calls, c => c.Route == history);

        // Der Nutzer klappt den Verlauf breit zu; normal gehen beide zu, wieder breit beide auf
        panel.HistorySection.IsOpen = false;
        calendar.PanelLayout.IsWide = false;
        Assert.False(panel.CustomerSection.IsOpen || panel.HistorySection.IsOpen);
        calendar.PanelLayout.IsWide = true;
        Assert.True(panel.CustomerSection.IsOpen && panel.HistorySection.IsOpen);

        // Normal öffnet der Nutzer den Verlauf; baut sich derselbe Termin neu auf (Live), bleibt er offen und der Kunde zu
        calendar.PanelLayout.IsWide = false;
        panel.HistorySection.IsOpen = true;
        calendar.ApplyLive(SpaSample.Selected with { Note = "Vom anderen Arbeitsplatz", UpdatedAt = SpaSample.Selected.UpdatedAt.AddMinutes(1), Version = SpaSample.Selected.Version + 1 });
        var rebuilt = calendar.Selected!;
        Assert.NotSame(panel, rebuilt);
        Assert.True(rebuilt.HistorySection.IsOpen);
        Assert.False(rebuilt.CustomerSection!.IsOpen);

        // Ein anderer Termin breit geöffnet hat beide auf
        calendar.PanelLayout.IsWide = true;
        rebuilt.HistorySection.IsOpen = false;
        calendar.OpenAppointment(SpaSample.Paying);
        Assert.True(calendar.Selected!.CustomerSection!.IsOpen && calendar.Selected.HistorySection.IsOpen);
        return true;
    }, CancellationToken.None);
}
