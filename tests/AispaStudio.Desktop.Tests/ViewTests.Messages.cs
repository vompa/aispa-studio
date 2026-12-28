using System.Net;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.ViewModels;
using AispaStudio.Desktop.Views;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>Meldungen in Posteingang und Kassa als InfoBar mit Symbol und Ansage (Runde R01, Slice 05: W33, W46; meldungen.md M6).</summary>
public sealed partial class ViewTests
{
    private static InfoBar VisibleInfoBar(Control root, string message)
        => root.GetVisualDescendants().OfType<InfoBar>().Single(b => b.IsEffectivelyVisible && b.Message == message);

    [Fact]
    public Task Posteingang_Fehlermeldung_steht_als_InfoBar_unter_dem_Kopf_und_im_Bild() => Render("hell", "posteingang-fehler", async (window, main) =>
    {
        var detail = await OpenInboxDetail(window, main);
        var shell = (ShellViewModel)main.Content!;
        Assert.Same(shell.Confirmation, shell.Inbox.Toast);
        var view = VisibleInbox(window);
        // „Als erledigt markieren“ steht am Ende: Wer klickt, hat dorthin gerollt.
        var scroll = Named<Button>(view, "DismissButton").GetVisualAncestors().OfType<ScrollViewer>().First();
        Assert.True(scroll.Extent.Height > scroll.Viewport.Height + 100, "Die Nachricht muss länger sein als der sichtbare Bereich");
        scroll.ScrollToEnd();
        await Pump();
        await detail.DismissCommand.ExecuteAsync(null);
        await Pump(Settling);
        Assert.True(detail.NoticeIsError);

        var bar = VisibleInfoBar(view, detail.Notice!);
        Assert.Equal(InfoBarSeverity.Error, bar.Severity);
        Assert.Equal(AutomationLiveSetting.Assertive, AutomationProperties.GetLiveSetting(bar));
        var stack = (StackPanel)bar.Parent!;
        Assert.Equal(["InboxHeader", "NoticeBar", "MessageCard"], stack.Children.Take(3).Select(c => c.Name));
        var shown = BoundsIn(bar, scroll);
        Assert.True(shown.Top >= 0 && shown.Bottom <= scroll.Viewport.Height, $"Die Meldung liegt außerhalb des sichtbaren Bereichs: {shown}");
        return detail;
    }, Api().On($"GET /api/inbox/{SpaSample.InboxMailId}", SpaSample.InboxMail() with { Body = string.Join("\n", Enumerable.Repeat("Bitte um einen Termin am Nachmittag.", 40)) })
        .On($"POST /api/inbox/{SpaSample.InboxMailId}/dismiss", null, HttpStatusCode.InternalServerError));

    [Fact]
    public Task Kassa_abgelehnte_Kartenzahlung_zeigt_Fehlersymbol_und_wird_sofort_angesagt() => Render("hell", "kassa-terminal-abgelehnt", async (window, main) =>
    {
        var card = await StartCardPayment(main);
        Assert.Equal("Nicht genehmigt: Falsche PIN", card.TerminalText);

        var bar = VisibleInfoBar(window.GetVisualDescendants().OfType<PosView>().First(), card.TerminalText);
        Assert.Equal(InfoBarSeverity.Error, bar.Severity);
        Assert.Contains(bar.GetVisualDescendants().OfType<Icon>(), i => i.IsEffectivelyVisible && i.Data == Icons.ErrorCircle);
        Assert.Equal(AutomationLiveSetting.Assertive, AutomationProperties.GetLiveSetting(bar));
        return card;
    }, Api().On($"GET /api/pos/card-payments/{CardId}", Card(CardPaymentStatus.Declined) with { Message = "Falsche PIN" }));

    [Fact]
    public Task Kassa_genehmigte_Kartenzahlung_wird_hoeflich_angesagt() => Render("hell", "kassa-terminal-genehmigt", async (window, main) =>
    {
        var card = await StartCardPayment(main);
        Assert.True(card.IsApproved);

        var bar = VisibleInfoBar(window.GetVisualDescendants().OfType<PosView>().First(), card.TerminalText);
        Assert.Equal(InfoBarSeverity.Success, bar.Severity);
        Assert.Equal(AutomationLiveSetting.Polite, AutomationProperties.GetLiveSetting(bar));
        Assert.Contains(bar.GetVisualDescendants().OfType<Button>(), b => b.IsEffectivelyVisible && b.Content as string == "Kartenzahlung stornieren");
        var shell = (ShellViewModel)main.Content!;
        Assert.Same(shell.Pos.CancelCardPaymentCommand, bar.ActionCommand);
        Assert.Same(card, bar.ActionParameter);
        return card;
    });

    private static async Task<PaymentEntry> StartCardPayment(MainViewModel main)
    {
        await SignedInCalendar(main);
        var shell = (ShellViewModel)main.Content!;
        await shell.CheckoutAsync(SpaSample.Paying);
        await Pump();
        var card = shell.Pos.Payments.First(p => p.IsCard);
        await shell.Pos.StartCardPaymentCommand.ExecuteAsync(card);
        await Pump();
        return card;
    }
}
