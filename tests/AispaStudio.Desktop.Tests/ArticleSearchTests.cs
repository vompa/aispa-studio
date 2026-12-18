using AispaStudio.Desktop.ViewModels.Pos;

namespace AispaStudio.Desktop.Tests;

/// <summary>Suche der Kassa nach Artikeln (T-347): alle Wörter, Reihenfolge egal, „oel“ findet „Öl“, Rang und Halbfett-Bereiche.</summary>
public sealed class ArticleSearchTests
{
    private static readonly ArticleSearchItem[] Items =
    [
        new(Guid.NewGuid(), "Massageöl Lavendel 100 ml", null, "Massageöle"),
        new(Guid.NewGuid(), "Öl für die Haut", null, null),
        new(Guid.NewGuid(), "Gesichtscreme Hydro 50 ml", null, "Gesicht"),
        new(Guid.NewGuid(), "Fußbalsam Urea 100 ml", null, null),
        new(Guid.NewGuid(), "Duftkerze Sandelholz", "4012345000017", "Raumduft"),
        new(Guid.NewGuid(), "Badesalz,Rosmarin 500 g", null, null),
    ];

    [Theory]
    [InlineData("oel", "Öl für die Haut|Massageöl Lavendel 100 ml", "[Öl] für die Haut")]
    [InlineData("öl", "Öl für die Haut|Massageöl Lavendel 100 ml", "[Öl] für die Haut")]
    [InlineData("rosmarin", "Badesalz,Rosmarin 500 g", "Badesalz,[Rosmarin] 500 g")]
    [InlineData("fuss", "Fußbalsam Urea 100 ml", "[Fuß]balsam Urea 100 ml")]
    [InlineData("lavendel massage", "Massageöl Lavendel 100 ml", "[Massage]öl [Lavendel] 100 ml")]
    [InlineData("creme", "Gesichtscreme Hydro 50 ml", "Gesichts[creme] Hydro 50 ml")]
    [InlineData("hydro gesicht", "Gesichtscreme Hydro 50 ml", "[Gesicht]screme [Hydro] 50 ml")]
    [InlineData("100", "Fußbalsam Urea 100 ml|Massageöl Lavendel 100 ml", "Fußbalsam Urea [100] ml")]
    [InlineData("40123", "Duftkerze Sandelholz", "Duftkerze Sandelholz")]
    [InlineData("raumduft", "Duftkerze Sandelholz", "Duftkerze Sandelholz")]
    [InlineData("xyz", "", null)]
    public void Findet_nach_Rang_und_Name_und_liefert_die_Bereiche_fuer_das_Halbfett(string query, string expectedNames, string? expectedMarked)
    {
        var hits = ArticleSearch.Find(Items, query);

        var names = hits.Select(h => Items.Single(i => i.Id == h.Id).Name);
        Assert.Equal(expectedNames, string.Join('|', names));
        if (expectedMarked is not null)
        {
            Assert.Equal(expectedMarked, string.Concat(hits[0].Segments.Select(s => s.IsMatch ? $"[{s.Text}]" : s.Text)));
        }
    }
}
