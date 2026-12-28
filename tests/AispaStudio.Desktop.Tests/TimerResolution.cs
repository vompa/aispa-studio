using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace AispaStudio.Desktop.Tests;

/// <summary>
/// Stellt unter Windows das Zeitraster des Testprozesses auf 1 ms: Sonst dauert jedes <c>Task.Delay(1)</c> rund 15 ms, und die
/// Ansichtstests warten in über 2.600 Schleifen (<c>Pump</c>) fünfmal so lange wie nötig.
/// </summary>
internal static class TimerResolution
{
    [ModuleInitializer]
    internal static void Raise()
    {
        if (OperatingSystem.IsWindows())
        {
            _ = TimeBeginPeriod(1);
        }
    }

    // DllImport statt LibraryImport wie in ToolTipClickThroughTests: das bräuchte unsicheren Code im Testprojekt.
    [DllImport("winmm.dll", EntryPoint = "timeBeginPeriod")]
    private static extern uint TimeBeginPeriod(uint milliseconds);
}
