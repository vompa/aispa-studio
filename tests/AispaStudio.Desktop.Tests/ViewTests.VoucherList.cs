using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.ViewModels;
using AispaStudio.Desktop.Views;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>PDF-Ausgaben, Zusatz (ADR 0092): der Eintrag „Drucken oder als PDF speichern …“ im Menü „Ausgabe“ der Kassa (T-125) öffnet eine Karte mit Zeitraum, Status, zwei Schaltern und dem Knopfblock „Drucken · PDF speichern“.</summary>
public sealed partial class ViewTests
{
    [Fact]
    public Task Kassa_Given_Gutscheinliste_geoeffnet_Then_Karte_mit_Filtern_und_Knopfblock() => Render("hell", "kassa-gutscheinliste", async (window, main) =>
    {
        await SignedInCalendar(main);
        var shell = (ShellViewModel)main.Content!;
        await shell.CheckoutAsync(SpaSample.Paying);
        await Pump(Settling);
        var page = window.GetVisualDescendants().OfType<PosView>().First();
        Assert.Equal("Ausgabe", AutomationProperties.GetName(Named<Button>(page, "PosOutputButton")));
        Assert.DoesNotContain(page.GetVisualDescendants().OfType<Control>(), c => c.Name is "VoucherListButton" or "PosExportButton" or "PosExportSaved");
        var popup = page.GetVisualDescendants().OfType<Popup>().Single(p => p.Child is Border { Name: "VoucherListCard" });
        Assert.False(popup.IsOpen);

        shell.Pos.ToggleVoucherListCommand.Execute(null);
        await Pump(Settling);

        Assert.True(popup.IsOpen);
        var card = (Border)popup.Child!;
        Assert.Equal(["PrintButton", "SaveButton"], VisibleButtonNames(card));
        Assert.Equal(["Läuft in 30 Tagen ab", "Noch nicht versendet"], card.GetVisualDescendants().OfType<CheckBox>().Where(c => c.IsEffectivelyVisible).Select(c => c.Content as string));
        Assert.NotNull(Named<DateField>(card, "VoucherListFromField"));
        Assert.NotNull(Named<DateField>(card, "VoucherListUntilField"));
        Assert.Equal(5, Named<ComboBox>(card, "VoucherListStatus").ItemCount);

        // T-412: Die Meldung zum Zeitraum steht unter dem Paar; „bis“ bleibt an seinem Platz und ganz in der Karte.
        var until = Named<DateField>(card, "VoucherListUntilField");
        var before = until.TranslatePoint(default, card);
        var valid = (shell.Pos.VoucherList!.From, shell.Pos.VoucherList.Until);
        (shell.Pos.VoucherList.From, shell.Pos.VoucherList.Until) = (new DateOnly(2026, 12, 22), new DateOnly(2026, 12, 21));
        await Pump(Settling);
        Assert.Single(card.GetVisualDescendants().OfType<TextBlock>(), b => b.IsEffectivelyVisible && b.Text == shell.Pos.VoucherList.RangeError);
        Assert.Equal(before, until.TranslatePoint(default, card));

        // Das Bild fürs Handbuch zeigt die Karte im Normalzustand: zurück zum gültigen Zeitraum.
        (shell.Pos.VoucherList.From, shell.Pos.VoucherList.Until) = valid;
        await Pump(Settling);
        Assert.Null(shell.Pos.VoucherList.RangeError);
        return shell.Pos;
    }, Api());

    [Fact]
    public Task Kassa_Menue_Ausgabe_hat_beide_Eintraege_und_ist_mit_der_Tastatur_erreichbar() => Render("hell", "kassa-menue-ausgabe", async (window, main) =>
    {
        await SignedInCalendar(main);
        var shell = (ShellViewModel)main.Content!;
        await shell.CheckoutAsync(SpaSample.Paying);
        await Pump(Settling);
        var page = window.GetVisualDescendants().OfType<PosView>().First();
        var output = Named<Button>(page, "PosOutputButton");
        Assert.True(output.IsEffectivelyVisible);
        output.Focus();
        await Pump(Settling);

        Press(window, PhysicalKey.Enter);
        await Pump(Settling);
        Assert.True(output.Flyout!.IsOpen);
        var headers = window.GetVisualDescendants().OfType<MenuItem>().Where(i => i.IsEffectivelyVisible && i.Bounds.Height > 0).Select(i => i.Header as string).ToList();
        Assert.Equal(["Gutscheinliste drucken oder als PDF speichern …", "Listen exportieren …"], headers);

        // Die Pfeile erreichen jeden Befehl.
        var reached = new List<string?>();
        if (Focused(window) is not MenuItem)
        {
            Press(window, PhysicalKey.ArrowDown);
            await Pump();
        }

        for (var step = 0; step < 2; step++)
        {
            reached.Add((Focused(window) as Control)?.Name);
            Press(window, PhysicalKey.ArrowDown);
            await Pump();
        }

        Assert.Equal(["PosVoucherListItem", "PosExportItem"], reached);

        Press(window, PhysicalKey.Escape);
        await Pump(Settling);
        Assert.False(output.Flyout.IsOpen);
        Assert.Same(output, Focused(window));
        return shell.Pos;
    }, Api());

    [Fact]
    public Task Kassa_Gutscheinliste_schliesst_mit_Esc_und_weicht_einem_Dialog() => Render("hell", "kassa-gutscheinliste-esc", async (window, main) =>
    {
        await SignedInCalendar(main);
        var shell = (ShellViewModel)main.Content!;
        await shell.CheckoutAsync(SpaSample.Paying);
        await Pump(Settling);
        var page = window.GetVisualDescendants().OfType<PosView>().First();
        var output = Named<Button>(page, "PosOutputButton");
        var popup = page.GetVisualDescendants().OfType<Popup>().Single(p => p.Child is Border { Name: "VoucherListCard" });
        output.Focus();
        shell.Pos.ToggleVoucherListCommand.Execute(null);
        await Pump(Settling);
        Assert.True(popup.IsOpen);

        // Ein Dialog verdeckt die Karte, statt unter ihr zu stehen; danach ist sie samt Eingaben wieder da.
        shell.Pos.VoucherList!.Expiring = true;
        var asked = main.DialogHost.AskAsync(new ConfirmRequest("Test", "Test", "Weiter"));
        await Pump(Settling);
        Assert.False(popup.IsOpen);
        Press(window, PhysicalKey.Escape);
        await Pump(Settling);
        await asked;
        Assert.Equal((true, true), (popup.IsOpen, shell.Pos.VoucherList?.Expiring));

        // Esc schließt zuerst die aufgeklappte Liste in der Karte, dann die Karte; der Fokus geht zum Knopf zurück.
        var status = Named<ComboBox>((Border)popup.Child!, "VoucherListStatus");
        status.Focus();
        status.IsDropDownOpen = true;
        await Pump(Settling);
        Press(window, PhysicalKey.Escape);
        await Pump(Settling);
        Assert.Equal((false, true), (status.IsDropDownOpen, popup.IsOpen));
        Press(window, PhysicalKey.Escape);
        await Pump(Settling);
        Assert.False(popup.IsOpen);
        Assert.Null(shell.Pos.VoucherList);
        Assert.Same(output, Focused(window));
        return shell.Pos;
    }, Api());

    [Fact]
    public Task Kassa_Given_Online_Zahlungen_geoeffnet_Then_Gutscheine_und_Erstattungen_mit_Stand() => Render("hell", "kassa-online-zahlungen", async (window, main) =>
    {
        await SignedInCalendar(main);
        var shell = (ShellViewModel)main.Content!;
        await shell.CheckoutAsync(SpaSample.Paying);
        await Pump(Settling);
        var page = window.GetVisualDescendants().OfType<PosView>().First();
        Assert.Equal("Online-Zahlungen", AutomationProperties.GetName(Named<Button>(page, "OnlinePaymentsButton")));
        var popup = page.GetVisualDescendants().OfType<Popup>().Single(p => p.Child is Border { Name: "OnlinePaymentsCard" });

        await shell.Pos.ToggleOnlinePaymentsCommand.ExecuteAsync(null);
        await Pump(Settling);

        Assert.True(popup.IsOpen);
        var texts = ((Border)popup.Child!).GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text).ToList();
        Assert.Contains("Wertgutschein 50,00 € · 19.10.2026 09:12", texts);
        Assert.Contains("Erstattungen", texts);
        return shell.Pos;
    }, PosOnlinePaymentsTests.WithPayments(Api()));
}
