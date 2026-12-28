using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.ViewModels;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>T-525: Auf der Terminkarte läuft keine Linie des Einwirkzeit-Bands durch den Text, und die Uhrzeit ist ganz da oder ganz weg.</summary>
public sealed partial class ViewTests
{
    [Theory]
    [MemberData(nameof(ImageThemes))]
    public Task Keine_Linie_des_Einwirkzeit_Bands_laeuft_durch_eine_Textzeile(string theme)
    {
        // Der Fall aus dem Handtest: 60 Minuten, das Band ab Minute 25 für 10 Minuten liegt ganz hinter Behandlung und Uhrzeit.
        var day = SpaSample.CalendarDay();
        var facial = day.Appointments.Single(a => a.EmployeeId == SpaSample.Sophie.Id && a.Start == SpaSample.At(13, 30));
        day = day with
        {
            Appointments = [.. day.Appointments.Select(a => a.Id == facial.Id ? a with
            {
                End = a.Start.AddMinutes(60), BlockedFrom = a.Start, BlockedUntil = a.Start.AddMinutes(60),
                PreparationMinutes = 0, FollowUpMinutes = 0, HandsOnMinutes = 25, ProcessingMinutes = 10,
            }
            : a)],
        };

        return Render(theme, "kalender-band-ohne-linie-im-text", async (window, main) =>
        {
            var calendar = await SignedInCalendar(main);
            await Pump();
            while (calendar.Scale.PixelsPerMinute < 1.2)
            {
                calendar.ZoomInCommand.Execute(null);
            }

            await Pump(Settling);
            var band = Assert.Single(window.GetVisualDescendants().OfType<Border>(), b => b.Classes.Contains("processing") && b.IsEffectivelyVisible);
            var card = band.FindAncestorOfType<AppointmentCard>()!;
            var box = BoundsIn(band, window);
            var lines = new[] { (Thickness: band.BorderThickness.Top, Y: box.Top), (Thickness: band.BorderThickness.Bottom, Y: box.Bottom - 1) };
            var texts = card.GetVisualDescendants().OfType<TextBlock>()
                .Where(t => t.IsEffectivelyVisible && t.Bounds.Height > 0 && !band.IsVisualAncestorOf(t))
                .Select(t => BoundsIn(t, window)).ToList();
            Assert.NotEmpty(texts);
            foreach (var line in lines.Where(l => l.Thickness > 0))
            {
                Assert.DoesNotContain(texts, t => line.Y + 1 > t.Top && line.Y < t.Bottom);
            }

            return calendar;
        }, Api().On($"GET /api/locations/{SpaSample.LocationId}/calendar?date=2026-10-19", day));
    }

    [Fact]
    public async Task Die_Uhrzeit_auf_schmalen_Karten_ist_ganz_da_oder_ganz_weg()
    {
        var day = SpaSample.CalendarDay();
        var template = day.Appointments[0];
        var start = SpaSample.At(12, 0);
        var couple = new[] { ("Manuel Schmid", SpaSample.Sophie.Id), ("Sarah Schuster", SpaSample.Lena.Id) }.Select(guest => template with
        {
            Id = Guid.NewGuid(),
            Status = AppointmentStatus.Booked,
            CustomerId = Guid.NewGuid(),
            CustomerName = guest.Item1,
            EmployeeId = guest.Item2,
            RoomId = SpaSample.Cedar.Id,
            Start = start,
            End = start.AddMinutes(50),
            BlockedFrom = start,
            BlockedUntil = start.AddMinutes(50),
        }).ToList();
        day = day with { Appointments = [.. couple] };

        try
        {
            await Render("hell", "kalender-paarraum-uhrzeit", async (window, main) =>
            {
                var calendar = await SignedInCalendar(main);
                calendar.ByRoom = true;
                await Pump(Settling);
                Assert.True(calendar.HandleKey(Key.OemPeriod, KeyModifiers.None));
                await Pump(Settling);
                var failures = new List<string>();
                foreach (var size in new[] { TextSize.Normal, TextSize.Large, TextSize.ExtraLarge })
                {
                    ChooseTextSize(main, size);
                    await Pump(Settling);
                    for (var i = 0; i < 12; i++)
                    {
                        calendar.ZoomOutCommand.Execute(null);
                    }

                    var narrow = 0;
                    for (var step = 0; step < 12; step++)
                    {
                        await Pump();
                        foreach (var card in window.GetVisualDescendants().OfType<AppointmentCard>().Where(c => c.IsEffectivelyVisible))
                        {
                            if (card.DataContext is not CalendarItem { LaneCount: 2, IsCompact: false } item)
                            {
                                continue;
                            }

                            // Die Spanne oder, auf schmalen Karten, der Beginn; die nicht gezeigte Fassung hat keine Höhe.
                            var times = card.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible && (t.Text == item.MetaTime || t.Text == item.MetaStart)).ToList();
                            var time = times.FirstOrDefault(t => t.Bounds.Height > 0) ?? times[0];
                            var bottom = time.TranslatePoint(new Point(0, time.Bounds.Height), card)!.Value.Y;
                            var gone = time.Bounds.Height < 0.5;
                            var whole = time.Bounds.Height + 0.5 >= time.TextLayout.Height && time.Bounds.Width + 0.5 >= time.TextLayout.Width
                                && bottom <= card.Bounds.Height + 0.5;
                            var mustShow = item.Height >= 45 * item.LayoutFactor;
                            if (!(whole && !gone) && (mustShow || !gone))
                            {
                                failures.Add($"{size} {item.Title}: Karte {card.Bounds.Height:0.#}, Uhrzeit {time.Bounds.Height:0.#} bis {bottom:0.#}");
                            }

                            narrow += item.Height >= 62 * item.LayoutFactor && item.Height < 80 * item.LayoutFactor ? 1 : 0;
                        }

                        calendar.ZoomInCommand.Execute(null);
                    }

                    Assert.True(narrow > 0, $"{size}: keine Karte zwischen 62 und 80 gemessen");
                }

                Assert.True(failures.Count == 0, string.Join("; ", failures.Distinct()));

                // Für das Bild: Normal mit der Kartenhöhe aus dem Handtest.
                ChooseTextSize(main, TextSize.Normal);
                for (var i = 0; i < 12; i++)
                {
                    calendar.ZoomOutCommand.Execute(null);
                }

                while (calendar.Scale.PixelsPerMinute < 1.3)
                {
                    calendar.ZoomInCommand.Execute(null);
                }

                await Pump(Settling);
                Application.Current!.RequestedThemeVariant = ThemeVariant.Dark;
                await Pump(Settling);
                SaveShot(window, "kalender-paarraum-uhrzeit", "dunkel");
                Application.Current!.RequestedThemeVariant = ThemeVariant.Light;
                await Pump(Settling);
                return calendar;
            }, Api().On($"GET /api/locations/{SpaSample.LocationId}/resources", SpaSample.ResourcesWithCoupleRoom)
                .On($"GET /api/locations/{SpaSample.LocationId}/calendar?date=2026-10-19", day));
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
