using System.Text;
using System.Text.Json;
using I18nMigrateCs;
using Microsoft.CodeAnalysis.CSharp;

// Ersetzt feste deutsche Texte in C# unter ViewModels und Views auf Position durch Katalogschlüssel (ADR 0112, i18n/README.md).
// Ohne --apply ist es ein Trockenlauf mit Bericht. Aufruf aus dem Hauptordner:
//   dotnet run --project tools/I18nMigrateCs -- "ViewModels/Stock*.cs" --report .test-logs/i18n-cs.txt
//   dotnet run --project tools/I18nMigrateCs -- "ViewModels/Stock*.cs" --apply
//   python -X utf8 scripts/i18n-generate.py   (danach immer)
Console.OutputEncoding = Encoding.UTF8;
var patterns = new List<string>();
var apply = false;
string? reportPath = null;
for (var i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--apply":
            apply = true;
            break;
        case "--report" when i + 1 < args.Length:
            reportPath = args[++i];
            break;
        default:
            patterns.Add(args[i]);
            break;
    }
}

if (patterns.Count == 0)
{
    patterns.AddRange(["ViewModels/*.cs", "Views/*.cs"]);
}

var root = Directory.GetCurrentDirectory();
var app = Path.Combine(root, "src", "AispaStudio.Desktop");
var catalogPath = Path.Combine(root, "i18n", "de.json");
var tests = Path.Combine(root, "tests", "AispaStudio.Desktop.Tests");
if (!File.Exists(catalogPath) || !Directory.Exists(app))
{
    Console.Error.WriteLine("Aus dem Hauptordner des Repositorys aufrufen.");
    return 2;
}

string Relative(string path) => Path.GetRelativePath(app, path).Replace('\\', '/');
bool IsSource(string path) => !Relative(path).Split('/').Any(part => part is "bin" or "obj");

var allSources = Directory.EnumerateFiles(app, "*.cs", SearchOption.AllDirectories).Where(IsSource).ToList();
var types = new TypeIndex(allSources.Select(f => CSharpSyntaxTree.ParseText(File.ReadAllText(f, Encoding.UTF8))));
var german = GermanText.FromScanSource(File.ReadAllText(Path.Combine(tests, "ArchitectureScan.Texts.cs"), Encoding.UTF8));
var catalogJson = File.ReadAllText(catalogPath, Encoding.UTF8);
var catalog = Catalog.ReadTexts(catalogJson);
var migration = new FileMigration(new LiteralClassifier(german, types), new Keys(catalog.Keys));

var files = patterns
    .SelectMany(pattern =>
    {
        var folder = Path.GetDirectoryName(pattern) ?? "";
        return Directory.Exists(Path.Combine(app, folder))
            ? Directory.EnumerateFiles(Path.Combine(app, folder), Path.GetFileName(pattern), SearchOption.AllDirectories)
            : [];
    })
    .Where(f => IsSource(f) && Relative(f).Split('/')[0] is "ViewModels" or "Views")
    .Distinct(StringComparer.OrdinalIgnoreCase)
    .Order(StringComparer.Ordinal)
    .ToList();
if (files.Count == 0)
{
    Console.Error.WriteLine("Keine Datei unter ViewModels oder Views passt zu den Mustern.");
    return 2;
}

var results = files.Select(f => migration.Plan(Relative(f), File.ReadAllBytes(f))).Where(r => r.Findings.Count > 0).ToList();
var entries = results.SelectMany(r => r.Entries).ToList();
var newCatalog = entries.Count > 0 ? Catalog.Append(catalogJson, entries) : null;
if (newCatalog is not null)
{
    var reread = Catalog.ReadTexts(newCatalog);
    if (reread.Count != catalog.Count + entries.Count || entries.Any(e => reread[e.Key] != e.Text))
    {
        throw new InvalidOperationException("Der geschriebene Katalog weicht ab.");
    }
}

var baseline = JsonSerializer.Deserialize<Dictionary<string, int>>(File.ReadAllText(Path.Combine(tests, "fixed-ui-texts.json"), Encoding.UTF8)) ?? [];
var report = Report.Build(apply, files.Count, results, baseline);
if (reportPath is null)
{
    Console.WriteLine(report);
}
else
{
    File.WriteAllBytes(reportPath, Encoding.UTF8.GetBytes(report));
    Console.WriteLine(string.Join('\n', report.Split('\n').Take(6)));
}

if (apply && newCatalog is not null)
{
    foreach (var result in results.Where(r => r.Changed))
    {
        File.WriteAllBytes(Path.Combine(app, result.Relative), result.Content);
    }

    File.WriteAllBytes(catalogPath, Encoding.UTF8.GetBytes(newCatalog));
    Console.WriteLine($"{entries.Count} Schlüssel angelegt. Jetzt: python -X utf8 scripts/i18n-generate.py");
}

return 0;
