using AispaStudio.Contracts;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>
/// Ein Bereich, der die Standorte nur einmal lädt: Legt die Verwaltung einen neuen an, nimmt er ihn in seine Liste auf. Auswahl und Eingaben bleiben; vor dem ersten
/// Laden gibt es nichts zu tun, dann kommt der Standort vom Server.
/// </summary>
public interface ITakesNewLocation
{
    void AddLocation(LocationDto location);
}
