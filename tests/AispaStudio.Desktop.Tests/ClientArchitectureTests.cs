namespace AispaStudio.Desktop.Tests;

/// <summary>
/// Ä284 (Slice 122): Die Windows-App spricht nur die API an. Kein Verweis auf EF Core oder Npgsql, und kein ViewModel wartet
/// blockierend auf einen Task. Das Vorgehen je Maske steht in <c>docs/architektur.md</c>, Abschnitt „Client gegen API“.
/// </summary>
public sealed class ClientArchitectureTests
{
    private const string Fake = "src/AispaStudio.Desktop/ViewModels/FakeViewModel.cs";

    [Fact]
    public void Eine_Projektdatei_mit_Npgsql_Verweis_ist_ein_Verstoss()
    {
        var found = ArchitectureScan.ForbiddenReferences("""<Project><ItemGroup><PackageReference Include="Npgsql" /></ItemGroup></Project>""");

        Assert.Equal(["Npgsql"], found);
    }

    [Theory]
    [InlineData("Microsoft.EntityFrameworkCore.Relational")]
    [InlineData("Npgsql.EntityFrameworkCore.PostgreSQL")]
    [InlineData(@"..\AispaStudio.Api\AispaStudio.Api.csproj")]
    public void Eine_Projektdatei_mit_EF_Core_oder_Api_Verweis_ist_ein_Verstoss(string include)
    {
        var found = ArchitectureScan.ForbiddenReferences($"""<Project><ItemGroup><ProjectReference Include="{include}" /></ItemGroup></Project>""");

        Assert.Equal([include], found);
    }

    [Fact]
    public void Eine_Projektdatei_nur_mit_Client_und_Contracts_ist_kein_Verstoss()
    {
        var found = ArchitectureScan.ForbiddenReferences(
            """
            <Project><ItemGroup>
              <PackageReference Include="Avalonia" />
              <ProjectReference Include="..\AispaStudio.Client\AispaStudio.Client.csproj" />
              <ProjectReference Include="..\AispaStudio.Contracts\AispaStudio.Contracts.csproj" />
            </ItemGroup></Project>
            """);

        Assert.Empty(found);
    }

    [Fact]
    public void Die_Windows_App_und_ihre_Projekte_verweisen_weder_auf_EF_Core_noch_auf_Npgsql()
    {
        var projects = ArchitectureScan.DesktopProjectFiles();

        Assert.Contains(projects, p => p.EndsWith("AispaStudio.Desktop.csproj", StringComparison.Ordinal));
        Assert.Contains(projects, p => p.EndsWith("AispaStudio.Client.csproj", StringComparison.Ordinal));
        Assert.Empty(projects.SelectMany(p => ArchitectureScan.ForbiddenReferences(File.ReadAllText(p)).Select(f => $"{p}: {f}")));
    }

    [Fact]
    public void Kein_Quelltext_der_Windows_App_nutzt_EF_Core_oder_Npgsql()
    {
        var files = ArchitectureScan.DesktopSourceFiles().ToList();

        Assert.NotEmpty(files);
        Assert.Empty(files.SelectMany(f => ArchitectureScan.ForbiddenUsings(f, File.ReadAllText(f))));
    }

    [Fact]
    public void Ein_Quelltext_mit_using_Npgsql_ist_ein_Verstoss_und_nennt_die_Datei()
    {
        var found = ArchitectureScan.ForbiddenUsings("Services/Fake.cs", "using System;\nusing Npgsql;\n");

        Assert.Equal(["Services/Fake.cs:2: using Npgsql;"], found);
    }

    [Fact]
    public void Ein_ViewModel_mit_Wait_ist_ein_Verstoss_und_nennt_die_Datei()
    {
        var found = ArchitectureScan.BlockingCalls(Fake, "class A\n{\n    void Run(Task task)\n    {\n        task.Wait();\n    }\n}\n");

        var message = Assert.Single(found);
        Assert.StartsWith($"{Fake}:5:", message, StringComparison.Ordinal);
    }

    [Fact]
    public void Ein_ViewModel_mit_GetResult_ist_ein_Verstoss()
    {
        var found = ArchitectureScan.BlockingCalls(Fake, "var x = api.GetAsync()\n    .GetAwaiter()\n    .GetResult();\n");

        Assert.Single(found);
    }

    [Theory]
    [InlineData("var x = api.GetAsync<int>(\"a\").Result;")]
    [InlineData("var task = api.GetAsync<int>(\"a\");\nvar x = task.Result;")]
    public void Ein_ViewModel_mit_Result_auf_einem_offenen_Task_ist_ein_Verstoss(string source)
    {
        var found = ArchitectureScan.BlockingCalls(Fake, source);

        Assert.Single(found);
    }

    [Fact]
    public void Result_nach_Task_WhenAll_ist_kein_Verstoss()
    {
        const string Source = "await Task.WhenAll(a, b).ConfigureAwait(true);\nvar v = a.Result.Value;\nvar w = b.Result.Error;\nvar u = c.Result;\n";

        var found = ArchitectureScan.BlockingCalls(Fake, Source);

        var message = Assert.Single(found);
        Assert.StartsWith($"{Fake}:4:", message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("var v = a.Result.Value;\nawait Task.WhenAll(a, b);\n")]
    [InlineData("var all = Task.WhenAll(a, b);\nvar v = a.Result.Value;\n")]
    [InlineData("await Task.WhenAll(a, b);\nvar v = LoadTask.Result;\n")]
    [InlineData("var v = task?.Result;\n")]
    [InlineData("var v = tasks[0].Result;\n")]
    public void Result_vor_dem_Abwarten_ohne_await_oder_auf_einer_Task_Eigenschaft_ist_ein_Verstoss(string source)
    {
        Assert.Single(ArchitectureScan.BlockingCalls(Fake, source));
    }

    [Fact]
    public void Result_nach_mehrzeiligem_Task_WhenAll_ist_kein_Verstoss()
    {
        Assert.Empty(ArchitectureScan.BlockingCalls(Fake, "await Task.WhenAll(\n    first,\n    second).ConfigureAwait(true);\nvar v = second.Result.Value;\n"));
    }

    [Fact]
    public void Result_als_Typname_oder_Eigenschaft_eines_Ergebnisses_ist_kein_Verstoss()
    {
        Assert.Empty(ArchitectureScan.BlockingCalls(Fake, "public static DayLayout.Result Build() => null!;"));
        Assert.Empty(ArchitectureScan.BlockingCalls("src/AispaStudio.Desktop/ViewModels/SubscriptionsViewModel.cs", "var failed = imported.Result == Failed;"));
        Assert.Single(ArchitectureScan.BlockingCalls(Fake, "var failed = imported.Result == Failed;"));
    }

    [Fact]
    public void Result_als_Gruppe_der_Textschluessel_ist_kein_Verstoss_wohl_aber_auf_einer_Variablen()
    {
        Assert.Empty(ArchitectureScan.BlockingCalls(Fake, "var t = T(TextKeys.Keys.Stock.ItemImport.Result.Counts, new { });"));
        Assert.Single(ArchitectureScan.BlockingCalls(Fake, "var t = TextKeys.Keys.Stock.Load().Result.Value;"));
    }

    [Fact]
    public void Kein_ViewModel_wartet_blockierend_auf_einen_Task()
    {
        var files = ArchitectureScan.ViewModelFiles().ToList();

        Assert.NotEmpty(files);
        Assert.Empty(files.SelectMany(f => ArchitectureScan.BlockingCalls(f, File.ReadAllText(f))));
    }

    [Fact]
    public void Ein_ISO_Datum_im_interpolierten_Text_ohne_feste_Kultur_ist_ein_Verstoss_mit_fester_Kultur_und_als_Anzeige_nicht()
    {
        Assert.Equal([Fake + ":1: var path = $\"api/days?date={day:yyyy-MM-dd}\";"], ArchitectureScan.CultureDependentIsoHoles(Fake, "var path = $\"api/days?date={day:yyyy-MM-dd}\";"));
        string[] violations =
        [
            "var name = $\"aispa-{now:yyyyMMdd-HHmmss}\";",
            // Die feste Kultur am zweiten Loch macht das erste nicht fest.
            "var path = $\"api/x?d={d:yyyy-MM-dd}&n={n.ToString(CultureInfo.InvariantCulture)}\";",
            "var month = $\"{d:yyyyMM}\";",
            "var day = $\"{d:yyMMdd}\";",
            "var key = $\"{d:MMdd}\";",
            "var month = $\"{d:yyyy}-{d:MM}\";",
            "var path = @$\"api\\{d:yyyy-MM-dd}\";",
            "var path =\n    $\"api/days?date={day:yyyy-MM-dd}\";",
        ];
        string[] allowed =
        [
            "var query = string.Create(CultureInfo.InvariantCulture, $\"from={from:yyyy-MM-dd}\");",
            "var query = string.Create(CultureInfo.InvariantCulture,\n    $\"from={from:yyyy-MM-dd}\");",
            "var query = FormattableString.Invariant($\"from={from:yyyy-MM-dd}\");",
            "var query = string.Create(Invariant, $\"from={from:yyyy-MM-dd}\");",
            "var text = $\"{local:dd.MM.yyyy}, {local:HH:mm}\";",
            "var text = $\"{local:dd.MM.yy} {local:d.M.}\";",
            "// Der Tag steht als {x:yyyy-MM-dd} im Pfad.\nvar path = $\"api/days?date={WireFormat.Date(day)}\";",
            // „O“, „s“ und „u“ schreibt .NET unabhängig von der Kultur.
            "var key = $\"{gap}|{date:O}\"; var line = $\"{now:u} {text}\";",
        ];

        Assert.All(violations, source => Assert.Single(ArchitectureScan.CultureDependentIsoHoles(Fake, source)));
        Assert.All(allowed, source => Assert.Empty(ArchitectureScan.CultureDependentIsoHoles(Fake, source)));
        Assert.Equal([Fake + ":2: $\"api/days?date={day:yyyy-MM-dd}\";"], ArchitectureScan.CultureDependentIsoHoles(Fake, "var path =\r\n    $\"api/days?date={day:yyyy-MM-dd}\";"));
    }

    [Fact]
    public void Kein_Quelltext_der_Windows_App_schreibt_ein_ISO_Datum_mit_der_Kultur_des_Threads()
    {
        var files = ArchitectureScan.DesktopSourceFiles().ToList();

        Assert.NotEmpty(files);
        Assert.Empty(files.SelectMany(f => ArchitectureScan.CultureDependentIsoHoles(f, File.ReadAllText(f))));
    }

    [Fact]
    public void Ein_festes_Zahlendatum_ein_von_Hand_gebautes_Datum_und_eine_eigene_deutsche_Kultur_sind_Verstoesse_die_Formatquelle_nicht()
    {
        string[] violations =
        [
            "var text = $\"{local:dd.MM.yyyy}, {local:HH:mm}\";",
            "var text = day.ToString(\"ddd, d.M.\", culture);",
            "var text = $\"{date.Day}.{date.Month}.\";",
            "private static readonly CultureInfo German = CultureInfo.GetCultureInfo(\"de-AT\");",
            "var culture = new CultureInfo(\"de-DE\");",
            "var text = $\"{d.Day:00}.{d.Month:00}.\";",
            "var text = $\"{d:dd.MM}\";",
            "var text = day.ToString(\"ddd dd.MM\", culture);",
            "var culture = CultureInfo.CreateSpecificCulture(\"de-AT\");",
            "CultureInfo german = new(\"de-AT\");",
        ];
        string[] allowed =
        [
            "var text = $\"{DisplayFormats.Current.Date(local)}, {DisplayFormats.Time(local)}\";",
            "var text = day.ToString(\"dddd, d. MMMM yyyy\", DisplayFormats.Names);",
            "// Früher stand hier {local:dd.MM.yyyy}.",
            "/// <summary>Kurzes Datum als .NET-Muster, z. B. „dd.MM.yyyy“.</summary>",
            "var path = $\"api/payroll/preview?year={month.Year}&month={month.Month}\";",
            "var when = local.ToString(\"f\", CultureInfo.GetCultureInfo(text.Culture));",
            // Kommentare am Zeilenende und Zeilen eines Blockkommentars zählen nicht; „//“ in einer Zeichenkette ist kein Kommentar.
            "var text = DisplayFormats.Current.Date(day); // früher {day:dd.MM.yyyy}",
            "/* früher {day:dd.MM.yyyy} */",
            "* früher {day:dd.MM.yyyy}",
            "var url = \"https://example.org\"; // früher CultureInfo.GetCultureInfo(\"de-AT\")",
            // Ohne Zeichenkette oder Formatangabe ist „d.M“ ein Ausdruck.
            "var item = new { d.M };",
        ];

        Assert.All(violations, source => Assert.Equal([Fake + ":1: " + source], ArchitectureScan.FixedDisplayFormats(Fake, source)));
        Assert.All(allowed, source => Assert.Empty(ArchitectureScan.FixedDisplayFormats(Fake, source)));
    }

    [Fact]
    public void Kein_Quelltext_der_Windows_App_schreibt_ein_festes_Zahlendatum_oder_nimmt_eine_deutsche_Kultur_ausser_den_begruendeten_Ausnahmen()
    {
        // Datei, Stichwort der Zeile, Grund. Eine Ausnahme ohne Treffer ist veraltet und lässt den Test rot werden.
        (string File, string Keyword, string Reason)[] exceptions =
        [
            ("Services/SystemRegion.cs", "ShortDatePattern =>", "die feste Region selbst"),
            ("ViewModels/ActivityViewModel.cs", "TryParseExact", "liest den Text des Servers ein"),
            ("ViewModels/DevicesViewModel.cs", "TestPrint", "Testdruck am Bondrucker"),
            ("ViewModels/LoginViewModel.cs", "StringComparer", "Sortierung nach deutschen Regeln"),
            ("ViewModels/PosViewModel.cs", "StringComparer", "Sortierung nach deutschen Regeln"),
            ("ViewModels/Pos/ArticleSearch.cs", "StringComparer", "Sortierung nach deutschen Regeln"),
            ("ViewModels/Pos/PosArticlePanelViewModel.cs", "StringComparer", "Sortierung nach deutschen Regeln"),
        ];
        var files = ArchitectureScan.DisplaySourceFiles().ToList();
        var hits = files.SelectMany(f => ArchitectureScan.FixedDisplayFormats(Path.GetRelativePath(ArchitectureScan.RepoRoot, f).Replace('\\', '/'), File.ReadAllText(f))).ToList();

        Assert.NotEmpty(files);
        Assert.Empty(hits.Where(hit => !exceptions.Any(e => Covers(e.File, e.Keyword, hit))).ToList());
        Assert.Empty(exceptions.Where(e => !hits.Any(hit => Covers(e.File, e.Keyword, hit))).Select(e => $"{e.File} ({e.Reason})"));

        static bool Covers(string file, string keyword, string hit) =>
            hit.Contains("/" + file + ":", StringComparison.Ordinal) && hit.Contains(keyword, StringComparison.Ordinal);
    }
}
