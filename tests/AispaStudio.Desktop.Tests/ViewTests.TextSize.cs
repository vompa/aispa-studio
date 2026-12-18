using System.Net;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>P4a (T-155): die wählbaren Schriftgrößen wirken in den Ansichten und im Menü der Navigation.</summary>
public sealed partial class ViewTests
{
    private static void ResetTextSize()
    {
        foreach (var key in TypeScale.For(TextSize.Normal).Keys)
        {
            Application.Current!.Resources.Remove(key);
        }
    }

    [Theory]
    [InlineData(TextSize.Normal, 18)]
    [InlineData(TextSize.Large, 20)]
    [InlineData(TextSize.ExtraLarge, 22)]
    public Task Given_eine_Schriftgroesse_When_Haekchen_und_Optionsfeld_gewaehlt_sind_Then_wachsen_sie_mit_und_stehen_mittig_neben_dem_Text(TextSize size, double mark) =>
        InWindow("hell", () => new StackPanel
        {
            Children =
            {
                new CheckBox { Content = "Haken", IsChecked = true },
                new RadioButton { Content = "Wahl", IsChecked = true },
                new CheckBox { Content = "Abhaken", Classes = { "dense" }, MinHeight = 0 },
            },
        }, 300, 200, async window =>
        {
            try
            {
                new TypeScaleController(new FixedTextSize()).Choose(size);
                await Pump();
                var check = window.GetVisualDescendants().OfType<CheckBox>().Single(c => !c.Classes.Contains("dense"));
                // Die dichte Zeile einer Abhakliste wächst nicht mit
                Assert.Equal(32, window.GetVisualDescendants().OfType<CheckBox>().Single(c => c.Classes.Contains("dense")).Bounds.Height, 0.5);
                var radio = window.GetVisualDescendants().OfType<RadioButton>().Single();
                Control Part(Control owner, string name) => owner.GetVisualDescendants().OfType<Control>().Single(c => c.Name == name);
                Rect In(Control owner, Visual part) => new Rect(part.Bounds.Size).TransformToAABB(part.TransformToVisual(owner)!.Value);

                foreach (var (toggle, outline) in new (Control, string)[] { (check, "NormalRectangle"), (radio, "OuterEllipse") })
                {
                    var shape = In(toggle, Part(toggle, outline));
                    Assert.Equal(new Size(mark, mark), shape.Size);
                    Assert.Equal(toggle.Bounds.Height / 2, shape.Center.Y, 0.5);
                    // Die Beschriftung steht 8 neben dem Zeichen
                    Assert.Equal(8, In(toggle, Part(toggle, "PART_ContentPresenter")).Left - shape.Right, 0.5);
                }

                // Der Haken und der Punkt wachsen mit und bleiben in der Mitte
                Assert.Equal(mark, In(check, check.GetVisualDescendants().OfType<Viewbox>().Single()).Width, 0.5);
                var ring = In(radio, Part(radio, "OuterEllipse"));
                var dot = In(radio, Part(radio, "CheckGlyph"));
                Assert.Equal(TypeScale.For(size)["ToggleDotSize"], dot.Width, 0.5);
                Assert.Equal(ring.Center.X, dot.Center.X, 0.5);
                Assert.Equal(ring.Center.Y, dot.Center.Y, 0.5);
                await Pump(Settling);
                SaveShot(window, $"haekchen-{mark}", "hell");
            }
            finally
            {
                ResetTextSize();
            }
        });

    private static Control TextSizeSample() => new StackPanel
    {
        Spacing = 8,
        Children = { TypeSample(), new Button { Content = "Speichern" }, new TextBox { Text = "Mia Muster" } },
    };

    [Theory]
    [InlineData("hell", TextSize.Large, "schrift-gross")]
    [InlineData("hell", TextSize.ExtraLarge, "schrift-sehr-gross")]
    [InlineData("dunkel", TextSize.ExtraLarge, "schrift-sehr-gross")]
    public Task Schriftgroesse_gilt_in_der_Muster_Maske_mit_hohen_Bedienelementen_und_ohne_abgeschnittenen_Text(string theme, TextSize size, string shot) =>
        InWindow(theme, TextSizeSample, 760, 720, async window =>
        {
            try
            {
                new TypeScaleController(new FixedTextSize()).Choose(size);
                await Pump();
                var values = TypeScale.For(size);
                var blocks = window.GetVisualDescendants().OfType<TextBlock>().Where(t => t.Text is { Length: > 0 }).ToList();
                var title = blocks.Single(t => t.Text!.StartsWith("Titel", StringComparison.Ordinal));
                Assert.Equal((values["FontSizeTitle"], values["LineHeightTitle"]), (title.FontSize, title.LineHeight));
                Assert.Equal(values["FontSizeSmall"], blocks.Single(t => t.Text!.StartsWith("Klein", StringComparison.Ordinal)).FontSize);
                var button = window.GetVisualDescendants().OfType<Button>().Single();
                var box = window.GetVisualDescendants().OfType<TextBox>().Single();
                Assert.True(button.Bounds.Height >= values["ControlMinHeight"], $"Knopf {button.Bounds.Height}");
                Assert.True(box.Bounds.Height >= values["ControlMinHeight"], $"Textfeld {box.Bounds.Height}");
                var pill = window.GetVisualDescendants().OfType<Border>().Single(b => b.Classes.Contains("pill"));
                var pillText = (TextBlock)pill.Child!;
                Assert.True(pill.Bounds.Height + 0.5 >= pillText.DesiredSize.Height, $"Pille {pill.Bounds.Height} < Text {pillText.DesiredSize.Height}");
                var cut = blocks.Where(t => t.Bounds.Height + 0.5 < t.DesiredSize.Height - t.Margin.Top - t.Margin.Bottom).Select(t => $"„{t.Text}“ {t.Bounds.Height:0.#} statt {t.DesiredSize.Height:0.#}").ToList();
                Assert.True(cut.Count == 0, string.Join("; ", cut));
                await Pump(Settling);
                SaveShot(window, shot, theme);
            }
            finally
            {
                ResetTextSize();
            }
        });

    [Fact]
    public Task Schriftgroesse_im_Menue_der_Navigation_wechselt_die_Stufe_und_markiert_sie() => Render("hell", "schrift-menue", async (window, main) =>
    {
        await SignedInCalendar(main);
        await Pump(Settling);
        var shell = (ShellViewModel)main.Content!;
        var button = window.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "TextSizeButton");
        try
        {
            Assert.StartsWith("Schriftgröße: Wie Windows (derzeit ", AutomationProperties.GetName(button), StringComparison.Ordinal);
            button.Flyout!.ShowAt(button);
            await Pump(Settling);
            var content = (Control)((Flyout)button.Flyout).Content!;
            var options = content.GetVisualDescendants().OfType<Button>().Where(o => o is not HelpButton).ToList();
            Assert.Equal(["Wie Windows", "Normal", "Groß", "Sehr groß"], options.Select(o => AutomationProperties.GetName(o)!.Split(" (")[0].Split(", gewählt")[0]));
            Assert.Contains(", gewählt", AutomationProperties.GetName(options[0]), StringComparison.Ordinal);
            Assert.Contains("(derzeit ", AutomationProperties.GetName(options[0]), StringComparison.Ordinal);
            Assert.Equal("einstellung-schriftgroesse", content.GetVisualDescendants().OfType<HelpButton>().Single().Topic);

            var large = options.Single(o => AutomationProperties.GetName(o) == "Groß");
            large.Command!.Execute(large.CommandParameter);
            await Pump(Settling);

            Assert.Equal(16, SizeOf(button, "FontSizeText"));
            Assert.Equal("Schriftgröße: Groß", AutomationProperties.GetName(button));
            var marked = content.GetVisualDescendants().OfType<Button>().Where(o => o is not HelpButton).Where(o => AutomationProperties.GetName(o)!.EndsWith(", gewählt", StringComparison.Ordinal)).ToList();
            Assert.Equal("Groß, gewählt", AutomationProperties.GetName(Assert.Single(marked)));
            SaveShot(window, "schrift-menue", "hell");
        }
        finally
        {
            ResetTextSize();
        }

        return shell;
    });

    [Theory]
    [InlineData(TextSize.Normal)]
    [InlineData(TextSize.Large)]
    [InlineData(TextSize.ExtraLarge)]
    public Task Meldung_zur_nicht_gespeicherten_Schriftgroesse_steht_in_jeder_Stufe_ganz_im_Toast(TextSize size) => Render("hell", "schrift-toast", async (window, main) =>
    {
        await SignedInCalendar(main);
        var shell = (ShellViewModel)main.Content!;
        try
        {
            window.Width = 1100;
            window.Height = 680;
            ChooseTextSize(main, size);
            await Pump(Settling);
            Assert.Equal(Translations.German.Translate(TextKeys.Keys.Shell.TextSize.NotSaved), shell.Toast);

            var text = Named<Border>(window, "ShellToast").GetVisualDescendants().OfType<TextBlock>().Single(t => t.Text == Translations.German.Translate(TextKeys.Keys.Shell.TextSize.NotSaved));
            Assert.True(text.IsEffectivelyVisible);
            Assert.True(text.Bounds.Width + 1 >= NaturalWidth(text), $"Toast gekürzt: {text.Bounds.Width:0.#} statt {NaturalWidth(text):0.#}");
        }
        finally
        {
            ResetTextSize();
        }

        return shell;
    }, Api().On("PUT /api/auth/me/text-size", null, HttpStatusCode.InternalServerError));

    public static TheoryData<string, TextSize> ImportantMasks()
    {
        var data = new TheoryData<string, TextSize>();
        foreach (var mask in new[] { "pflichtberichte", "kassa", "verlauf", "berichte-ueberblick" })
        {
            foreach (var size in new[] { TextSize.Normal, TextSize.Large, TextSize.ExtraLarge })
            {
                data.Add(mask, size);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(ImportantMasks))]
    public async Task Wichtige_Masken_schneiden_in_jeder_Schriftstufe_keinen_Text_in_der_Hoehe_ab(string mask, TextSize size)
    {
        var suffix = size switch { TextSize.Large => "gross", TextSize.ExtraLarge => "sehr-gross", _ => "normal" };
        try
        {
            await Render("hell", $"{mask}-{suffix}", async (window, main) =>
            {
                object page;
                if (mask == "kassa")
                {
                    await SignedInCalendar(main);
                    var shell = (ShellViewModel)main.Content!;
                    await shell.CheckoutAsync(SpaSample.Paying);
                    page = shell;
                }
                else if (mask == "verlauf")
                {
                    await SignedInCalendar(main);
                    var shell = (ShellViewModel)main.Content!;
                    await OpenActivity(shell);
                    page = shell;
                }
                else
                {
                    var (shell, _) = await OpenReports(window, main, ReportsViewModel.ManagementTab);
                    page = shell.AdminPage;
                }

                ChooseTextSize(main, size);
                await Pump(Settling);
                await Pump(Settling);
                var scroll = window.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault(v => v.Name == "FormScroll");
                if (scroll is not null && mask == "pflichtberichte")
                {
                    ScrollToTopOf(scroll, Named<Control>(window, "WorkingTimeTable"));
                }

                await Pump(Settling);
                SaveShot(window, $"{mask}-{suffix}", "hell");
                // Höhe 0 heißt: die Achse lässt die Marke weg, weil sie an die Nachbarin stößt (gewollt, siehe Verlauf-Achsen); nur teilweise sichtbarer Text zählt
                var cut = CutTexts(window).Where(c => !c.Contains("“ 0 statt", StringComparison.Ordinal)).ToList();
                Assert.True(cut.Count == 0, $"{mask} in {suffix}: " + string.Join("; ", cut));
                var narrow = NarrowTexts(window);
                Assert.True(narrow.Count == 0, $"{mask} in {suffix}: in der Breite abgeschnitten: " + string.Join("; ", narrow));
                return page;
            }, mask switch
            {
                "kassa" => null,
                "verlauf" => Api().On(ActivityToday, ActivitySample(leadership: true)),
                _ => DashboardApi(),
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

    /// <summary>
    /// Texte ohne Umbruch und ohne bewusste Kürzung (Tooltip), die schmaler sind als ihr natürliches Maß: harte Kante statt Platz.
    /// Das Wunschmaß des Textfelds ist schon auf die Spalte begrenzt und taugt nicht; gemessen wird deshalb der Text selbst (ab einem Pixel Unterschied).
    /// </summary>
    private static List<string> NarrowTexts(Window window) => window.GetVisualDescendants().OfType<TextBlock>()
        .Where(t => t.IsEffectivelyVisible && t.Text is { Length: > 0 } && t.TextTrimming == TextTrimming.None && t.TextWrapping == TextWrapping.NoWrap)
        .Select(t => (Text: t.Text!, Actual: t.Bounds.Width, Natural: NaturalWidth(t)))
        .Where(m => m.Actual + 1 < m.Natural)
        .Select(m => $"„{m.Text}“ {m.Actual:0.#} statt {m.Natural:0.#}")
        .Concat(NarrowPlaceholders(window)).ToList();

    /// <summary>Platzhalter (Wasserzeichen) leerer Textfelder: der Text selbst läuft über die Fläche des Felds hinaus, die ihn zeigt (die Fläche rollt und schneidet ihn leise ab).</summary>
    private static IEnumerable<string> NarrowPlaceholders(Window window) => window.GetVisualDescendants().OfType<TextBlock>()
        .Where(t => t.Name == "PART_Placeholder" && t.IsEffectivelyVisible && t.Text is { Length: > 0 })
        .Select(t => (Text: t.Text!, Available: t.FindAncestorOfType<ScrollViewer>()?.Bounds.Width ?? t.Bounds.Width, Natural: NaturalWidth(t)))
        .Where(m => m.Available + 1 < m.Natural)
        .Select(m => $"Platzhalter „{m.Text}“ {m.Available:0.#} statt {m.Natural:0.#}");

    private static double NaturalWidth(TextBlock text) => new FormattedText(text.Text!, System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
        new Typeface(text.FontFamily, text.FontStyle, text.FontWeight, text.FontStretch), text.FontSize, null).WidthIncludingTrailingWhitespace;

    private sealed class FixedTextSize : ISystemTextScale
    {
        public double Factor => 1.0;
    }
}
