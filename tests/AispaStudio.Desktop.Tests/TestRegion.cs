using System.Runtime.CompilerServices;
using AispaStudio.Desktop.Services;

namespace AispaStudio.Desktop.Tests;

/// <summary>Im Testaufbau gilt immer die feste Schreibweise „31.12.2026“ und „1.234,50“, nie die Region des Rechners (T-490); ein Test, der umschaltet, setzt in finally <see cref="Fixed"/> zurück.</summary>
internal static class TestRegion
{
    internal static ISystemRegion Fixed { get; } = new AustrianRegion();

    [ModuleInitializer]
    internal static void Install() => SystemRegion.Default = Fixed;
}
