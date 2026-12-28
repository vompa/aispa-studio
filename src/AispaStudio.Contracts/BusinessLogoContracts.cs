namespace AispaStudio.Contracts;

/// <summary>
/// Das Logo des Betriebs oder eines Standorts (ADR 0120). <c>LocationId</c> leer: Logo des Betriebs. <c>Inherited</c>: Beim „wirksamen Logo“ eines Standorts
/// stammt das Bild vom Betrieb, weil der Standort kein eigenes hat. <c>Version</c> ändert sich mit dem Bild (Prüfsumme) und taugt als Cache-Schlüssel.
/// Die Bilder selbst gibt es als Varianten <c>color</c> (PNG, höchstens 600 Punkte breit), <c>grayscale</c> (PNG) sowie <c>mono384</c> und <c>mono576</c>
/// (1-Bit-PNG für Bondrucker mit 384 bzw. 576 Punkten Breite).
/// </summary>
public sealed record BusinessLogoDto(Guid? LocationId, string ContentType, int Width, int Height, string Version, DateTimeOffset UpdatedAt, bool Inherited);
