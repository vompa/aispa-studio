using AispaStudio.Contracts;
using AispaStudio.Desktop.Views;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>
/// design.md Abschnitt 6 Punkt 3: Alle Blöcke einer Seite teilen dieselbe rechte Kante. Im breiten Fenster endet der Kopf einer Maske dort, wo ihr gedeckelter Inhalt endet, nicht am Fensterrand.
/// </summary>
public sealed partial class ViewTests
{
    private static StubApi HeaderEdgeApi() => AdminSubscriptionsApi()
        .On("GET /api/pos/registers", new[] { PracticeRegister })
        .On("GET /api/pos/fiscal/providers?country=AT", new[] { HandbookProvider(FiscalCountry.AT) });

    private static void AssertSameRightEdge(Window window, string mask, Control header, Control content)
    {
        Assert.True(header.IsEffectivelyVisible && content.IsEffectivelyVisible, $"{mask}: Kopf oder Inhalt ist nicht sichtbar");
        Assert.True(RightOf(window, content) < window.Bounds.Width - 200, $"{mask}: Der Inhalt ist in diesem Fenster nicht gedeckelt, der Test prüft nichts");
        var (headerEdge, contentEdge) = (RightOf(window, header), RightOf(window, content));
        Assert.True(Math.Abs(headerEdge - contentEdge) <= 1, $"{mask}: Der Kopf endet bei {headerEdge:0}, der Inhalt bei {contentEdge:0}");
    }

    [Fact]
    public Task Im_breiten_Fenster_endet_der_Kopf_von_Kunden_Kassen_und_Kalender_Abos_an_der_Kante_des_Inhalts() =>
        Render("hell", "kopfkante-kunden", async (window, main) =>
        {
            var shell = await OpenAdminSubscriptions(window, main);
            await SetWindowSize(window, 2560, 1300);
            var subscriptions = window.GetVisualDescendants().OfType<SubscriptionsView>().Single();
            var add = subscriptions.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "NewButton");
            AssertSameRightEdge(window, "Kalender-Abos", add, Named<StackPanel>(window, "Footer"));
            SaveShot(window, "kopfkante-kalender-abos", "hell");

            shell.AdminPage.Show("masterData", "registers");
            await Pump(Settling);
            await Pump(Settling);
            var registers = window.GetVisualDescendants().OfType<RegistersView>().Single();
            var card = registers.GetVisualDescendants().OfType<Border>().Where(border => border.Classes.Contains("card") && border.IsEffectivelyVisible).MaxBy(border => RightOf(window, border))!;
            AssertSameRightEdge(window, "Kassen", Named<Button>(window, "CreateRegisterButton"), card);
            SaveShot(window, "kopfkante-kassen", "hell");

            await shell.ShowCustomerAsync(SpaSample.Customers[0].Id);
            await Pump(Settling);
            var customers = window.GetVisualDescendants().OfType<CustomersView>().Single();
            var create = customers.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "NewButton");
            AssertSameRightEdge(window, "Kunden", create, Named<Border>(window, "CustomerCard"));
            return shell;
        }, HeaderEdgeApi());
}
