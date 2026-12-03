using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.ViewModels;
using AispaStudio.Desktop.Views;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

public sealed partial class ViewTests
{
    /// <summary>
    /// Der erste Bildschirm auf dem Weg der App (ADR 0112): MainViewModel bekommt <see cref="Translations.Current"/> wie in <c>App</c>. Rot, wenn
    /// ein Wörterbuch nicht eingebettet ist oder ein Schlüssel fehlt; dann stünde „⚠“ da.
    /// </summary>
    [Fact]
    public Task Startbildschirm_und_Einrichtung_zeigen_auf_dem_Weg_der_App_die_deutschen_Texte_aus_dem_Katalog() => Session.Dispatch(async () =>
    {
        var startup = await StartSlowlyAsync(translator: Translations.Current);
        var first = ShownTexts(startup.Screen);
        var wizard = new SetupWizardViewModel(new StubApi().Client(), new ToastState(TimeProvider.System), translator: Translations.Current);
        var window = new Window { Content = new SetupWizardView { DataContext = wizard } };
        window.Show();
        await Pump();
        var setup = ShownTexts(window);

        Assert.Equal("AISPA Studio wird gestartet …", startup.Main.StartupStatus);
        Assert.Contains("Das dauert länger als üblich.", first);
        Assert.Contains("Willkommen bei AISPA Studio", first);
        Assert.Contains("Betrieb einrichten", setup);
        Assert.Contains("Von den Öffnungszeiten bis zum ersten buchbaren Termin. Jeder Schritt lässt sich überspringen.", setup);
        Assert.DoesNotContain(first.Concat(setup), t => t.Contains(I18NextTranslator.MissingText, StringComparison.Ordinal));

        window.Close();
        await ReleaseAsync(startup);
        startup.Window.Close();
        return true;
    }, CancellationToken.None);

    private static List<string> ShownTexts(Visual root) =>
        [.. root.GetVisualDescendants().OfType<Control>().SelectMany(c => new[]
        {
            (c as TextBlock)?.Text, (c as ContentControl)?.Content as string, (c as TextBox)?.PlaceholderText,
            ToolTip.GetTip(c) as string, AutomationProperties.GetName(c),
        }).OfType<string>()];
}
