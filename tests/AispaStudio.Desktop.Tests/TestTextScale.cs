using System.Runtime.CompilerServices;
using AispaStudio.Desktop.Services;

namespace AispaStudio.Desktop.Tests;

/// <summary>Im Testaufbau gilt immer Faktor 1,0, nie die Windows-Textgröße des Rechners (T-155); ein Test setzt etwas anderes über den Konstruktor von <see cref="TypeScaleController"/>.</summary>
internal static class TestTextScale
{
    private sealed class Fixed : ISystemTextScale
    {
        public double Factor => 1.0;
    }

    [ModuleInitializer]
    internal static void Install() => SystemTextScale.Default = new Fixed();
}
