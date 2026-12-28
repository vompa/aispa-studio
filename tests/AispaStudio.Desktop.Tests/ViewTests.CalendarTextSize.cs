using AispaStudio.Contracts;
using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>P4b (T-155): der Kalender wächst mit der Schriftstufe; Karten zeigen dieselben Zeilen und schneiden keinen Text ab.</summary>
public sealed partial class ViewTests
{
    private static void ChooseTextSize(MainViewModel main, TextSize size)
    {
        var shell = (ShellViewModel)main.Content!;
        shell.SetTextSizeCommand.Execute(new TextSizeOption(size, "", false));
    }

    private static List<string> CutTexts(Window window) => window.GetVisualDescendants().OfType<TextBlock>()
        .Where(t => t.IsEffectivelyVisible && t.Text is { Length: > 0 } && t.Bounds.Height + 0.5 < t.DesiredSize.Height - t.Margin.Top - t.Margin.Bottom)
        .Select(t => $"„{t.Text}“ {t.Bounds.Height:0.#} statt {t.DesiredSize.Height:0.#}").ToList();

    [Fact]
    public async Task Kalender_in_Sehr_gross_zeigt_dieselben_Zeilen_ohne_abgeschnittenen_Text_und_die_Zeitachse_passt() =>
        await RenderWithTextSize("kalender-sehr-gross", TextSize.ExtraLarge, async (window, calendar, normal) =>
        {
            var factor = TypeScale.LayoutFactor(TextSize.ExtraLarge);
            Assert.Equal(1.3, factor);
            var items = calendar.Columns.SelectMany(c => c.Items).ToList();
            Assert.Equal(normal.Lines.Count, items.Count);
            var changed = items.Where(i => normal.Lines[i.Id] != (i.IsCompact, i.ShowSubtitle)).Select(i => i.Title).ToList();
            Assert.True(changed.Count == 0, "Andere Zeilen als in Normal: " + string.Join("; ", changed));
            var cut = CutTexts(window);
            Assert.True(cut.Count == 0, string.Join("; ", cut));

            // T-443: „überfällig“ steht ganz da, auch auf der Karte ohne Zeile für die Behandlung.
            var overdue = window.GetVisualDescendants().OfType<TextBlock>()
                .Where(t => t.IsEffectivelyVisible && t.Bounds.Height > 0 && t.DataContext is CalendarItem { IsOverdue: true } && t.Text?.Contains("überfällig", StringComparison.Ordinal) == true).ToList();
            Assert.NotEmpty(overdue);
            Assert.All(overdue, t => Assert.False(t.TextLayout.TextLines.Any(line => line.HasCollapsed), $"gekürzt: „{t.Text}“ bei {((CalendarItem)t.DataContext!).Title}"));

            var host = window.GetVisualDescendants().OfType<Panel>().Single(p => p.Name == "Host");
            var labels = window.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible && t.FindAncestorOfType<Controls.AppointmentCard>() is null && calendar.Hours.Any(h => h.Label == t.Text)).ToList();
            Assert.NotEmpty(labels);
            foreach (var label in labels)
            {
                var mark = calendar.Hours.Single(h => h.Label == label.Text);
                var labelCenter = label.TranslatePoint(new Point(0, label.Bounds.Height / 2), window)!.Value.Y;
                var line = host.TranslatePoint(new Point(0, mark.Top), window)!.Value.Y;
                Assert.True(Math.Abs(labelCenter - line) <= 3, $"{label.Text}: Beschriftung bei {labelCenter:0.#}, Linie bei {line:0.#}");
            }
        });

    [Fact]
    public Task Kalender_wechselt_die_Stufe_zur_Laufzeit_und_zeichnet_Minutenhoehe_und_Spaltenbreite_neu() => Render("hell", "kalender-gross", async (window, main) =>
    {
        var calendar = await SignedInCalendar(main);
        try
        {
            // Mit festem Zoom: „Tag einpassen“ richtet sich nach der Fensterhöhe, die mit der Kopfzeile schrumpft.
            calendar.ZoomInCommand.Execute(null);
            await Pump(Settling);
            var (ppm, width, header) = (calendar.Scale.PixelsPerMinute, calendar.Scale.ColumnWidth, calendar.HeaderHeight);
            Assert.Equal(1, calendar.Scale.LayoutFactor);

            ChooseTextSize(main, TextSize.Large);
            await Pump(Settling);
            Assert.Equal(1.15, calendar.Scale.LayoutFactor);
            Assert.Equal(ppm * 1.15, calendar.Scale.PixelsPerMinute, 6);
            Assert.True(calendar.Scale.ColumnWidth >= 160 * 1.15, $"Spalte {calendar.Scale.ColumnWidth} schmaler als die Mindestbreite {160 * 1.15}");
            Assert.Equal(header * 1.15, calendar.HeaderHeight, 6);
            var spacing = calendar.Hours[1].Top - calendar.Hours[0].Top;
            Assert.Equal(60 * calendar.Scale.PixelsPerMinute, spacing, 6);
            SaveShot(window, "kalender-gross", "hell");

            ChooseTextSize(main, TextSize.Normal);
            await Pump(Settling);
            Assert.Equal((ppm, width, header), (calendar.Scale.PixelsPerMinute, calendar.Scale.ColumnWidth, calendar.HeaderHeight));
        }
        finally
        {
            ResetTextSize();
        }

        return calendar;
    });

    // Handtest vom 30.11.2026: Sobald das Raster senkrecht rollt, nahm die senkrechte Rollleiste den Spalten 16 Pixel und der Kalender rollte auch waagrecht, obwohl alle Personen passen.
    [Fact]
    public Task Teamansicht_rollt_nicht_waagrecht_wenn_alle_Spalten_passen_auch_mit_senkrechter_Rollleiste() => Render("hell", "kalender-team-ohne-querrollen", async (window, main) =>
    {
        var calendar = await SignedInCalendar(main);
        await Pump();
        await Pump(Settling);
        var body = BodyScrollOf(window);
        Assert.True(body.Extent.Width <= body.Viewport.Width + 0.5, $"Eingepasst: Inhalt {body.Extent.Width:0.#} breiter als sichtbar {body.Viewport.Width:0.#}");
        // Eingepasst bleibt unter dem Raster Platz für die Rollleiste frei; die Zeitleiste darf deshalb nicht in die Mitte rutschen.
        var host = window.GetVisualDescendants().OfType<Panel>().Single(p => p.Name == "Host");
        foreach (var label in window.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible && t.FindAncestorOfType<Controls.AppointmentCard>() is null && calendar.Hours.Any(h => h.Label == t.Text)))
        {
            var labelCenter = label.TranslatePoint(new Point(0, label.Bounds.Height / 2), window)!.Value.Y;
            var line = host.TranslatePoint(new Point(0, calendar.Hours.Single(h => h.Label == label.Text).Top), window)!.Value.Y;
            Assert.True(Math.Abs(labelCenter - line) <= 3, $"{label.Text}: Beschriftung bei {labelCenter:0.#}, Linie bei {line:0.#}");
        }

        calendar.ZoomInCommand.Execute(null);
        calendar.ZoomInCommand.Execute(null);
        await Pump(Settling);
        Assert.True(body.Extent.Height > body.Viewport.Height, "Das Raster rollt nach dem Vergrößern nicht senkrecht");
        Assert.True(calendar.Scale.ColumnWidth > 160, $"Die Spalten stehen auf der Mindestbreite ({calendar.Scale.ColumnWidth})");
        Assert.True(body.Extent.Width <= body.Viewport.Width + 0.5, $"Vergrößert: Inhalt {body.Extent.Width:0.#} breiter als sichtbar {body.Viewport.Width:0.#}");
        return calendar;
    });

    // Handtest T-345 vom 20.12.2026: In „Sehr groß“ schnitt die feste Zeitspalte die Uhrzeit ab („16:30–17:“).
    [Fact]
    public async Task Freie_Zeit_zeigt_die_Uhrzeit_in_Sehr_gross_ganz_und_alle_Zeilen_buendig()
    {
        try
        {
            await Render("hell", "freie-zeit-sehr-gross", async (window, main) =>
            {
                var calendar = await SignedInCalendar(main);
                ChooseTextSize(main, TextSize.ExtraLarge);
                await Pump(Settling);
                Assert.True(calendar.HandleKey(Key.N, KeyModifiers.Control));
                calendar.FreeTime!.Treatment = calendar.FreeTime.Treatments.First(t => t.Id == SpaSample.Treatments[1].Id);
                await Pump(Settling);
                var list = Named<ListBox>(window, "FreeTimeList");
                var rows = list.GetVisualDescendants().OfType<ListBoxItem>().Where(i => i.IsEffectivelyVisible && i.DataContext is FreeSlotRow).ToList();
                Assert.True(rows.Count >= 2, $"Nur {rows.Count} freie Zeiten sichtbar");
                var starts = new List<double>();
                foreach (var row in rows)
                {
                    var slot = (FreeSlotRow)row.DataContext!;
                    var texts = row.GetVisualDescendants().OfType<TextBlock>().ToList();
                    var time = texts.Single(t => t.Text == slot.Time);
                    Assert.True(time.TextLayout.Width <= time.Bounds.Width + 0.5, $"{slot.Time}: braucht {time.TextLayout.Width:0.#}, hat {time.Bounds.Width:0.#}");
                    starts.Add(texts.First(t => t.Text == slot.Who).TranslatePoint(new Point(0, 0), row)!.Value.X);
                }

                Assert.True(starts.Max() - starts.Min() < 0.5, "Die Namen stehen nicht bündig: " + string.Join(", ", starts.Select(s => $"{s:0.#}")));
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

    private sealed record NormalLines(Dictionary<Guid, (bool IsCompact, bool ShowSubtitle)> Lines);

    private static async Task RenderWithTextSize(string name, TextSize size, Func<Window, CalendarViewModel, NormalLines, Task> check)
    {
        try
        {
            await Render("hell", name, async (window, main) =>
            {
                var calendar = await SignedInCalendar(main);
                calendar.ZoomInCommand.Execute(null);
                await Pump(Settling);
                var normal = new NormalLines(calendar.Columns.SelectMany(c => c.Items).ToDictionary(i => i.Id, i => (i.IsCompact, i.ShowSubtitle)));
                ChooseTextSize(main, size);
                await Pump(Settling);
                await check(window, calendar, normal);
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
}
