using System.Runtime.Versioning;
using AispaStudio.Desktop.Services;

namespace AispaStudio.Desktop.Tests;

[SupportedOSPlatform("windows")]
public sealed class ProfileClearTests
{
    private static string MissingFolder() => Path.Combine(Path.GetTempPath(), "aispa-profile-" + Guid.NewGuid().ToString("N"));

    [Fact]
    public void Sitzung_loeschen_ohne_Profilordner_wirft_nicht()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "DPAPI-Speicher gibt es nur unter Windows.");

        var store = new WindowsSessionStore(folder: MissingFolder());

        var error = Record.Exception(store.Clear);

        Assert.Null(error);
    }

    [Fact]
    public void Lesestand_loeschen_ohne_Profilordner_wirft_nicht()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "DPAPI-Speicher gibt es nur unter Windows.");

        var store = new WindowsOfflineStore(MissingFolder());

        var error = Record.Exception(store.Clear);

        Assert.Null(error);
    }
}
