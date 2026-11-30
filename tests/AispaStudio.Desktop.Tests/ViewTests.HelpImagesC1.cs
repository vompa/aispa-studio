using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.ViewModels;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.VisualTree;
using static AispaStudio.Desktop.Tests.StockSample;

namespace AispaStudio.Desktop.Tests;

/// <summary>Handbuchbilder zu Lager (Bewegung buchen) und Team (Zugang, Einladung, Entfernen, Verlauf des Dienstplans); die Bilder entstehen nur mit AISPA_SCREENSHOTS.</summary>
public sealed partial class ViewTests
{
    private static StubApi StandaloneTeamApi() =>
        TeamApi().On("GET /api/system/modules", new SystemModules(true, false, false, false, false, false, false, true));

    [Fact]
    public Task Verwaltung_Lager_Bewegung_buchen_zeigt_Reiter_Nachfuellen_Umbuchen_und_Korrektur()
    {
        var api = StockApi();
        return Render("hell", "verwaltung-lager-umbuchen", async (window, main) =>
        {
            var (shell, stock) = await OpenStock(window, main);
            await ClickScrolled(window, "BookMovementButton");
            await Pump(Settling);
            // Beim ersten Öffnen stehen nur Wareneingang und Korrektur in der Leiste (Nachfüllen und Umbuchen fehlen, Befund, siehe Bericht): so ist Korrektur sichtbar.
            // Mit allen vier Reitern ist die Leiste breiter als die Spalte (340 px) und Korrektur abgeschnitten (Befund der Oberfläche).
            Assert.True(Named<TabButton>(window, "CorrectionTab").IsEffectivelyVisible);
            Named<TabButton>(window, "CorrectionTab").Command!.Execute(StockMovementKind.Correction);
            await Pump(Settling);
            Named<ComboBox>(window, "MovementItemField").SelectedItem = stock.Booking.Items.Single(i => i.Id == OilId);
            await TypeInto(window, "MovementAmountField", "-2");
            await TypeInto(window, "MovementReasonField", "Flasche zerbrochen");
            Assert.True(stock.Booking.IsCorrection);
            await Pump(Settling);
            SaveShot(window, "verwaltung-lager-korrektur", "hell");

            // Das Neuaufbauen beim Neuladen des Bestands zeigt Nachfüllen und Umbuchen.
            stock.Booking.Rebuild();
            await Pump(Settling);
            Assert.True(Named<TabButton>(window, "RefillTab").IsEffectivelyVisible, "vor Auswahl");
            Assert.True(stock.Booking.ShowRefillTab);
            Assert.True(stock.Booking.ShowTransferTab);

            Named<TabButton>(window, "RefillTab").Command!.Execute(StockMovementKind.Refill);
            await Pump(Settling);
            await TypeInto(window, "MovementAmountField", "1");
            stock.Booking.Reason = "";
            Assert.True(stock.Booking.IsRefill);
            await Pump(Settling);
            SaveShot(window, "verwaltung-lager-nachfuellen", "hell");

            Named<TabButton>(window, "TransferTab").Command!.Execute(StockMovementKind.Transfer);
            await Pump(Settling);
            await TypeInto(window, "MovementAmountField", "1");
            Assert.True(stock.Booking.IsTransfer);
            await Pump(Settling);
            return shell.AdminPage;
        }, api);
    }

    [Fact]
    public Task Verwaltung_Team_Einzelplatz_Lena_zeigt_neues_Startpasswort_und_Befristung() =>
        Render("hell", "verwaltung-team-befristen", async (window, main) =>
        {
            var team = await OpenTeam(window, main);
            await ClickRow(window, "Lena Huber");
            var field = Named<TextBox>(window, "NewPasswordField");
            field.BringIntoView();
            await Pump(Settling);
            await TypeInto(window, "NewPasswordField", "Willkommen1");
            await Pump(Settling);
            SaveShot(window, "verwaltung-team-passwort-zuruecksetzen", "hell");
            await TypeInto(window, "NewPasswordField", "");

            await ClickScrolled(window, "MoreToggle");
            Named<Control>(window, "UntilField").BringIntoView();
            await Pump(Settling);
            Assert.True(Named<Control>(window, "UntilField").IsEffectivelyVisible);
            return team;
        }, StandaloneTeamApi());

    [Fact]
    public Task Verwaltung_Team_Einzelplatz_Zugang_anlegen_zeigt_Benutzername_und_Startpasswort() =>
        Render("hell", "verwaltung-team-zugang-anlegen", async (window, main) =>
        {
            var team = await OpenTeam(window, main);
            await ClickNew(window, "NewAccessButton");
            Assert.True(team.Card?.Access?.IsAccount);
            await TypeInto(window, "AccountNameField", "Nina Koller");
            await TypeInto(window, "UserNameField", "nina");
            await TypeInto(window, "PasswordField", "Willkommen1");
            Named<Control>(window, "CreateAccountButton").BringIntoView();
            await Pump(Settling);
            return team;
        }, StandaloneTeamApi());

    [Fact]
    public Task Verwaltung_Team_Eingeladene_Person_zeigt_Einladung_zurueckziehen_und_Rueckfrage_Aus_dem_Team_nehmen() =>
        Render("hell", "verwaltung-team-entfernen-rueckfrage", async (window, main) =>
        {
            var team = await OpenTeam(window, main);
            await ClickRow(window, "Elif Demir");
            Assert.True(team.Card?.Access?.IsInvitation);
            Named<Control>(window, "RevokeButton").BringIntoView();
            await Pump(Settling);
            SaveShot(window, "verwaltung-team-einladung-zurueckziehen", "hell");

            await ClickRow(window, "Lena Huber");
            ClickCenter(window, Named<MoreMenuButton>(window, "CardMenu"));
            await Pump(Settling);
            ClickCenter(window, window.GetVisualDescendants().OfType<MenuItem>().Single(i => i.IsEffectivelyVisible && (string?)i.Header == "Aus dem Team nehmen …"));
            await Pump(Settling);
            Assert.Equal("Aus dem Team nehmen?", Assert.IsType<ConfirmDialogViewModel>(main.DialogHost.Current).Title);
            return team;
        }, TeamApi());

    [Fact]
    public Task Verwaltung_Team_Verlauf_zeigt_Dienste_und_Abwesenheiten()
    {
        var api = TeamApi().On($"GET /api/employees/{SpaSample.Lena.Id}/roster-history",
        new List<HistoryEntry>
        {
            new(new DateTimeOffset(2026, 10, 19, 9, 30, 0, TimeSpan.Zero), "Dienst am 3.11.2026 geändert von Marco Berger: 09:00–17:00 → 10:00–18:00"),
            new(new DateTimeOffset(2026, 10, 15, 14, 5, 0, TimeSpan.Zero), "Urlaub am 2.11.2026 eingetragen von Lena Huber"),
        });
        return Render("hell", "verwaltung-team-verlauf-dienstplan", async (window, main) =>
        {
            var team = await OpenTeam(window, main);
            await ClickRow(window, "Lena Huber");
            ClickCenter(window, Named<Button>(window, "HistoryButton"));
            await Pump(Settling);
            Assert.True(team.Card!.IsHistoryOpen);
            team.Card.RosterHistory!.IsOpen = true;
            await Pump(Settling);
            Assert.Contains(team.Card.HistorySections, section => section.Entries.Count == 2);
            window.MouseMove(new Avalonia.Point(1, 1));
            foreach (var open in window.GetVisualDescendants().OfType<Control>().Where(ToolTip.GetIsOpen))
            {
                ToolTip.SetIsOpen(open, false);
            }

            await Pump(Settling);
            return team;
        }, api);
    }
}
