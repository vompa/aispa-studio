using AispaStudio.Desktop.Controls;
using Avalonia.Controls;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.Tests;

/// <summary>„Speichern“ der Fußleiste ist erst bedienbar, wenn etwas geändert ist (Auftraggeber, 15.12.2026); ein neuer Eintrag schaltet die Sperre mit <c>SaveAlways</c> ab.</summary>
public sealed partial class ViewTests
{
    private const string NothingChanged = "Verfügbar, sobald etwas geändert ist.";

    private static Button SaveButtonOf(Window window) => window.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "SaveButton");

    [Fact]
    public Task Speichern_ist_ohne_Aenderung_gesperrt_nennt_den_Grund_und_folgt_der_Aenderungsanzeige() => InWindow("hell",
        () => new SaveBar { SaveCommand = new RelayCommand(() => { }) }, 300, 120, async window =>
    {
        var save = SaveButtonOf(window);
        Assert.True(save.IsVisible);
        Assert.False(save.IsEffectivelyEnabled);
        Assert.Equal(NothingChanged, ToolTip.GetTip(save));

        var bar = (SaveBar)window.Content!;
        bar.CanDiscard = true;
        await Pump();
        Assert.True(save.IsEffectivelyEnabled);
        Assert.Equal("Speichern (Strg+S)", ToolTip.GetTip(save));

        bar.CanDiscard = false;
        await Pump();
        Assert.False(save.IsEffectivelyEnabled);
        Assert.Equal(NothingChanged, ToolTip.GetTip(save));
    });

    [Fact]
    public Task Speichern_mit_SaveAlways_ist_auch_ohne_Aenderung_bedienbar() => InWindow("hell",
        () => new SaveBar { SaveCommand = new RelayCommand(() => { }), SaveAlways = true }, 300, 120, async window =>
    {
        await Pump();
        var save = SaveButtonOf(window);
        Assert.True(save.IsEffectivelyEnabled);
        Assert.Equal("Speichern (Strg+S)", ToolTip.GetTip(save));
    });

    [Fact]
    public Task Speichern_nennt_nicht_Nichts_geaendert_wenn_der_Befehl_selbst_nicht_kann() => InWindow("hell",
        () => new SaveBar { SaveCommand = new RelayCommand(() => { }, () => false), CanDiscard = true }, 300, 120, async window =>
    {
        await Pump();
        var save = SaveButtonOf(window);
        Assert.False(save.IsEffectivelyEnabled);
        Assert.NotEqual(NothingChanged, ToolTip.GetTip(save));
    });

    [Fact]
    public Task Verwerfen_ist_waehrend_des_Speicherns_gesperrt()
    {
        var answer = new TaskCompletionSource();
        var command = new AsyncRelayCommand(() => answer.Task);
        return InWindow("hell", () => new SaveBar { SaveCommand = command, DiscardCommand = new RelayCommand(() => { }), CanDiscard = true }, 300, 120, async window =>
        {
            var discard = window.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "DiscardButton");
            var saving = command.ExecuteAsync(null);
            await Pump();
            Assert.False(discard.IsEffectivelyEnabled);

            answer.SetResult();
            await saving;
            await Pump();
            Assert.True(discard.IsEffectivelyEnabled);
        });
    }

    [Fact]
    public Task Strg_S_speichert_bei_gesperrtem_Speichern_nichts()
    {
        var saved = 0;
        SaveBar? bar = null;
        return InWindow("hell", () =>
        {
            bar = new SaveBar { SaveCommand = new RelayCommand(() => saved++) };
            var scope = new StackPanel { Children = { bar } };
            SaveShortcut.SetIsScope(scope, true);
            return scope;
        }, 300, 120, async window =>
        {
            await Pump();
            PressSave(window);
            await Pump();
            Assert.Equal(0, saved);

            bar!.CanDiscard = true;
            await Pump();
            PressSave(window);
            await Pump();
            Assert.Equal(1, saved);
        });
    }
}
