namespace AispaStudio.Client;

/// <summary>
/// Ein schreibender Aufruf der API (POST, PUT, PATCH, DELETE) mit seinem Rumpf- und Antworttyp, erzeugt aus <c>web/openapi/aispa-api.json</c> (<see cref="ApiRoutes"/>,
/// ADR 0114). <see cref="Path"/> ist derselbe Text, den die App sonst am Aufruf nennt: <c>api/…</c> ohne führenden Schrägstrich und ohne <c>v1</c>
/// (ADR 0085, Punkt 6); die Version hängt allein <see cref="HttpApiClient"/> an. Warteschlange und Cache arbeiten mit diesem Text.
/// </summary>
/// <typeparam name="TBody">Typ des Rumpfs; <see cref="NoBody"/> ohne Rumpf, <see cref="System.Net.Http.HttpContent"/> bei <c>multipart/form-data</c>, <c>X?</c> bei optionalem Rumpf.</typeparam>
/// <typeparam name="TResult">Typ der Antwort; <see cref="object"/> ohne Antwortrumpf (204, 202, leere 200), <see cref="ApiFile"/> bei einer Datei.</typeparam>
public readonly record struct ApiRoute<TBody, TResult>(HttpMethod Method, string Path);

/// <summary>Rumpftyp einer Route ohne Rumpf; es gibt keinen Wert davon.</summary>
public sealed class NoBody
{
    private NoBody()
    {
    }
}
