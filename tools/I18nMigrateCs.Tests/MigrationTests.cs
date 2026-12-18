using System.Text;
using Microsoft.CodeAnalysis.CSharp;

namespace I18nMigrateCs.Tests;

public sealed class MigrationTests
{
    private const string Bases = """
        namespace Demo;
        public abstract class ViewModelBase { }
        public abstract class LocalizedViewModel : ViewModelBase { }
        """;

    [Fact]
    public void Sichere_Orte_werden_ersetzt_und_der_Text_steht_zeichengleich_im_Katalog()
    {
        const string Sample = """
            namespace Demo;

            public sealed class StockOrdersViewModel : LocalizedViewModel
            {
                public string? LoadError { get; set; }
                public string Url => $"api/orders/{Id}/items";
                public string Title => $"Bestellung {Order.Number} von {name}";
                public string Mode => IsOpen ? "Offene Bestellung" : "Bestellung erledigt";
                public string Pick(int n) { return n switch { 0 => "Nichts zu tun", _ => "Bitte prüfen" }; }
                public void Load(Result result) { LoadError = result.Error ?? "Die Bestellungen wurden nicht geladen."; ShowError("Nicht gesendet, bitte erneut."); }
            }
            """;

        var result = Plan(Sample);

        Assert.Equal(7, result.Entries.Count);
        Assert.All(result.Findings, f => Assert.Equal(Verdict.Replace, f.Verdict));
        Assert.Equal(["Bestellung {{number}} von {{name}}", "Offene Bestellung", "Bestellung erledigt", "Nichts zu tun", "Bitte prüfen",
            "Die Bestellungen wurden nicht geladen.", "Nicht gesendet, bitte erneut."], result.Entries.Select(e => e.Text));
        var code = Code(result);
        Assert.Contains("T(TextKeys.Keys.Stock.Orders.Title, new { number = Order.Number, name })", code, StringComparison.Ordinal);
        Assert.Contains("result.Error ?? T(TextKeys.Keys.Stock.Orders.LoadError)", code, StringComparison.Ordinal);
        Assert.Contains("ShowError(T(TextKeys.Keys.Stock.Orders.ShowError))", code, StringComparison.Ordinal);
        Assert.Equal(["stock.orders.mode", "stock.orders.mode2"], result.Entries.Skip(1).Take(2).Select(e => e.Key));
    }

    [Fact]
    public void Argumente_für_Parameter_mit_Anzeigenamen_werden_ersetzt()
    {
        const string Sample = """
            namespace Demo;
            public sealed record Tile(string Label, string Value);
            public class StockBase : LocalizedViewModel { protected void Notify(string text, int severity = 0) { } }
            public sealed class StockViewModel : StockBase
            {
                public Tile Next => new Tile("Nächster Dienst", Value);
                public string Tip => Chip(tip: "Termine ansehen");
                private string Chip(string tip) => tip;
                public void Save(Result result) { Notify("Nicht gespeichert."); ShowProblem("Meldung fehlt noch", result.Error); }
                private void ShowProblem(string title, string? message) { }
            }
            """;

        var result = Plan(Sample);

        Assert.Equal(["Nächster Dienst", "Termine ansehen", "Nicht gespeichert.", "Meldung fehlt noch"], result.Entries.Select(e => e.Text));
        Assert.All(result.Findings, f => Assert.Equal(Finding.DisplayArgument, f.Place));
        Assert.Equal(["Next", "Tip", null, null], result.Findings.Select(f => f.TranslatedProperty));
    }

    [Theory]
    [InlineData("""public void Do() => Cancel("An der Rezeption storniert"); void Cancel(string reason) { }""")]
    [InlineData("""public void Do() => Open("Neuer Termin"); void Open(string id) { }""")]
    [InlineData("""public void Do(List list) => list.Add("Datum wählen"); void Add(string text) { }""")]
    [InlineData("""public void Do(Other other) => other.Show("Datum wählen"); void Show(string text) { }""")]
    [InlineData("""public void Do() => SendAsync("Bis morgen dann"); void SendAsync(string text) { }""")]
    [InlineData("""public object Do() => new NoteRequest("Bis morgen dann"); record NoteRequest(string Text);""")]
    [InlineData("""public void Do() => Pick("Bitte wählen"); void Pick(string text) { } void Pick(string key, int n = 0) { }""")]
    public void Argumente_für_Kennungen_Server_und_Unklares_bleiben_stehen(string member)
    {
        var result = Plan($$"""
            namespace Demo;
            public sealed class StockViewModel : LocalizedViewModel
            {
                {{member}}
            }
            """);

        Assert.Equal("Methodenargument", Assert.Single(result.Findings).Reason);
        Assert.False(result.Changed);
    }

    [Theory]
    [InlineData("""public const string Title = "Lager exportieren";""", "const")]
    [InlineData("""public static string Hint() => "Keine Daten geladen";""", "static (kein Übersetzer)")]
    [InlineData("""public string Hint { get; } = "Keine Daten geladen";""", "Eigenschaftsinitialisierer (kein Übersetzer)")]
    [InlineData("""public string Hint => $"Summe {Total:N2} Euro";""", "Formatierung (:N2, :d, Ausrichtung)")]
    [InlineData("""public string Hint => $"{count} Einträge offen";""", "Mehrzahlfall (count)")]
    [InlineData("""public string Hint => $"Bestand {Format(OnHand)} Stück";""", "Ausdruck als Platzhalter")]
    [InlineData("""public bool Is(string s) => s == "Keine Daten geladen";""", "Vergleich mit dem Text (Kennung)")]
    [InlineData("""public string Hint => "Bestand von " + Name;""", "Verkettung mit + (Satzbaustein)")]
    [InlineData("""public string Url => $"api/locations/{Id}/stock order";""", "API-Pfad, URL oder Dateiname")]
    [InlineData("""public void Ask() => Confirm("Wirklich löschen?");""", "Methodenargument")]
    public void Unsichere_Orte_bleiben_mit_Grund_stehen(string member, string reason)
    {
        var result = Plan($$"""
            namespace Demo;
            public sealed class StockViewModel : LocalizedViewModel
            {
                {{member}}
            }
            """);

        var finding = Assert.Single(result.Findings);
        Assert.Equal(Verdict.Skip, finding.Verdict);
        Assert.Equal(reason, finding.Reason);
        Assert.False(result.Changed);
    }

    [Fact]
    public void Nur_das_Literal_ändert_sich_BOM_und_CRLF_bleiben()
    {
        const string Sample = "using System;\r\nusing Demo.Other;\r\n\r\nnamespace Demo;\r\n\r\n"
            + "public sealed class StockViewModel : LocalizedViewModel\r\n{\r\n    public string Hint   =>   \"Keine Daten geladen\";\r\n}\r\n"
            + "public sealed class StockRow : ViewModelBase\r\n{\r\n    public string Hint => \"Nicht ersetzt hier\";\r\n}\r\n"
            + "public sealed class Plain\r\n{\r\n    public string Hint => \"Nicht ersetzt hier\";\r\n}\r\n";
        byte[] original = [0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes(Sample)];

        var result = Plan(original);

        Assert.Equal([Verdict.Replace, Verdict.AfterBaseSwitch, Verdict.Skip], result.Findings.Select(f => f.Verdict));
        Assert.Equal([0xEF, 0xBB, 0xBF], result.Content[..3]);
        var expected = Sample
            .Replace("using Demo.Other;\r\n", "using AispaStudio.Desktop.Localization;\r\nusing Demo.Other;\r\n", StringComparison.Ordinal)
            .Replace("Hint   =>   \"Keine Daten geladen\"", "Hint   =>   T(TextKeys.Keys.Stock.View.Hint)", StringComparison.Ordinal);
        Assert.Equal(expected, Code(result));
    }

    private static FileResult Plan(string source) => Plan(Encoding.UTF8.GetBytes(source));

    private static FileResult Plan(byte[] source)
    {
        var text = Encoding.UTF8.GetString(source);
        var types = new TypeIndex([CSharpSyntaxTree.ParseText(Bases), CSharpSyntaxTree.ParseText(text)]);
        var classifier = new LiteralClassifier(new GermanText(new HashSet<string>(StringComparer.Ordinal)), types);
        return new FileMigration(classifier, new Keys(["stock.orders.saveButton.content"])).Plan("ViewModels/StockViewModel.cs", source);
    }

    private static string Code(FileResult result) => Encoding.UTF8.GetString(result.Content.AsSpan(result.Content[0] == 0xEF ? 3 : 0));
}
