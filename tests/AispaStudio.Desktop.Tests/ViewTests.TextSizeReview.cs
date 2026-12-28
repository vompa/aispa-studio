using System.Globalization;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.ViewModels;
using AispaStudio.Desktop.ViewModels.Pos;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>P8b (T-155): Befunde der Rollen-Reviewer zu den Schriftstufen (Terminkarte, Rollleiste, Pflichtberichte, Kassa).</summary>
public sealed partial class ViewTests
{
    [Fact]
    public Task Kalender_in_Sehr_gross_kuerzt_die_Uhrzeit_der_Terminkarte_nie() =>
        RenderWithTextSize("kalender-sehr-gross-uhrzeit", TextSize.ExtraLarge, (window, calendar, _) =>
        {
            var items = calendar.Columns.SelectMany(c => c.Items).Where(i => !i.IsCompact).ToList();
            var clipped = new List<string>();
            foreach (var item in items)
            {
                var blocks = window.GetVisualDescendants().OfType<TextBlock>()
                    .Where(t => Equals(t.DataContext, item) && t.IsEffectivelyVisible && t.Text is { Length: > 0 } && t.Text.Contains(item.TimeText, StringComparison.Ordinal));
                clipped.AddRange(blocks.Where(t => t.Bounds.Width + 1 < NaturalWidth(t)).Select(t => $"„{t.Text}“ {t.Bounds.Width:0.#} statt {NaturalWidth(t):0.#}"));
            }

            Assert.NotEmpty(items);
            Assert.True(clipped.Count == 0, "Uhrzeit gekürzt: " + string.Join("; ", clipped));
            return Task.CompletedTask;
        });

    [Fact]
    public Task Kalender_zeigt_die_waagrechte_Rollleiste_dauerhaft_sobald_eine_Spalte_ueberragt() => Render("hell", "kalender-rollleiste-sichtbar", async (window, main) =>
    {
        var calendar = await NarrowCalendar(window, main);
        var body = BodyScrollOf(window);
        Assert.True(body.Extent.Width > body.Viewport.Width, "Es ragt keine Spalte über");
        var bar = body.GetVisualDescendants().OfType<ScrollBar>().Single(b => b.Orientation == Orientation.Horizontal);
        Assert.False(ScrollViewer.GetAllowAutoHide(body), "Die Leiste blendet sich aus");
        Assert.True(bar.IsEffectivelyVisible && bar.Bounds.Height > 0, "Die waagrechte Leiste ist nicht sichtbar");
        return calendar;
    }, NoteApi(ResourceKind.Employee, SpaSample.Sophie.Id));

    [Theory]
    [InlineData(1100, 680)]
    public Task Pflichtberichte_Ueberschrift_und_Datumsfeld_ueberlappen_sich_nicht(double width, double height) => Render("hell", $"pflichtberichte-kopf-{width}", async (window, main) =>
    {
        var (shell, _) = await OpenReports(window, main, ReportsViewModel.ManagementTab);
        await SetWindowSize(window, width, height);
        var section = Named<Control>(window, "ReportComplianceSection");
        section.BringIntoView();
        await Pump(Settling);
        var heading = section.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Text == "Pflichtberichte");
        var date = Named<DateField>(window, "ReportComplianceDateField");
        var (a, b) = (InWindow(window, heading), InWindow(window, date));
        Assert.False(a.Intersects(b), $"Überschrift {a} überlappt das Datumsfeld {b}");
        return shell.AdminPage;
    }, DashboardApi());

    [Theory]
    [InlineData(TextSize.Normal)]
    [InlineData(TextSize.ExtraLarge)]
    public async Task Kassa_Rabatt_und_Entfernen_einer_Position_sind_gross_genug_und_haben_Abstand(TextSize size)
    {
        try
        {
            await Render("hell", $"kassa-positionen-{size}", async (window, main) =>
            {
                await SignedInCalendar(main);
                var shell = (ShellViewModel)main.Content!;
                await shell.CheckoutAsync(SpaSample.Paying);
                ChooseTextSize(main, size);
                await Pump(Settling);
                await Pump(Settling);
                var buttons = window.GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible).ToList();
                var discount = buttons.First(b => ToolTip.GetTip(b) as string == "Rabatt auf diese Position");
                var remove = buttons.First(b => ToolTip.GetTip(b) as string == "Position entfernen");
                var minimum = Math.Max(32, SizeOf(discount, "ControlMinHeight"));
                Assert.All(new[] { discount, remove }, b => Assert.True(b.Bounds.Width >= minimum && b.Bounds.Height >= minimum, $"{ToolTip.GetTip(b)}: {b.Bounds.Width:0.#} × {b.Bounds.Height:0.#}, mindestens {minimum}"));
                var (left, right) = (InWindow(window, discount), InWindow(window, remove));
                Assert.True(right.Left - left.Right >= 8, $"Abstand {right.Left - left.Right:0.#} zwischen Rabatt und Entfernen");
                SaveShot(window, $"kassa-positionen-{size}", "hell");

                // „Heute abzurechnen“ als Zeile: Überschrift und Zähler laufen bei keiner Breite des Umschalters unter seinen Text.
                var page = window.GetVisualDescendants().OfType<AispaStudio.Desktop.Views.PosView>().First();
                foreach (var open in Enumerable.Range(0, 2).Select(i => i == 1))
                {
                    shell.Pos.IsDayListOpen = open;
                    await Pump(Settling);
                    var row = Named<Control>(page, "DayRow");
                    var pill = InWindow(window, (Control)Named<TextBlock>(page, "DayRowCount").Parent!);
                    var title = InWindow(window, row.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Text == "Heute abzurechnen"));
                    var toggle = InWindow(window, row.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Text == shell.Pos.DayListToggleText));
                    Assert.False(title.Intersects(toggle), $"Überschrift {title} unter „{shell.Pos.DayListToggleText}“ {toggle}");
                    Assert.False(pill.Intersects(toggle), $"Zähler {pill} unter „{shell.Pos.DayListToggleText}“ {toggle}");
                    if (size == TextSize.Normal)
                    {
                        Assert.True(pill.Left >= title.Right && pill.Top < title.Bottom, $"Zähler {pill} nicht neben der Überschrift {title}");
                    }

                    SaveShot(window, $"kassa-tagesliste-{size}-{(open ? "offen" : "zu")}", "hell");
                }

                return shell;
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

    [Theory]
    [InlineData(TextSize.Normal)]
    [InlineData(TextSize.ExtraLarge)]
    public async Task Kassa_Datumsfeld_Einzuloesen_bis_zeigt_den_Platzhalter_in_jeder_Stufe_ganz(TextSize size)
    {
        try
        {
            await Render("hell", $"kassa-datumsfeld-{size}", async (window, main) =>
            {
                var (page, shell) = await OpenCheckoutAt1280(window, main, salesOpen: true, width: 1600);
                shell.Pos.ArticlePanel.SelectedTab = PosArticleTab.Vouchers;
                ChooseTextSize(main, size);
                await Pump(Settling);
                await Pump(Settling);
                var field = Named<Control>(page, "SalesColumn").GetVisualDescendants().OfType<DateField>().First();
                var placeholder = new FormattedText(field.PlaceholderText!, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                    new Typeface(field.FontFamily, field.FontStyle, field.FontWeight, field.FontStretch), field.FontSize, Brushes.Black);
                var room = field.Bounds.Width - field.Padding.Left - field.Padding.Right - field.BorderThickness.Left - field.BorderThickness.Right;
                Assert.True(placeholder.Width <= room, $"Platzhalter „{field.PlaceholderText}“ in {size}: {placeholder.Width:0.#} px Text, {room:0.#} px Platz (Feld {field.Bounds.Width:0.#} px)");
                return shell.Pos;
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

    [Theory]
    [InlineData(TextSize.Normal, 1)]
    [InlineData(TextSize.ExtraLarge, 2)]
    public async Task Kassa_Spalte_Artikel_und_Gutscheine_zeigt_die_Ueberschrift_ganz_und_hoechstens_zweizeilig(TextSize size, int maxLines)
    {
        try
        {
            await Render("hell", $"kassa-spaltenkopf-{size}", async (window, main) =>
            {
                var (page, shell) = await OpenCheckoutAt1280(window, main, salesOpen: true, width: 1600);
                ChooseTextSize(main, size);
                await Pump(Settling);
                await Pump(Settling);
                var title = Named<TextBlock>(page, "SalesColumnTitle");
                var lines = title.TextLayout.TextLines;
                Assert.DoesNotContain(lines, line => line.HasCollapsed);
                Assert.True(lines.Count <= maxLines, $"{lines.Count} Zeilen in {size}");
                Assert.True(title.Bounds.Height + 0.5 >= title.DesiredSize.Height - title.Margin.Top - title.Margin.Bottom, $"Höhe {title.Bounds.Height:0.#} statt {title.DesiredSize.Height:0.#}");
                Assert.True(title.TextLayout.Width <= title.Bounds.Width + 1, $"Text {title.TextLayout.Width:0.#} breiter als {title.Bounds.Width:0.#}");
                return shell.Pos;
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

    [Fact]
    public Task Pflichtberichte_Kassa_ohne_Angaben_zeigt_keine_leere_zweite_Zeile() => Render("hell", "pflichtberichte-kassa-ohne-angaben", async (window, main) =>
    {
        var (shell, _) = await OpenReports(window, main, ReportsViewModel.ComplianceTab);
        var rows = window.GetVisualDescendants().OfType<TextBlock>().Where(t => t.DataContext is RegisterComplianceRow).ToList();
        var empty = rows.Where(t => t.DataContext is RegisterComplianceRow { Details.Length: 0 } && t.Text is { Length: 0 }).ToList();
        Assert.NotEmpty(empty);
        Assert.All(empty, t => Assert.False(t.IsEffectivelyVisible, "Leere Zeile unter dem Titel der Kassa"));
        return shell.AdminPage;
    }, ReportsApi());
}
