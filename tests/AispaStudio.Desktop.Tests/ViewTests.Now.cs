using AispaStudio.Contracts;
using AispaStudio.Desktop.ViewModels;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>Leiste „Jetzt“ (T-526): Bilder in den verlangten Größen; ein Eintrag behält beim Gruppenwechsel Fokus und Rollstand.</summary>
public sealed partial class ViewTests
{
    /// <summary>Montag 14:05 Ortszeit, verstellbar.</summary>
    private sealed class NowTime : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = SpaSample.At(14, 5);

        public override DateTimeOffset GetUtcNow() => Now;

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.FindSystemTimeZoneById("Europe/Vienna");

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) =>
            dueTime >= ToastState.Duration ? new SampleTime().CreateTimer(callback, state, dueTime, period) : base.CreateTimer(callback, state, dueTime, period);
    }

    private static readonly Guid NowRunningId = Guid.NewGuid();

    private static CalendarDay NowDay()
    {
        var day = SpaSample.CalendarDay();
        AppointmentDto A(int hour, int minute, int length, EmployeeDto who, RoomDto room, string guest, AppointmentStatus status, DateTimeOffset? started = null) =>
            day.Appointments[0] with
            {
                Id = Guid.NewGuid(),
                CustomerId = Guid.NewGuid(),
                CustomerName = guest,
                EmployeeId = who.Id,
                RoomId = room.Id,
                Start = SpaSample.At(hour, minute),
                End = SpaSample.At(hour, minute).AddMinutes(length),
                BlockedFrom = SpaSample.At(hour, minute),
                BlockedUntil = SpaSample.At(hour, minute).AddMinutes(length),
                Status = status,
                StartedAt = started,
                Note = null,
            };
        const AppointmentStatus Booked = AppointmentStatus.Booked, Here = AppointmentStatus.CheckedIn, Done = AppointmentStatus.Completed;
        return day with
        {
            Blocks = [],
            Appointments =
            [
                A(9, 0, 60, SpaSample.Lena, SpaSample.Lavender, "Karin Lang", Done),
                A(9, 30, 60, SpaSample.Sophie, SpaSample.Cabin, "Ida Moser", Done),
                A(11, 0, 50, SpaSample.Elif, SpaSample.Cedar, "Lukas Berger", Done),
                A(13, 50, 50, SpaSample.Siriporn, SpaSample.Lotus, "Maximiliane Freifrau von Hohenberg-Seidenschwarz", Booked) with { LateMinutes = 10 },
                A(14, 0, 45, SpaSample.Lena, SpaSample.Lavender, "Zeynep Hofer", Booked),
                A(13, 0, 60, SpaSample.Elif, SpaSample.Cabin, "Christian Steiner", Here, SpaSample.At(13, 0)),
                A(14, 0, 50, SpaSample.Elif, SpaSample.Cabin, "Manuel Schmid", Here),
                A(13, 15, 60, SpaSample.Lena, SpaSample.Cedar, "Jasmin Baumgartner", Here),
                A(13, 45, 45, SpaSample.Marco, SpaSample.Lavender, "Giulia Mayr", Here, SpaSample.At(13, 45)) with { Id = NowRunningId },
                A(13, 40, 45, SpaSample.Sophie, SpaSample.Lotus, "Sissi Huber", Here, SpaSample.At(13, 48)),
                A(13, 0, 100, SpaSample.Malee, SpaSample.Hamam, "Melanie Moser", Here, SpaSample.At(13, 0)) with { HandsOnMinutes = 30, ProcessingMinutes = 45 },
                A(14, 30, 50, SpaSample.Siriporn, SpaSample.Thai, "Sabine Maier", Here),
                A(14, 30, 50, SpaSample.Sophie, SpaSample.Lotus, "Giulia Pichler", Booked),
                A(14, 45, 60, SpaSample.Elif, SpaSample.Cedar, "Clara Fischer", Booked),
                A(16, 0, 60, SpaSample.Marco, SpaSample.Lotus, "David Koller", Booked),
            ],
            RoomCare = new([new RoomCareTaskDto(Guid.NewGuid(), [], SpaSample.Thai.Id, SpaSample.Thai.Name, "Thai-Raum pflegen", SpaSample.At(13, 45), SpaSample.At(14, 0),
                SpaSample.Malee.Id, RoomCareState.Open, null, null)], []),
        };
    }

    private static StubApi NowApi() => Api().On($"GET /api/locations/{SpaSample.LocationId}/calendar?date=2026-10-19", NowDay());

    private static async Task<(CalendarViewModel Calendar, NowPanelViewModel Panel)> OpenNow(MainViewModel main)
    {
        var calendar = await SignedInCalendar(main);
        await Pump();
        calendar.ToggleNowCommand.Execute(null);
        await Pump(Settling);
        return (calendar, calendar.NowPanel!);
    }

    [Theory]
    [InlineData("hell", 1920, 1080, TextSize.Normal)]
    [InlineData("dunkel", 1920, 1080, TextSize.Normal)]
    [InlineData("hell", 1100, 680, TextSize.Normal)]
    [InlineData("dunkel", 1100, 680, TextSize.Normal)]
    [InlineData("hell", 1920, 1080, TextSize.ExtraLarge)]
    [InlineData("dunkel", 1920, 1080, TextSize.ExtraLarge)]
    public Task Jetzt_zeigt_alle_Gruppen(string theme, int width, int height, TextSize size)
    {
        var name = $"jetzt-{width}x{height}{(size == TextSize.Normal ? "" : "-sehr-gross")}";
        // Das Bild am Ende von Render entstünde nach dem Zurücksetzen der Schrift; die Bilder hier entstehen davor.
        return Render(theme, "jetzt-ende", async (window, main) =>
        {
            (window.Width, window.Height) = (width, height);
            try
            {
                var (calendar, panel) = await OpenNow(main);
                if (size != TextSize.Normal)
                {
                    ChooseTextSize(main, size);
                    await Pump(Settling);
                }

                Assert.Equal((4, 4, 1, 2, 1), (panel.Overdue.Count, panel.InTreatment.Count, panel.Waiting.Count, panel.Coming.Count, panel.Later.Rows.Count));
                Assert.Equal(width < 1500 ? calendar.NowChip : "Jetzt · 4 in Behandlung · 1 wartet · 4 überfällig", calendar.NowChip);
                Assert.Equal("Stand 14:05 · 15 Termine, 3 erledigt", panel.PanelSubtitle);
                var scroll = window.GetVisualDescendants().OfType<ScrollViewer>().First(s => s.Name == "PanelScroll");
                Assert.True(scroll.Extent.Width <= scroll.Viewport.Width + 0.5, "Die Leiste rollt nicht quer.");

                // Zweites Bild: alles aufgeklappt, ans Ende gerollt (Kommt, Räume, Tag).
                SaveShot(window, name, theme);
                panel.Coming.IsOpen = panel.Rooms.IsOpen = panel.IsDayOpen = true;
                await Pump(Settling);
                scroll.Offset = new Vector(0, Math.Max(0, scroll.Extent.Height - scroll.Viewport.Height));
                await Pump(Settling);
                SaveShot(window, name + "-unten", theme);
                // Drittes Bild: „Kommt“ aufgeklappt.
                scroll.Offset = default;
                panel.Rooms.IsOpen = panel.IsDayOpen = false;
                await Pump(Settling);
                window.GetVisualDescendants().OfType<Control>().First(c => c.Name == "ComingGroup").BringIntoView();
                await Pump(Settling);
                SaveShot(window, name + "-kommt", theme);
                scroll.Offset = default;
                panel.Coming.IsOpen = false;
                // Viertes Bild: das Raster ohne Leiste, mit den Texten auf den Karten.
                calendar.ToggleNowCommand.Execute(null);
                await Pump(Settling);
                SaveShot(window, name + "-raster", theme);
                return calendar;
            }
            finally
            {
                ResetTextSize();
            }
        }, NowApi(), time: new NowTime());
    }

    [Theory]
    [InlineData(1920, 1080, true)]
    [InlineData(1100, 680, false)]
    public Task Ueberzogene_Karten_zeigen_ihren_Status_ganz(int width, int height, bool withPanel) =>
        Render("hell", $"karten-status-{width}", async (window, main) =>
        {
            (window.Width, window.Height) = (width, height);
            var calendar = await SignedInCalendar(main);
            await Pump();
            if (withPanel)
            {
                calendar.ToggleNowCommand.Execute(null);
            }

            await Pump(Settling);
            var cards = window.GetVisualDescendants().OfType<Controls.AppointmentCard>()
                .Where(c => c.IsEffectivelyVisible && c.DataContext is CalendarItem { IsWarned: true }).ToList();
            var failures = cards.Where(card => !card.GetVisualDescendants().OfType<TextBlock>().Any(t => t.IsEffectivelyVisible && IsWholeStatus(t, card))
                    && !card.GetVisualDescendants().OfType<Controls.Icon>().Any(i => i.IsEffectivelyVisible && IsStatusIcon(i, card)))
                .Select(card => $"{((CalendarItem)card.DataContext!).Title}: {card.Bounds.Width:0} × {card.Bounds.Height:0}").ToList();
            Assert.True(failures.Count == 0, string.Join("; ", failures));
            Assert.True(!withPanel || cards.Count == 4, $"{cards.Count} überzogene Karten");
            return calendar;
        }, NowApi(), time: new NowTime());

    private static bool IsStatusIcon(Controls.Icon icon, Control card) =>
        icon.Classes.Contains("warnicon") && AutomationProperties.GetName(icon) is { Length: > 0 }
        && icon.TranslatePoint(new Point(icon.Bounds.Width, icon.Bounds.Height), card) is { } end
        && icon.Bounds.Width > 0 && end.X <= card.Bounds.Width + 0.5 && end.Y <= card.Bounds.Height + 0.5;

    private static bool IsWholeStatus(TextBlock text, Control card) =>
        text.Text is { } value && (value.Contains("überfällig") || value.Contains(" Min. über") || value.Contains("wartet "))
        && text.Bounds.Height > 0 && text.Bounds.Height + 0.5 >= text.TextLayout.Height && text.Bounds.Width + 0.5 >= text.TextLayout.Width
        && !text.TextLayout.TextLines.Any(line => line.HasCollapsed)
        && text.TranslatePoint(new Point(text.TextLayout.Width, text.Bounds.Height), card) is { } end
        && end.X <= card.Bounds.Width + 0.5 && end.Y <= card.Bounds.Height + 0.5;

    [Theory]
    [InlineData("uhr")]
    [InlineData("abruf")]
    [InlineData("kopf")]
    [InlineData("hilfe")]
    public Task Jetzt_Tasten_treffen_keinen_anderen_Gast_wenn_die_fokussierte_Karte_verschwindet(string cause)
    {
        var time = new NowTime();
        var day = NowDay();
        var api = Api().On($"GET /api/locations/{SpaSample.LocationId}/calendar?date=2026-10-19", day);
        return Render("hell", "jetzt-fokus-weg", async (window, main) =>
        {
            var (calendar, _) = await OpenNow(main);
            var all = calendar.Columns.SelectMany(c => c.Items).Select(i => i.Appointment).OfType<AppointmentDto>().ToList();
            var david = all.Single(a => a.CustomerName == "David Koller");
            var zeynep = all.Single(a => a.CustomerName == "Zeynep Hofer");

            // David wurde vorher angesehen und wieder geschlossen: Er bleibt im Kalender markiert. Leert sich „Kommt“, ist es ein überfälliger Gast, denn David kommt erst.
            var marked = cause == "kopf" ? all.Single(a => a.Id == calendar.NowPanel!.Overdue.Rows.First(r => r.Data.CanCheckIn).Id) : david;
            calendar.OpenAppointment(marked);
            await Pump(Settling);
            window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            await Pump(Settling);
            var view = window.GetVisualDescendants().OfType<Views.NowPanelView>().Single(x => x.IsEffectivelyVisible);
            Control target = cause switch
            {
                "kopf" => view.GetVisualDescendants().OfType<Control>().Single(c => c.Name == "ComingHeader"),
                "hilfe" => view.GetVisualDescendants().OfType<Controls.HelpButton>().First(c => c.IsEffectivelyVisible),
                _ => view.GetVisualDescendants().OfType<Button>().Single(b => b.Classes.Contains("messagecard") && b.DataContext is NowRow row && row.Id == zeynep.Id),
            };
            Assert.True(target.Focus());
            await Pump();
            if (cause is "kopf" or "hilfe")
            {
                // Die Gruppe mit dem fokussierten Kopf oder Fragezeichen leert sich.
                foreach (var gone in day.Appointments.Where(a => a.Id != marked.Id && (cause == "kopf"
                    ? a.Status == AppointmentStatus.Booked
                    : a.Status == AppointmentStatus.CheckedIn || a.Id == zeynep.Id)))
                {
                    calendar.ApplyLive(gone with { Status = cause == "kopf" ? AppointmentStatus.CheckedIn : AppointmentStatus.Cancelled, UpdatedAt = gone.UpdatedAt.AddMinutes(5) });
                }

                await Pump(Settling);
                Assert.False(target.IsEffectivelyVisible);
            }
            else if (cause == "uhr")
            {
                time.Now = SpaSample.At(14, 45);
                calendar.Tick();
            }
            else
            {
                calendar.ApplyLive(zeynep with { LateMinutes = 30, UpdatedAt = zeynep.UpdatedAt.AddMinutes(5) });
            }

            await Pump(Settling);
            foreach (var key in new[] { PhysicalKey.E, PhysicalKey.Enter })
            {
                window.KeyPressQwerty(key, RawInputModifiers.None);
                await Pump(Settling);
            }

            Assert.DoesNotContain(api.Calls, c => c.Route.StartsWith("POST /api/appointments", StringComparison.Ordinal));
            Assert.Null(calendar.Selected);
            Assert.IsType<Views.NowPanelView>(window.FocusManager!.GetFocusedElement());
            window.KeyPressQwerty(PhysicalKey.ArrowDown, RawInputModifiers.None);
            await Pump(Settling);
            Assert.IsType<NowRow>(Assert.IsType<Button>(window.FocusManager!.GetFocusedElement()).DataContext);
            return calendar;
        }, api, time: time);
    }

    [Fact]
    public Task Jetzt_Knopf_meldet_Screenreadern_offen_und_zu() => Render("hell", "jetzt-knopf-peer", async (window, main) =>
    {
        var (calendar, _) = await OpenNow(main);
        var chip = Named<Button>(window, "HeadNow");
        var toggle = Assert.IsAssignableFrom<IToggleProvider>(ControlAutomationPeer.CreatePeerForElement(chip));
        Assert.Equal(ToggleState.On, toggle.ToggleState);

        // Betätigt wird mit der Leertaste, nicht mit dem Zeiger: Nach dem Auf- und Zuklappen der Leiste rückt der Knopf erst mit deren Bewegung an seinen neuen Platz.
        async Task Press()
        {
            Assert.True(chip.Focus());
            window.KeyPressQwerty(PhysicalKey.Space, RawInputModifiers.None);
            window.KeyReleaseQwerty(PhysicalKey.Space, RawInputModifiers.None);
            await Pump(Settling);
        }

        await Press();
        Assert.False(calendar.IsNowOpen);
        Assert.Equal(ToggleState.Off, toggle.ToggleState);

        toggle.Toggle();
        await Pump(Settling);
        Assert.True(calendar.IsNowOpen);
        Assert.Equal(ToggleState.On, toggle.ToggleState);

        // Auch nach dem Umschalten per Screenreader schließt und öffnet der Knopf.
        foreach (var open in (bool[])[false, true])
        {
            await Press();
            Assert.Equal(open, calendar.IsNowOpen);
            Assert.Equal(open ? ToggleState.On : ToggleState.Off, toggle.ToggleState);
        }

        return calendar;
    }, NowApi(), time: new NowTime());

    [Fact]
    public Task Jetzt_F6_fuehrt_auf_die_erste_Karte() => Render("hell", "jetzt-f6", async (window, main) =>
    {
        var (calendar, panel) = await OpenNow(main);
        // Der Bereich, in dem die Leiste steht.
        var region = Controls.RegionNavigation.RegionsOf(window).Last(r => r.GetVisualDescendants().OfType<Views.NowPanelView>().Any());
        for (var i = 0; i < 8; i++)
        {
            window.KeyPressQwerty(PhysicalKey.F6, RawInputModifiers.None);
            await Pump(Settling);
            if (window.FocusManager!.GetFocusedElement() is Visual focused && region.IsVisualAncestorOf(focused))
            {
                break;
            }
        }

        var card = Assert.IsType<Button>(window.FocusManager!.GetFocusedElement());
        Assert.Contains("messagecard", card.Classes);
        Assert.Same(panel.Overdue.Rows[0], card.DataContext);
        return calendar;
    }, NowApi(), time: new NowTime());

    [Fact]
    public Task Jetzt_haelt_Fokus_und_Rollstand_wenn_ein_Eintrag_die_Gruppe_wechselt()
    {
        var time = new NowTime();
        return Render("hell", "jetzt-fokus", async (window, main) =>
        {
            var (calendar, panel) = await OpenNow(main);
            var row = panel.InTreatment.Rows.Single(r => r.Id == NowRunningId);
            var card = window.GetVisualDescendants().OfType<Button>().Single(b => b.Classes.Contains("messagecard") && b.DataContext == row);
            card.Focus();
            var scroll = window.GetVisualDescendants().OfType<ScrollViewer>().First(s => s.Name == "PanelScroll");
            scroll.Offset = new Vector(0, 100);
            await Pump();

            time.Now = SpaSample.At(14, 32);
            calendar.Tick();
            await Pump(Settling);

            Assert.Contains(panel.Overdue.Rows, r => r.Id == NowRunningId);
            var focused = Assert.IsType<Button>(window.FocusManager!.GetFocusedElement());
            Assert.Equal(NowRunningId, Assert.IsType<NowRow>(focused.DataContext).Id);
            Assert.Equal(100, scroll.Offset.Y);
            return calendar;
        }, NowApi(), time: time);
    }
}
