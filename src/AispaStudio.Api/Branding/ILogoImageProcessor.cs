namespace AispaStudio.Api.Branding;

/// <summary>Die Bilder eines hochgeladenen Logos: Art, Maße der Farb-Variante und alle Varianten als PNG.</summary>
internal sealed record LogoImageSet(string ContentType, int Width, int Height, byte[] Color, byte[] Grayscale, byte[] Mono384, byte[] Mono576);

/// <summary>Bildverarbeitung des Logos (Systemgrenze zur Bildbibliothek, ADR 0120): prüft die Datei und erzeugt die Varianten.</summary>
internal interface ILogoImageProcessor
{
    /// <summary>
    /// Prüft Art (PNG oder JPEG, per Signatur und erfolgreichem Dekodieren) und Größe und erzeugt die Varianten.
    /// <paramref name="error"/> ist bei einem Fehler eine Meldung für die Anwender, sonst leer.
    /// </summary>
    bool TryProcess(byte[] original, out LogoImageSet? set, out string? error);
}
