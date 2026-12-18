using Avalonia.Controls;

namespace AispaStudio.Desktop.Views;

/// <summary>
/// Kleines Fenster (T-304): Ist eine Ansicht niedriger als <see cref="LowBelow"/>, stehen ihre Kennzahl-Kacheln als flache Leiste da, damit darunter Platz für den Inhalt bleibt
/// (Stile <c>ItemsControl.compact.flat</c> in <c>Styles.axaml</c>).
/// </summary>
internal static class HeightClass
{
    public const double LowBelow = 800;

    /// <summary>Vor dem ersten Layout (Höhe 0) gilt eine Ansicht nicht als niedrig.</summary>
    public static bool IsLow(double height) => height > 0 && height < LowBelow;

    public static void FlattenTiles(ItemsControl tiles, bool low)
    {
        tiles.Classes.Set("compact", low);
        tiles.Classes.Set("flat", low);
    }
}
