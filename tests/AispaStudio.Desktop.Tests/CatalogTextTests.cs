using System.Text.RegularExpressions;
using AispaStudio.Desktop.Localization;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Data.Converters;

namespace AispaStudio.Desktop.Tests;

/// <summary>Sätze aus dem Katalog um gebundene Werte (<see cref="CatalogText"/>), der Ersatz für <c>StringFormat</c> mit deutschem Text.</summary>
public sealed partial class CatalogTextTests
{
    private sealed record Source(string? Phone);

    [Fact]
    public Task Satz_um_den_Wert_steht_wie_mit_StringFormat_da_auch_ohne_Wert() => ViewTests.Session.Dispatch(() =>
    {
        const string Key = "customers.view.copyPhoneName";
        string? Shown(object source, string path, IValueConverter converter)
        {
            var block = new TextBlock { DataContext = source };
            block.Bind(TextBlock.TextProperty, new ReflectionBinding(path) { Converter = converter, ConverterParameter = Key });
            return block.Text;
        }

        Assert.Equal(UiText.T(Key, new { value = "0664 1" }), Shown(new Source("0664 1"), nameof(Source.Phone), CatalogText.Sentence));
        Assert.Equal(UiText.T(Key, new { value = "" }), Shown(new Source(null), nameof(Source.Phone), CatalogText.Sentence));
        Assert.Equal(UiText.T(Key, new { value = "0" }), Shown(new Source(null), nameof(Source.Phone), CatalogText.SentenceOrZero));
        Assert.Equal(UiText.T(Key, new { value = "–" }), Shown(new Source(null), nameof(Source.Phone), CatalogText.SentenceOrDash));
        Assert.Equal("", Shown(new Source(null), nameof(Source.Phone), CatalogText.SentenceOrNothing));
        Assert.Equal(UiText.T(Key), Shown(new Source(null), nameof(Source.Phone), CatalogText.ValueOrText));
    }, TestContext.Current.CancellationToken);

    /// <summary>Den Schlüssel im <c>ConverterParameter</c> prüft weder der Analyzer noch die Prüfung der <c>{loc:T}</c>.</summary>
    [Fact]
    public void Jeder_Schluessel_an_einem_Satzkonverter_steht_im_Katalog_mit_Platz_fuer_den_Wert()
    {
        var views = Directory.EnumerateFiles(Path.Combine(ArchitectureScan.RepoRoot, "src", "AispaStudio.Desktop"), "*.axaml", SearchOption.AllDirectories);
        var uses = views.SelectMany(file => ConverterUse().Matches(File.ReadAllText(file))).ToList();

        Assert.NotEmpty(uses);
        Assert.All(uses, use =>
        {
            var key = use.Groups["key"].Value;
            var converter = use.Groups["converter"].Value;
            var text = converter == "Count" ? UiText.T(key, new { count = 4711 }) : UiText.T(key, new { value = "4711" });
            Assert.NotEqual("⚠", text);
            Assert.True(converter == "ValueOrText" || text.Contains("4711", StringComparison.Ordinal), key);
        });
    }

    [GeneratedRegex(@"loc:CatalogText\.(?<converter>\w+)\},\s*ConverterParameter=(?<key>[\w.]+)")]
    private static partial Regex ConverterUse();
}
