using AispaStudio.Desktop.Views;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>
/// Standardknöpfe der Anmeldeseite (Runde R02, Slice 34: W4): mehrere sichtbare Standardknöpfe feuern bei Enter alle, ein Standardknopf an einem
/// verborgenen Formular hängt bei jedem Zustandswechsel mit im Fenster. Darum trägt in jedem Zustand genau ein Knopf <c>IsDefault</c>, und er ist sichtbar.
/// </summary>
public sealed partial class ViewTests
{
    [Theory]
    [InlineData("Anmeldung mit Code")]
    [InlineData("Empfangsgerät")]
    [InlineData("Empfangsgerät mit Code")]
    [InlineData("Einzelplatz")]
    [InlineData("Wiederherstellung")]
    [InlineData("Einrichtung")]
    [InlineData("Einrichtung Wiederherstellen")]
    [InlineData("Einrichtung Schritt 2")]
    [InlineData("Einrichtung Schritt 3")]
    [InlineData("Passwort wählen")]
    public Task Anmeldeseite_hat_in_jedem_Zustand_genau_einen_Standardknopf(string state) => Session.Dispatch(async () =>
    {
        var login = await LoginIn(state);
        var window = await Show(new LoginView { DataContext = login });
        var defaults = window.GetVisualDescendants().OfType<Button>().Where(b => b.IsDefault).ToList();
        var described = string.Join(", ", defaults.Select(b => $"\"{b.Content}\" sichtbar={b.IsEffectivelyVisible}"));
        window.Close();

        if (state is "Empfangsgerät")
        {
            // Das PIN-Feld schickt selbst ab (nach der letzten Ziffer oder mit Enter); einen Knopf „Anmelden“ gibt es dort nicht.
            Assert.True(defaults.Count == 0, $"{state}: kein Standardknopf neben dem PIN-Feld ({described})");
            return true;
        }

        if (state is "Einrichtung" or "Einrichtung Wiederherstellen")
        {
            // Wiederherstellen oder Verbinden ist offen (Enter löst dort nur im Feld des Bereichs aus): Enter darf nicht zu Schritt 2 springen und den offenen Bereich ausblenden.
            Assert.True(defaults.Count == 0, $"{state}: bei offenem Wiederherstellen ist Weiter kein Standardknopf ({described})");
            return true;
        }

        Assert.True(defaults.Count == 1, $"{state}: {defaults.Count} Standardknöpfe ({described})");
        Assert.True(defaults[0].IsEffectivelyVisible, $"{state}: der Standardknopf {described} ist nicht sichtbar");
        return true;
    }, CancellationToken.None);

    /// <summary>Rot, wenn nach dem Abmelden kein Feld den Fokus hat und die erste Eingabe ins Leere geht (Einzelplatz-Handtest T-433).</summary>
    [Theory]
    [InlineData("Anmeldung mit Code", "CodeBox")]
    [InlineData("Einzelplatz", "UserNameBox")]
    [InlineData("Wiederherstellung", "RecoveryUserNameBox")]
    [InlineData("Passwort wählen", "ChangePasswordBox")]
    public Task Anmeldeseite_setzt_den_Fokus_auf_das_erste_Feld(string state, string field) => Session.Dispatch(async () =>
    {
        var login = await LoginIn(state);
        var window = await Show(new LoginView { DataContext = login });
        await Pump(Settling);
        var focused = (window.FocusManager?.GetFocusedElement() as Control)?.Name;
        window.Close();

        Assert.Equal(field, focused);
        return true;
    }, CancellationToken.None);

    /// <summary>Rot, wenn der Fokus beim Wechsel der sichtbaren Anmeldung liegen bleibt oder ein neu geladener Stand jemanden beim Tippen stört (T-433).</summary>
    [Fact]
    public Task Wechsel_der_Anmeldung_setzt_den_Fokus_und_stoert_nicht_beim_Tippen() => Session.Dispatch(async () =>
    {
        var login = await LoginIn("Einzelplatz");
        var view = new LoginView { DataContext = login };
        var window = await Show(view);
        await Pump(Settling);
        string? Focused() => (window.FocusManager?.GetFocusedElement() as Control)?.Name;

        login.ToggleRecoveryCommand.Execute(null);
        await Pump(Settling);
        Assert.Equal("RecoveryUserNameBox", Focused());

        // Neue Anmeldung in derselben, schon sichtbaren Ansicht: so kommt sie nach „Erneut versuchen“.
        view.DataContext = await LoginIn("Anmeldung mit Code");
        await Pump(Settling);
        Assert.Equal("CodeBox", Focused());

        view.DataContext = await LoginIn("Einzelplatz");
        await Pump(Settling);
        var password = window.GetVisualDescendants().OfType<TextBox>().First(b => b.IsEffectivelyVisible && b.Name != "UserNameBox");
        password.Focus();
        view.DataContext = await LoginIn("Einzelplatz");
        await Pump(Settling);
        Assert.Same(password, window.FocusManager?.GetFocusedElement());
        window.Close();
        return true;
    }, CancellationToken.None);
}
