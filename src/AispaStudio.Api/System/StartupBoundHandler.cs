namespace AispaStudio.Api.System;

/// <summary>
/// Nimmt einen Endpunkt von der Übersetzung beim Build aus (<c>EnableRequestDelegateGenerator</c>): Der Generator beschreibt
/// Formularfelder neben einer Datei und optionale Listen in der Abfrage im OpenAPI-Dokument anders als die Übersetzung beim Start.
/// </summary>
internal static class StartupBoundHandler
{
    public static Delegate Of(Delegate handler) => handler;
}
