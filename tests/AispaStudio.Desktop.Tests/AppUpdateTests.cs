using AispaStudio.Desktop.Services;
using Velopack;
using Velopack.Locators;

namespace AispaStudio.Desktop.Tests;

/// <summary>Setup und Updates (ADR 0104, Entscheidung 1): Programm und Daten liegen getrennt, die Prüfung stört nie.</summary>
public sealed class AppUpdateTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("aispa-update-");

    public void Dispose() => _root.Delete(recursive: true);

    [Fact]
    public void Datenordner_liegt_nicht_im_Programmordner_des_Setups()
    {
        // Velopack leert bei Deinstallation und Reparatur den ganzen Ordner unter der packId (Probe T-130).
        // Rot, wenn jemand den Datenordner unter %LOCALAPPDATA%\AispaStudioApp legt. Die packId selbst steht in ci.yml und wird hier nicht gelesen.
        var programFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AispaStudioApp");

        var relative = Path.GetRelativePath(programFolder, LocalServerPaths.Default.DataDirectory);

        Assert.StartsWith("..", relative, StringComparison.Ordinal);
    }

    [Fact]
    public void Update_wird_beim_Start_nur_ohne_Sicherungsschalter_und_ohne_andere_Instanz_eingespielt()
    {
        // Update.exe beendet jeden Prozess im Programmordner. Rot, wenn die Sicherung oder eine laufende App dabei mitgerissen würde.
        Assert.True(AppUpdate.MayApplyOnStartup([], () => false));
        Assert.False(AppUpdate.MayApplyOnStartup([ScheduledBackup.Argument], () => false));
        Assert.False(AppUpdate.MayApplyOnStartup([], () => true));
    }

    [Fact]
    public async Task Prüfung_tut_ohne_Setup_nichts_und_protokolliert_nur_im_Fehlerfall()
    {
        // Rot, wenn die Prüfung ohne installierte App (ZIP, Entwicklung) trotzdem zum Netz geht und dabei Fehler wirft oder protokolliert.
        // Wie in Program.Main: Velopack ist initialisiert, aber dieser Prozess ist nicht installiert.
        VelopackApp.Build().SetArgs([]).Run();
        var log = new CrashLog(new AppLogFiles(_root.FullName, TimeProvider.System));

        await new AppUpdate(log, "http://127.0.0.1:1/", TimeSpan.Zero).CheckAsync();

        Assert.Empty(Directory.GetFiles(_root.FullName));

        // Eine unlesbare Quelle ist ein Fehler der Prüfung: er wirft nicht und steht in der Fehlerdatei.
        await new AppUpdate(log, "keine Adresse", TimeSpan.Zero).CheckAsync();

        Assert.Equal("Update-Prüfung", Assert.Single(LogEntries.Read(_root.FullName, "errors-app-*.json")).Text("Origin"));
    }

    [Fact]
    public async Task Ohne_erreichbares_Release_steht_bei_installierter_App_kein_Fehler_im_Protokoll()
    {
        // Rot, wenn ein fehlendes Netz oder Release wieder bei jedem Start als Fehler unter „Protokolle“ steht.
        var packages = _root.CreateSubdirectory("packages");
        var logs = _root.CreateSubdirectory("logs");
        var log = new CrashLog(new AppLogFiles(logs.FullName, TimeProvider.System));

        await new AppUpdate(log, "http://127.0.0.1:1/", TimeSpan.Zero, new TestVelopackLocator("AispaStudioApp", "1.0.0", packages.FullName)).CheckAsync();

        Assert.Empty(logs.GetFiles());
    }
}
