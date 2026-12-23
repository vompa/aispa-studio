using AispaStudio.Contracts;
using AispaStudio.Desktop.ViewModels;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>„Anzahlung kassieren …“ öffnet die Kassa und fragt den Betrag ab: der Fokus gehört dem Betragsfeld, nicht dem Suchfeld dahinter (T-298).</summary>
public sealed partial class ViewTests
{
    [Fact]
    public Task Anzahlung_kassieren_setzt_den_Fokus_ins_Betragsfeld_und_der_getippte_Betrag_landet_dort() => Render("hell", "kassa-anzahlung-fokus", async (window, main) =>
    {
        await SignedInCalendar(main);
        var shell = (ShellViewModel)main.Content!;
        var asking = shell.CollectDepositAsync(SpaSample.Paying);
        await Pump(Settling);

        var box = Dialog(window).GetVisualDescendants().OfType<TextBox>().Single(b => b.Name == "DialogInput");
        Assert.Same(box, Focused(window));
        // Der Vorschlag ist markiert: Tippen ersetzt ihn, statt anzuhängen.
        Assert.Equal(box.Text!.Length, Math.Abs(box.SelectionEnd - box.SelectionStart));
        window.KeyTextInput("25");
        await Pump();

        Assert.Equal("25", box.Text);
        Assert.Equal("", window.GetVisualDescendants().OfType<TextBox>().First(b => b.Name == "PosScanField").Text ?? "");

        // Enter im Betragsfeld bestätigt die Rückfrage (masken.md R13).
        var amountDialog = main.DialogHost.Current;
        Press(window, PhysicalKey.Enter);
        await Pump(Settling);
        Assert.NotSame(amountDialog, main.DialogHost.Current);
        main.DialogHost.Current?.CancelCommand.Execute(null);
        await asking;
        return shell.Pos;
    }, Api().On($"GET /api/appointments/{SpaSample.Paying.Id}/deposit/register", new RegisterDepositDto(true, 30m, 100m, "EUR", null)));
}
