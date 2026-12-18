namespace AispaStudio.Desktop.Tests;

/// <summary>
/// ADR 0111 (T-157): Jeder Windows-Aufruf der Windows-App (native Funktion per <c>DllImport</c>/<c>LibraryImport</c>, Registry, WebView2) trägt
/// <c>[SupportedOSPlatform("windows")]</c> am Mitglied oder am Typ. Erst dann sieht der Analyzer CA1416 jeden Verwender ohne Prüfung auf Windows.
/// Das Testprojekt bleibt außen vor: seine eigenen nativen Aufrufe prüfen Windows-Verhalten und laufen nur unter Windows.
/// </summary>
public sealed class PlatformMarkingTests
{
    // Datei und Name der API, mit Begründung. Jede Ausnahme muss noch zutreffen, sonst ist sie zu löschen.
    private static readonly Dictionary<(string File, string Call), string> Exceptions = new()
    {
        [("HelpBrowser.cs", "WindowsWebView2EnvironmentRequestedEventArgs")] =
            "Nur eine Typprüfung der Ereignisargumente beim Anlegen des Browsers; auf anderen Systemen trifft sie nicht zu und bleibt wirkungslos.",
        [("PrintDialogHost.cs", "WindowsWebView2EnvironmentRequestedEventArgs")] =
            "Nur eine Typprüfung der Ereignisargumente beim Anlegen des Browsers; auf anderen Systemen trifft sie nicht zu und bleibt wirkungslos.",
    };

    [Fact]
    public void Ein_nativer_Aufruf_ohne_Kennzeichnung_ist_ein_Verstoss_mit_Kennzeichnung_nicht()
    {
        const string Source = """
            namespace Sample;

            public static class Native
            {
                [DllImport("user32.dll")]
                private static extern bool Unmarked();

            #pragma warning disable SYSLIB1054
                [SupportedOSPlatform("windows")]
                [DllImport("user32.dll")]
                [return: MarshalAs(UnmanagedType.Bool)]
                private static extern bool Marked();
            #pragma warning restore SYSLIB1054

                public static bool Read() => OperatingSystem.IsWindows() && ReadKey();

                [SupportedOSPlatform("windows")]
                private static bool ReadKey()
                {
                    using var key = Registry.CurrentUser.OpenSubKey("Software");
                    return key is not null;
                }

                public static bool ReadUnmarked()
                {
                    using var key = Registry.CurrentUser.OpenSubKey("Software");
                    return key is not null;
                }
            }

            [SupportedOSPlatform("windows")]
            public static class WholeType
            {
                public static bool Read() => Registry.CurrentUser is not null;
            }
            """;

        var found = ArchitectureScan.UnmarkedWindowsCalls("Native.cs", Source);

        Assert.Equal(
            ["Native.cs:5: [DllImport(\"user32.dll\")]", "Native.cs:26: using var key = Registry.CurrentUser.OpenSubKey(\"Software\");"],
            found);
    }

    [Fact]
    public void Jeder_Windows_Aufruf_der_Windows_App_ist_gekennzeichnet()
    {
        var found = ArchitectureScan.DesktopSourceFiles()
            .SelectMany(file => ArchitectureScan.UnmarkedWindowsCalls(Path.GetFileName(file), File.ReadAllText(file)))
            .ToList();

        var excepted = found.Where(IsExcepted).ToList();
        Assert.Empty(found.Except(excepted));
        Assert.All(Exceptions.Keys, key => Assert.Contains(excepted, line => Matches(line, key)));
    }

    private static bool IsExcepted(string line) => Exceptions.Keys.Any(key => Matches(line, key));

    private static bool Matches(string line, (string File, string Call) key) =>
        line.StartsWith(key.File + ":", StringComparison.Ordinal) && ArchitectureScan.WindowsCallName(line) == key.Call;
}
