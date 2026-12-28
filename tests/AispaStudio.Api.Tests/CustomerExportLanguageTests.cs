using AispaStudio.Api.Exports;
using AispaStudio.Contracts;

namespace AispaStudio.Api.Tests;

/// <summary>Sprache des Gastes in den Kundenexporten: Die deutschen Namen stehen im Export selbst, nicht im Textkatalog der App.</summary>
public sealed class CustomerExportLanguageTests
{
    [Fact]
    public void Jedes_Sprachkuerzel_hat_im_Export_einen_eigenen_Namen_und_nur_ohne_Sprache_steht_Deutsch()
    {
        var names = GuestLanguages.Codes.Select(CustomerExports.Language).ToList();

        Assert.DoesNotContain("Deutsch", names);
        Assert.Equal(GuestLanguages.Codes.Count, names.Distinct().Count());
        Assert.Equal(["Deutsch", "Deutsch"], new[] { null, "de" }.Select(CustomerExports.Language));
    }
}
