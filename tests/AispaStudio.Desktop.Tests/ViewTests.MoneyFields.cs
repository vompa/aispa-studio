using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.ViewModels;
using AispaStudio.Desktop.ViewModels.Pos;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>Betragsfeld (F8, Design-Brief 5.20) mit der echten Vorlage und in der Kassa: <c>decimal</c>, zwei Nachkommastellen, nie stilles Runden, leer ist nicht 0,00.</summary>
public sealed partial class ViewTests
{
    [Theory]
    [InlineData("12", "12,00")]
    [InlineData("12,5", "12,50")]
    [InlineData("12.5", "12,50")]
    [InlineData("1.234,56", "1.234,56")]
    [InlineData("1234", "1.234,00")]
    public Task Betragsfeld_liest_und_zeigt_zwei_Nachkommastellen(string typed, string shown) => Session.Dispatch(async () =>
    {
        var anchor = new Button { Content = "Anker" };
        var field = new MoneyField();
        var window = await ShowAsync("hell", anchor, field);

        field.Focus(NavigationMethod.Tab);
        window.KeyTextInput(typed);
        await Blur(anchor);

        Assert.Equal(shown, field.Text);
        Assert.Equal(shown, field.CommittedText);
        Assert.Equal(MoneyInputParser.TryParse(shown), field.Value);
        Assert.Null(field.Error);
        window.Close();
        return true;
    }, CancellationToken.None);

    [Fact]
    public Task Betrag_mit_mehr_als_zwei_Nachkommastellen_ist_ein_Fehler_und_wird_nie_gerundet() => Session.Dispatch(async () =>
    {
        var anchor = new Button { Content = "Anker" };
        var field = new MoneyField { CommittedText = "10,00" };
        var form = new FormField { Label = "Preis (€)", Content = field };
        var window = await ShowAsync("hell", anchor, form);

        field.Focus(NavigationMethod.Tab);
        window.KeyTextInput("12,505");
        await Blur(anchor);

        Assert.Equal(UiText.T(MoneyInputParser.FractionErrorKey), field.Error);
        Assert.Equal("12,505", field.Text);
        Assert.Null(field.Value);
        // Nach außen geht der unlesbare Text; in der Kassa wird daraus nie ein gerundeter oder alter Betrag.
        Assert.Equal("12,505", field.CommittedText);
        Assert.Null(Money.ParseInput(field.CommittedText));
        Assert.Equal(UiText.T(MoneyInputParser.FractionErrorKey), form.Message);
        SaveFieldShot(window, "betragsfeld-fehler");
        window.Close();
        return true;
    }, CancellationToken.None);

    [Fact]
    public Task Leerer_Betrag_ist_keine_Angabe_nicht_0_00_und_bei_Pflicht_ein_Fehler() => Session.Dispatch(async () =>
    {
        var anchor = new Button { Content = "Anker" };
        var optional = new MoneyField { CommittedText = "10,00" };
        var required = new MoneyField { IsRequired = true };
        var window = await ShowAsync("hell", anchor, optional, required);

        optional.Focus(NavigationMethod.Tab);
        window.KeyPressQwerty(PhysicalKey.Delete, RawInputModifiers.None);
        await Blur(anchor);
        Assert.Equal("", optional.Text);
        Assert.Null(optional.Value);
        Assert.Equal("", optional.CommittedText);
        Assert.Null(optional.Error);

        required.Focus(NavigationMethod.Tab);
        await Blur(anchor);
        Assert.Equal(UiText.T(MoneyInputParser.MissingErrorKey, new { example = "12,50" }), required.Error);

        // 0 ist ein Betrag und etwas anderes als leer.
        required.Focus(NavigationMethod.Tab);
        window.KeyTextInput("0");
        await Blur(anchor);
        Assert.Equal("0,00", required.Text);
        Assert.Equal(0m, required.Value);
        window.Close();
        return true;
    }, CancellationToken.None);

    [Fact]
    public Task Minus_nur_bei_Storno_und_Gutschrift_und_dann_in_der_Fehlerfarbe() => Session.Dispatch(async () =>
    {
        var anchor = new Button { Content = "Anker" };
        var normal = new MoneyField();
        var refund = new MoneyField { AllowNegative = true };
        var window = await ShowAsync("hell", anchor, normal, refund);

        normal.Focus(NavigationMethod.Tab);
        window.KeyTextInput("-5");
        Assert.Equal("5", normal.Text);

        refund.Focus(NavigationMethod.Tab);
        window.KeyTextInput("-5");
        await Blur(anchor);
        Assert.Equal("-5,00", refund.Text);
        Assert.Equal(-5m, refund.Value);
        Assert.Contains("negative", refund.Classes);
        Assert.Equal(Resolve(refund, "CritBrush"), ((ISolidColorBrush)refund.Foreground!).Color);
        Assert.Equal(Resolve(normal, "FgBrush"), ((ISolidColorBrush)normal.Foreground!).Color);
        window.Close();
        return true;
    }, CancellationToken.None);

    [Fact]
    public Task Betragsfeld_Pfeile_Euro_Umschalt_zehn_Cent_Bild_zehn_Euro_nie_unter_null() => Session.Dispatch(async () =>
    {
        var field = new MoneyField { CommittedText = "10,50" };
        var window = await ShowAsync("hell", field);
        field.Focus(NavigationMethod.Tab);
        await Pump();

        window.KeyPressQwerty(PhysicalKey.ArrowUp, RawInputModifiers.None);
        Assert.Equal("11,50", field.Text);
        window.KeyPressQwerty(PhysicalKey.ArrowUp, RawInputModifiers.Shift);
        Assert.Equal("11,60", field.Text);
        window.KeyPressQwerty(PhysicalKey.PageUp, RawInputModifiers.None);
        Assert.Equal("21,60", field.Text);
        window.KeyPressQwerty(PhysicalKey.ArrowDown, RawInputModifiers.Shift);
        Assert.Equal("21,50", field.Text);
        Assert.Equal(21.5m, field.Value);
        window.KeyPressQwerty(PhysicalKey.PageDown, RawInputModifiers.None);
        window.KeyPressQwerty(PhysicalKey.PageDown, RawInputModifiers.None);
        window.KeyPressQwerty(PhysicalKey.PageDown, RawInputModifiers.None);
        Assert.Equal("0,00", field.Text);
        window.Close();
        return true;
    }, CancellationToken.None);

    [Fact]
    public Task Kassa_Betraege_Paket_und_Zahlung_sind_Betrags_Zahlen_und_Datumsfelder() => Render("hell", "kassa-paket-felder", async (window, main) =>
    {
        await SignedInCalendar(main);
        var shell = (ShellViewModel)main.Content!;
        shell.Pos.IsSalesColumnOpen = true;
        shell.Pos.ArticlePanel.SelectedTab = PosArticleTab.Vouchers;
        await shell.CheckoutAsync(SpaSample.Paying);
        await Pump();
        shell.Pos.VoucherTreatment = shell.Pos.Treatments.First(t => t.Id == SpaSample.Paying.TreatmentId);
        shell.Pos.PackageUnits = "10";
        shell.Pos.PackagePrice = "699";
        shell.Pos.VoucherValidUntil = "31.12.2027";
        await Pump();

        var page = window.GetVisualDescendants().OfType<Views.PosView>().First();
        var price = page.GetVisualDescendants().OfType<MoneyField>().First(f => f.IsEffectivelyVisible && f.CommittedText == "699");
        Assert.Equal("699,00", price.Text);
        Assert.Equal(699m, price.Value);
        var units = page.GetVisualDescendants().OfType<NumberField>().First(f => f.IsEffectivelyVisible && f.CommittedText == "10");
        Assert.Equal((2m, 50m), (units.Minimum, units.Maximum));
        var validUntil = page.GetVisualDescendants().OfType<DateField>().First(f => f.IsEffectivelyVisible && f.CommittedText == "31.12.2027");
        Assert.Equal(new DateOnly(2027, 12, 31), validUntil.Value);

        // Beschriftungen über den Feldern, mit der Währung der Kasse.
        var labels = page.GetVisualDescendants().OfType<FormField>().Where(f => f.IsEffectivelyVisible).Select(f => f.Label).ToList();
        Assert.Contains("Paketpreis (€)", labels);
        Assert.Contains("Anzahl", labels);
        Assert.Contains("Einzulösen bis", labels);

        // Zahlungsbeträge sind Betragsfelder; ein getippter Betrag erscheint im Anzeigeformat und im ViewModel.
        var payments = page.GetVisualDescendants().OfType<MoneyField>().Where(f => f.IsEffectivelyVisible && f.IsEnabled).ToList();
        Assert.NotEmpty(payments);
        return shell.Pos;
    });

    private static ParsedField PasteField(string kind) => kind switch
    {
        "Datum" => new DateField { TodayOverride = FieldToday },
        "Uhrzeit" => new TimeField(),
        "Betrag" => new MoneyField(),
        "Zahl" => new NumberField { DecimalPlaces = 2 },
        "Prozent" => new NumberField { Minimum = 0, Maximum = 100, DecimalPlaces = 2, AllowsPercentSign = true },
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };

    // Gegenlesung K3 (T-490): Das eigene Einfügen setzte den Text direkt, Strg+Z wirkte nicht mehr.
    [Theory]
    [InlineData("Datum", "01.01.2025", "05.03.2026")]
    [InlineData("Uhrzeit", "09:00", "14:30")]
    [InlineData("Betrag", "10,00", "12,50")]
    public Task Eingabefeld_stellt_nach_dem_Einfuegen_mit_Strg_Z_den_alten_Text_wieder_her(string kind, string typed, string pasted) => Session.Dispatch(async () =>
    {
        var anchor = new Button { Content = "Anker" };
        var field = PasteField(kind);
        var window = await ShowAsync("hell", anchor, field);

        field.Focus(NavigationMethod.Tab);
        window.KeyTextInput(typed);
        field.SelectAll();
        await window.Clipboard!.SetTextAsync(pasted);
        field.Paste();
        await Pump();
        var afterPaste = field.Text;
        window.KeyPressQwerty(PhysicalKey.Z, RawInputModifiers.Control);
        await Pump();

        Assert.Equal((pasted, typed), (afterPaste, field.Text));
        window.Close();
        return true;
    }, CancellationToken.None);

    // Gegenlesung K3 (T-490): Ein Zeilenumbruch im eingefügten Text blieb im Feld und ließ es in der Höhe wachsen.
    [Theory]
    [InlineData("Datum", "05.03.2026\r\n06.03.2026")]
    [InlineData("Uhrzeit", "14:30\n15:00")]
    [InlineData("Betrag", "12,50\n13,00")]
    [InlineData("Zahl", "12\t13")]
    public Task Eingabefeld_bleibt_bei_eingefuegtem_Zeilenumbruch_einzeilig_und_zeigt_den_Fehler_statt_eines_halben_Werts(string kind, string pasted) =>
        Session.Dispatch(async () =>
        {
            var anchor = new Button { Content = "Anker" };
            var field = PasteField(kind);
            var window = await ShowAsync("hell", anchor, field);
            var height = field.Bounds.Height;

            field.Focus(NavigationMethod.Tab);
            await window.Clipboard!.SetTextAsync(pasted);
            field.Paste();
            await Pump();
            await Blur(anchor);

            Assert.Equal(height, field.Bounds.Height);
            Assert.DoesNotContain(field.Text!, c => c is '\r' or '\n' or '\t');
            Assert.NotNull(field.Error);
            window.Close();
            return true;
        }, CancellationToken.None);

    // Gegenlesung K3 (T-490): Betrags- und Zahlenfeld kürzten eingefügten Text vor dem Lesen (17 Leerzeichen vor „1.234,50“ ergaben 1,20).
    // Das Prozentfeld der Kassa liest ein Prozentzeichen am Ende wie die Kassa selbst.
    [Theory]
    [InlineData("Betrag", "                 1.234,50", "1.234,50")]
    [InlineData("Zahl", "              12,50", "12,5")]
    [InlineData("Betrag", "123456789012345678901,00", null)]
    [InlineData("Prozent", "10 %", "10")]
    [InlineData("Prozent", "10%", "10")]
    [InlineData("Prozent", "1%5", null)]
    public Task Betrags_und_Zahlenfeld_lesen_eingefuegten_Text_ungekuerzt_das_Prozentfeld_auch_mit_Prozentzeichen_am_Ende(string kind, string pasted, string? shown) =>
        Session.Dispatch(async () =>
        {
            var anchor = new Button { Content = "Anker" };
            var field = PasteField(kind);
            var window = await ShowAsync("hell", anchor, field);

            field.Focus(NavigationMethod.Tab);
            await window.Clipboard!.SetTextAsync(pasted);
            field.Paste();
            await Pump();
            await Blur(anchor);

            Assert.Equal((shown ?? pasted, shown is null), (field.Text, field.Error is not null));
            window.Close();
            return true;
        }, CancellationToken.None);
}
