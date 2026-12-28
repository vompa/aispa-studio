using Microsoft.Win32;

namespace AispaStudio.Desktop.Services;

/// <summary>Die Textgröße, die jemand im Betriebssystem eingestellt hat (Systemgrenze).</summary>
public interface ISystemTextScale
{
    /// <summary>Faktor 1,0 bis 2,25; 1,0 ohne Einstellung oder wenn sie sich nicht lesen lässt.</summary>
    double Factor { get; }
}

/// <summary>Die Quelle, die ein <see cref="TypeScaleController"/> ohne ausdrückliche Angabe nutzt: in der App Windows, im Testaufbau ein fester Faktor.</summary>
internal static class SystemTextScale
{
    public static ISystemTextScale Default { get; set; } = new WindowsTextScale();
}

/// <summary>
/// Liest Windows „Einstellungen › Barrierefreiheit › Textgröße“ (<c>HKCU\Software\Microsoft\Accessibility\TextScaleFactor</c>, 100 bis 225, fehlt = 100).
/// Auf anderen Systemen und bei jedem Lesefehler gilt 1,0.
/// </summary>
public sealed class WindowsTextScale : ISystemTextScale
{
    public double Factor
    {
        get
        {
            try
            {
                return OperatingSystem.IsWindows() ? ReadRegistry() : 1.0;
            }
            catch (Exception error) when (error is System.Security.SecurityException or UnauthorizedAccessException or IOException or InvalidCastException)
            {
                return 1.0;
            }
        }
    }

    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    private static double ReadRegistry()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Accessibility");
        return key?.GetValue("TextScaleFactor") is int percent ? Math.Clamp(percent, 100, 225) / 100.0 : 1.0;
    }
}
