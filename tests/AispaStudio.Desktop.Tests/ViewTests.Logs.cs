using System.Text.Json;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels;
using AispaStudio.Desktop.Views;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>Maske „Protokolle“ mit Beispieleinträgen aus einem Temp-Ordner (Bild bei AISPA_SCREENSHOT_SIZE=1920x1009).</summary>
public sealed partial class ViewTests
{
    private static readonly string[] SampleLogMessages =
    [
        "Anfrage GET /api/v1/locations/{id}/calendar beantwortet in 42 ms",
        "Anmeldung von Benutzer u-3",
        "Kalender für 19.10.2026 geladen",
        "Bon an Bondrucker gesendet",
        "Abgleich mit der zentralen Datenbank: 0 Änderungen",
        "Anfrage POST /api/v1/appointments beantwortet in 118 ms",
    ];

    /// <summary>Schreibt rund 300 Einträge von App und API mit Warnungen und einem Fehler samt Stapel, alle vor der Uhr der Bildtests.</summary>
    private static void WriteSampleLogs(string folder)
    {
        var now = new SampleTime().GetUtcNow();
        List<string> app = [], api = [];
        for (var i = 300; i > 0; i--)
        {
            var source = i % 3 == 0 ? app : api;
            var entry = new Dictionary<string, string>
            {
                ["@t"] = now.AddSeconds(-37 * i).UtcDateTime.ToString("O"),
                ["@mt"] = SampleLogMessages[i % SampleLogMessages.Length],
                ["Source"] = source == app ? "app" : "api",
                ["Version"] = "1.4.0",
                ["Device"] = "3f9a1c2e",
                ["CorrelationId"] = $"0HN8K{i % 40:D3}",
            };
            if (i % 23 == 0)
            {
                entry["@l"] = "Warning";
                entry["@mt"] = "Bondrucker antwortet nicht, neuer Versuch in 5 s";
            }

            if (i == 2)
            {
                entry["@l"] = "Fatal";
                entry["@mt"] = "Die App wurde nach einem unerwarteten Fehler beendet";
            }

            if (i == 4)
            {
                entry["@l"] = "Error";
                entry["@mt"] = "Speichern des Termins fehlgeschlagen";
                entry["@x"] = "System.Net.Http.HttpRequestException: Der Server ist nicht erreichbar.\n   at AispaStudio.Client.HttpApiClient.SendAsync()\n   at AispaStudio.Desktop.ViewModels.BookingViewModel.SaveAsync()";
                entry["TenantId"] = "b6c1e0d4-7a2f-4c55-9e3b-1f0a8d2c6e71";
                entry["UserId"] = "u-3";
            }

            source.Add(JsonSerializer.Serialize(entry));
        }

        File.WriteAllLines(Path.Combine(folder, "app-20261019.json"), app);
        File.WriteAllLines(Path.Combine(folder, "api-20261019.json"), api);
    }

    [Theory]
    [MemberData(nameof(ImageThemes))]
    public async Task Protokolle_mit_Fehler_im_Seitenpanel_auch_ohne_Shell(string theme)
    {
        var folder = Directory.CreateTempSubdirectory("aispa-logview-image-");
        WriteSampleLogs(folder.FullName);
        var reader = new LogFileReader(folder.FullName);
        try
        {
            await Render(theme, "protokolle", async (window, main) =>
            {
                await SignedInCalendar(main);
                var shell = (ShellViewModel)main.Content!;
                shell.SelectedPage = shell.Pages.Single(p => p.Title == "Protokolle");
                var logs = shell.Logs!;
                await logs.RefreshAsync();
                for (var round = 0; round < 50 && (logs.IsLoading || logs.Rows.Count == 0); round++)
                {
                    await Pump();
                }

                Assert.True(logs.Rows.Count == 300, $"{logs.Rows.Count} Zeilen, Fehler: {logs.Error}, Stufen: {string.Join(",", logs.Rows.Select(r => r.Entry.Level).Distinct())}");
                logs.Selected = logs.Rows.Single(r => r.Entry.Error is not null);
                await Pump(Settling);

                Assert.Equal("300 Einträge", Named<ListCountBar>(window, "LogCountBar").Text);
                var list = Named<ListBox>(window, "List");
                Assert.InRange(list.GetRealizedContainers().Count(), 1, 60);
                Assert.True(Named<Border>(window, "SidePanel").IsEffectivelyVisible);
                Assert.True(Named<Border>(window, "ErrorCard").IsEffectivelyVisible);
                var errorText = Named<SelectableTextBlock>(window, "PanelErrorText");
                Assert.Contains("HttpRequestException", errorText.Text, StringComparison.Ordinal);

                // Lange Bezeichner brechen an Punkten; die unsichtbaren Umbruchstellen kommen beim Kopieren nicht mit (H4).
                Assert.Contains("\u200B", errorText.Text, StringComparison.Ordinal);
                errorText.SelectAll();

                // T-443: markierter Text bleibt lesbar (4,5:1 zur Fläche der Markierung).
                await Pump(Settling);
                var mark = Assert.IsAssignableFrom<Avalonia.Media.ISolidColorBrush>(errorText.SelectionBrush).Color;
                var letters = Assert.IsAssignableFrom<Avalonia.Media.ISolidColorBrush>(errorText.SelectionForegroundBrush ?? errorText.Foreground).Color;
                Assert.True(Contrast(letters, mark) >= 4.5, $"Markierter Fehlertext: {letters} auf {mark}, {Contrast(letters, mark):0.0}:1");
                SaveShot(window, "protokolle-markiert", theme);
                errorText.Copy();
                await Pump(Settling);
                var copied = await window.Clipboard!.TryGetTextAsync();
                Assert.Contains("ViewModels.BookingViewModel", copied, StringComparison.Ordinal);
                Assert.DoesNotContain("\u200B", copied, StringComparison.Ordinal);
                errorText.ClearSelection();

                // Kommt ein Eintrag dazu, bleiben Auswahl und Seitenpanel an der echten Liste stehen.
                File.AppendAllLines(Path.Combine(folder.FullName, "app-20261019.json"),
                    [JsonSerializer.Serialize(new Dictionary<string, string> { ["@t"] = new SampleTime().GetUtcNow().UtcDateTime.ToString("O"), ["@mt"] = SampleLogMessages[2] })]);
                await logs.RefreshAsync();
                await Pump(Settling);
                Assert.Equal(301, logs.Rows.Count);
                Assert.NotNull(logs.Selected?.Entry.Error);
                Assert.Same(logs.Selected, list.SelectedItem);
                Assert.True(Named<Border>(window, "SidePanel").IsEffectivelyVisible);

                // Einzelplatz als Inhaberin: zwölf Einträge in der Navigation, „Protokolle“ steht bei 1440 × 900 ganz im sichtbaren Bereich.
                Assert.Equal(12, shell.Pages.Count);
                var navigation = window.GetVisualDescendants().OfType<ListBox>().Single(l => l.Classes.Contains("nav"));
                var item = (Control)navigation.ContainerFromIndex(shell.Pages.ToList().FindIndex(p => p.Page == logs))!;
                var bottom = item.TranslatePoint(new Point(0, item.Bounds.Height), navigation)!.Value.Y;
                Assert.True(bottom <= navigation.Bounds.Height + 0.5, $"„Protokolle“ endet bei {bottom:0}, die Navigation bei {navigation.Bounds.Height:0}");

                // „Sehr groß“: Zeit, Stufe (auch „Schwerer Fehler“) und Quelle passen in ihre Spalten.
                ChooseTextSize(main, TextSize.ExtraLarge);
                await Pump(Settling);
                var cut = window.GetVisualDescendants().OfType<TextBlock>()
                    .Where(t => t.IsEffectivelyVisible && t.Text is { Length: > 0 } && t.FindAncestorOfType<ListBox>() == list
                        && t.Bounds.Width + 0.5 < t.DesiredSize.Width - t.Margin.Left - t.Margin.Right && t.TextTrimming == Avalonia.Media.TextTrimming.None)
                    .Select(t => t.Text).ToList();
                Assert.Empty(cut);
                Assert.Empty(CutTexts(window));
                ChooseTextSize(main, TextSize.Normal);
                await Pump(Settling);

                // Startseite ohne Anmeldung (L6): dieselbe Maske allein im Fenster.
                var alone = new LogViewModel(reader, new SampleTime());
                var bare = new Window { Width = 1200, Height = 800, Content = new LogView { DataContext = alone } };
                bare.Show();
                await alone.RefreshAsync();
                await Pump();
                Assert.True(Named<ListBox>(bare, "List").IsEffectivelyVisible);
                Assert.NotEmpty(Named<ListBox>(bare, "List").GetRealizedContainers());
                bare.Close();
                return logs;
            }, local: new SampleLocal(), logs: reader);
        }
        finally
        {
            await Session.Dispatch(() =>
            {
                ResetTextSize();
                return Task.FromResult(true);
            }, CancellationToken.None);
            folder.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task Startseite_zeigt_bei_gescheitertem_Einzelplatz_das_Protokoll_ohne_Anmeldung()
    {
        var folder = Directory.CreateTempSubdirectory("aispa-startlog-");
        WriteSampleLogs(folder.FullName);
        try
        {
            await Session.Dispatch(async () =>
            {
                var local = new SampleLocal { StartFailure = new LocalServerException("Der Port ist belegt.") };
                var main = new MainViewModel(Api().Client(), time: new SampleTime(), local: local) { LogReader = new LogFileReader(folder.FullName) };
                var window = new MainWindow { DataContext = main, Width = 1440, Height = 900 };
                var (showInApp, showWindow) = (HelpContent.ShowInApp, HelpContent.ShowWindow);
                string? help = null;
                HelpContent.ShowInApp = null;
                HelpContent.ShowWindow = (topic, _) => help = topic;
                try
                {
                    window.Show();
                    await main.StartAsync();
                    await Pump();
                    var view = Named<Button>(window, "ViewLog");
                    Assert.True(view.IsEffectivelyVisible);

                    view.Command!.Execute(null);
                    var logs = main.StartupLog!;
                    await PumpUntil(() => logs.Rows.Count > 0);
                    await Pump();
                    Assert.True(Named<ListBox>(window, "List").IsEffectivelyVisible);
                    Assert.False(view.IsEffectivelyVisible);
                    // Ohne Arbeitsfläche muss der Speicherdialog gelten, sonst täte „Exportieren“ still nichts.
                    Assert.True(Assert.IsAssignableFrom<IWindowDefault>(logs.Files).Owner!.IsCurrent);
                    window.GetVisualDescendants().OfType<HelpButton>().Single(b => b.IsEffectivelyVisible).Open();
                    Assert.Equal("seite-protokolle", help);

                    Named<Button>(window, "StartupLogBack").Command!.Execute(null);
                    await Pump();
                    Assert.Null(main.StartupLog);
                    Assert.True(view.IsEffectivelyVisible);
                }
                finally
                {
                    (HelpContent.ShowInApp, HelpContent.ShowWindow) = (showInApp, showWindow);
                    window.Close();
                }

                return true;
            }, CancellationToken.None);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task Startseite_im_Server_Betrieb_ohne_Verbindung_bietet_kein_Protokoll() =>
        await Session.Dispatch(async () =>
        {
            var api = Api();
            api.Down = true;
            var main = new MainViewModel(api.Client(), time: new SampleTime())
            {
                ProbeWindow = TimeSpan.Zero,
                LogReader = new LogFileReader(Path.GetTempPath()),
            };
            var window = new MainWindow { DataContext = main, Width = 1440, Height = 900 };
            window.Show();
            await main.StartAsync();
            await Pump();
            Assert.True(Named<Button>(window, "Retry").IsEffectivelyVisible);
            Assert.False(Named<Button>(window, "ViewLog").IsEffectivelyVisible);
            window.Close();
            return true;
        }, CancellationToken.None);
}
