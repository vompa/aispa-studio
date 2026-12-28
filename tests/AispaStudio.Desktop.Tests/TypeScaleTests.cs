using AispaStudio.Contracts;
using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels;
using Avalonia;

namespace AispaStudio.Desktop.Tests;

/// <summary>P4a (T-155): die drei Schriftgrößen und ihre Zuordnung zur Windows-Textgröße.</summary>
public sealed class TypeScaleTests
{
    private sealed class FixedTextScale(double factor) : ISystemTextScale
    {
        public double Factor => factor;
    }

    [Theory]
    [InlineData(1.00, TextSize.Normal)]
    [InlineData(1.10, TextSize.Normal)]
    [InlineData(1.11, TextSize.Large)]
    [InlineData(1.30, TextSize.Large)]
    [InlineData(1.31, TextSize.ExtraLarge)]
    [InlineData(2.25, TextSize.ExtraLarge)]
    public void Windows_Textgroesse_wird_an_den_Grenzen_der_richtigen_Stufe_zugeordnet(double factor, TextSize expected) =>
        Assert.Equal(expected, TypeScale.ForFactor(factor));

    [Theory]
    [InlineData(TextSize.Normal, 1.0)]
    [InlineData(TextSize.Large, 1.15)]
    [InlineData(TextSize.ExtraLarge, 1.3)]
    public void Der_Faktor_der_Kalender_Geometrie_hat_je_Stufe_den_vorgesehenen_Wert(TextSize size, double expected) =>
        Assert.Equal(expected, TypeScale.LayoutFactor(size));

    [Theory]
    [InlineData(TextSize.Normal, 130)]
    [InlineData(TextSize.Large, 130)]
    [InlineData(TextSize.ExtraLarge, 130)]
    public void Die_Breite_des_Datumsfelds_kommt_aus_der_Stufe(TextSize size, double minimum) =>
        Assert.True(TypeScale.For(size)["DateFieldWidth"] >= minimum);

    private sealed class ChangingTextScale(double factor) : ISystemTextScale
    {
        public double Factor { get; set; } = factor;
    }

    [Fact]
    public async Task Aus_einem_fremden_Thread_werden_die_Anwendungsressourcen_nicht_angefasst()
    {
        var controller = new TypeScaleController(new FixedTextScale(1.0));
        var normal = TypeScale.For(TextSize.Normal);
        var (key, large) = TypeScale.For(TextSize.ExtraLarge).First(p => !Equals(p.Value, normal[p.Key]));

        await ViewTests.Session.Dispatch(() =>
        {
            controller.Choose(TextSize.ExtraLarge);
            Assert.Equal((object)large, Application.Current!.Resources[key]);

            // Ein anderer Thread, wie ein Test außerhalb der Oberflächen-Sitzung: weder Ausnahme noch Änderung.
            Exception? thrown = null;
            var foreign = new Thread(() => thrown = Record.Exception(() => controller.Choose(TextSize.Normal)));
            foreign.Start();
            foreign.Join();

            Assert.Null(thrown);
            Assert.Equal((object)large, Application.Current!.Resources[key]);
        }, TestContext.Current.CancellationToken);
    }

    [Fact]
    public void Wie_Windows_liest_die_Systemstufe_nur_bei_der_Wahl_und_nicht_bei_jedem_Zugriff()
    {
        var system = new ChangingTextScale(1.0);
        var controller = new TypeScaleController(system);
        controller.Choose(null);

        system.Factor = 1.5;
        Assert.Equal(TextSize.Normal, controller.Effective);

        controller.Choose(null);
        Assert.Equal(TextSize.ExtraLarge, controller.Effective);
    }

    [Fact]
    public void Der_Zoom_der_Hilfe_folgt_der_Stufe_beim_Start_und_beim_Wechsel_zur_Laufzeit()
    {
        var controller = new TypeScaleController(new FixedTextScale(1.0));
        var help = new HelpViewModel(() => null, typeScale: controller);
        help.FollowTypeScale();
        var changes = new List<double>();
        help.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(HelpViewModel.ZoomFactor))
            {
                changes.Add(help.ZoomFactor);
            }
        };
        Assert.Equal(1.0, help.ZoomFactor);

        controller.Choose(TextSize.Large);
        controller.Choose(TextSize.ExtraLarge);
        controller.Choose(null);

        Assert.Equal([1.15, 1.3, 1.0], changes);
        Assert.Equal(1.3, new HelpViewModel(() => null, typeScale: new TypeScaleController(new FixedTextScale(1.5))).ZoomFactor);
    }

    [Fact]
    public void Ohne_Wahl_gilt_die_Stufe_von_Windows_und_eine_eigene_Wahl_hat_Vorrang()
    {
        var controller = new TypeScaleController(new FixedTextScale(1.25));
        Assert.Null(controller.Choice);
        Assert.Equal(TextSize.Large, controller.Effective);

        controller.Choose(TextSize.Normal);
        Assert.Equal(TextSize.Normal, controller.Effective);

        controller.Choose(null);
        Assert.Equal(TextSize.Large, controller.Effective);
    }
}
