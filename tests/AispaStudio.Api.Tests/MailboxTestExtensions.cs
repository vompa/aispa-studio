using AispaStudio.Contracts;

namespace AispaStudio.Api.Tests;

/// <summary>Kurzwege für Tests, die mit genau einem Postfach des Spas arbeiten.</summary>
internal static class MailboxTestExtensions
{
    public const string MailboxesRoute = "/api/intake/mailboxes";

    public static Task<List<SpaMailboxDto>> MailboxesAsync(this TestSpa spa, CancellationToken ct) =>
        spa.GetAsync<List<SpaMailboxDto>>(MailboxesRoute, ct);

    public static async Task<SpaMailboxDto> MailboxAsync(this TestSpa spa, CancellationToken ct) => Assert.Single(await spa.MailboxesAsync(ct));

    /// <summary>Das eine Postfach anlegen bzw. ändern; ohne Bezeichnung heißt es wie die Adresse.</summary>
    public static async Task<SpaMailboxDto> SaveMailboxAsync(this TestSpa spa, SpaMailboxInput input, CancellationToken ct) =>
        await TestSpa.ReadAsync<SpaMailboxDto>(await spa.PutMailboxAsync(input, ct), ct);

    public static async Task<HttpResponseMessage> PutMailboxAsync(this TestSpa spa, SpaMailboxInput input, CancellationToken ct)
    {
        var named = input with { Name = input.Name ?? input.Address };
        return await spa.MailboxesAsync(ct) is [var existing, ..]
            ? await spa.Client.PutAsJsonAsync($"{MailboxesRoute}/{existing.Id}", named, TestSpa.Json, ct)
            : await spa.Client.PostAsJsonAsync(MailboxesRoute, named, TestSpa.Json, ct);
    }
}
