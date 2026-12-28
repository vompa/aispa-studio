using System.Net;
using System.Text;
using System.Text.Json;
using AispaStudio.Api.Online;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AispaStudio.Api.Tests;

public sealed partial class OnlineBookingTests
{
    private const string PendingPage = "/buchen/?anmeldung=bestaetigen#/anmelden";

    [Fact]
    public async Task Given_neue_Google_Kennung_When_Konto_Kartei_oder_nichts_zur_Adresse_besteht_Then_ohne_Code_kein_Zugang()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var accountEmail = NewEmail();
        await SignInWithCodeAsync(accountEmail, spa);
        var recordEmail = NewEmail();
        await spa.PostAsync<CustomerDto>("/api/customers", new CustomerInput("Rosa", "Kartei", recordEmail, null, null, null), Ct);
        var google = new FakeGoogle();
        await using var factory = WithGoogle(google);

        foreach (var (email, verified) in new[] { (accountEmail, true), (recordEmail, true), (NewEmail(), false) })
        {
            using var browser = Browser(factory, spa);
            var landing = await SignInWithGoogleAsync(browser, google, $"fremd-{Guid.NewGuid():N}", email, verified);

            Assert.Equal(
                (PendingPage, HttpStatusCode.Unauthorized),
                (landing.Target, (await browser.GetAsync("/api/online/me", Ct)).StatusCode));
        }
    }

    [Fact]
    public async Task Given_offene_Google_Anmeldung_When_der_Code_stimmt_Then_verknuepft_einmal_und_danach_ohne_Code()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var email = NewEmail();
        await spa.PostAsync<CustomerDto>("/api/customers", new CustomerInput("Rosa", "Kartei", email, null, null, null), Ct);
        var google = new FakeGoogle();
        await using var factory = WithGoogle(google);
        var key = $"kennung-{Guid.NewGuid():N}";
        using var browser = Browser(factory, spa);
        var landing = await SignInWithGoogleAsync(browser, google, key, email, verified: true);

        var pending = await browser.GetFromJsonAsync<JsonElement>("/api/online/auth/external/pending", Ct);
        Assert.Equal(("Google", email), (pending.GetProperty("provider").GetString(), pending.GetProperty("email").GetString()));

        var code = await RequestCodeAsync(browser, email);
        var wrong = code == "000000" ? "000001" : "000000";
        var rejected = await browser.PostAsJsonAsync("/api/online/auth/external/confirm", new { code = wrong }, Ct);
        var confirmed = await browser.PostAsJsonAsync("/api/online/auth/external/confirm", new { code }, Ct);
        Assert.Equal((HttpStatusCode.BadRequest, HttpStatusCode.OK), (rejected.StatusCode, confirmed.StatusCode));
        Assert.True((await TestSpa.ReadAsync<CustomerSession>(confirmed, Ct)).HasProfile);

        // Eine Kopie des Zwischenstands taugt mit dem verbrauchten Code nichts mehr.
        using var replay = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = Https, HandleCookies = false });
        replay.DefaultRequestHeaders.Add("Cookie", landing.PendingCookie);
        await AssertUsedUpAsync(replay);
        var again = await replay.PostAsJsonAsync("/api/online/auth/external/confirm", new { code }, Ct);
        Assert.Equal(HttpStatusCode.NotFound, again.StatusCode);

        using var returning = Browser(factory, spa);
        var direct = await SignInWithGoogleAsync(returning, google, key, email, verified: true);
        Assert.Equal(
            ("/buchen/#/termine", HttpStatusCode.OK),
            (direct.Target, (await returning.GetAsync("/api/online/me", Ct)).StatusCode));
    }

    [Fact]
    public async Task Given_offene_Google_Anmeldung_When_ueber_den_normalen_Code_angemeldet_wird_Then_bleibt_Google_unverknuepft()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var email = NewEmail();
        var google = new FakeGoogle();
        await using var factory = WithGoogle(google);
        var key = $"fremd-{Guid.NewGuid():N}";
        using var browser = Browser(factory, spa);
        var landing = await SignInWithGoogleAsync(browser, google, key, email, verified: true);

        var code = await RequestCodeAsync(browser, email);
        await browser.PostAsJsonAsync("/api/online/auth/code/verify", new SignInCodeVerification(email, code), TestSpa.Json, Ct);
        using var replay = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = Https, HandleCookies = false });
        replay.DefaultRequestHeaders.Add("Cookie", landing.PendingCookie);
        await AssertUsedUpAsync(replay);

        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync("/api/online/auth/external/pending", Ct)).StatusCode);
        using var next = Browser(factory, spa);
        Assert.Equal(PendingPage, (await SignInWithGoogleAsync(next, google, key, email, verified: true)).Target);
    }

    [Fact]
    public async Task Given_abgebrochen_am_geteilten_Geraet_When_am_Handy_bestaetigt_wird_Then_oeffnet_der_Zwischenstand_dort_kein_Konto()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var email = NewEmail();
        var google = new FakeGoogle();
        await using var factory = WithGoogle(google);
        var key = $"kennung-{Guid.NewGuid():N}";
        using var shared = Browser(factory, spa);
        var abandoned = await SignInWithGoogleAsync(shared, google, key, email, verified: true);
        using var phone = Browser(factory, spa);
        await SignInWithGoogleAsync(phone, google, key, email, verified: true);
        var code = await RequestCodeAsync(phone, email);
        Assert.Equal(HttpStatusCode.OK, (await phone.PostAsJsonAsync("/api/online/auth/external/confirm", new { code }, Ct)).StatusCode);

        // Am geteilten Gerät: weder mit dem wartenden Zwischenstand noch mit dem der Rückkehr, obwohl die Kennung jetzt ein Konto hat.
        foreach (var cookie in new[] { abandoned.PendingCookie, abandoned.ReturnCookie })
        {
            using var later = factory.CreateClient(
                new WebApplicationFactoryClientOptions { BaseAddress = Https, HandleCookies = false, AllowAutoRedirect = false });
            later.DefaultRequestHeaders.Add("Cookie", cookie);
            var complete = await later.GetAsync("/api/online/auth/external/complete", Ct);

            Assert.DoesNotContain(
                complete.Headers.TryGetValues("Set-Cookie", out var set) ? set : [],
                c => c.StartsWith("aispa.kunde=", StringComparison.Ordinal));
        }
    }

    [Fact]
    public async Task Given_Auslieferungsgrenze_When_ein_Gast_sich_mit_Abbruch_und_Tippfehler_anmeldet_Then_kann_er_noch_buchen()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var email = NewEmail();
        var google = new FakeGoogle();
        await using var withGoogle = WithGoogle(google);
        await using var factory = withGoogle.WithWebHostBuilder(b => b.UseSetting("OnlineBooking:SensitiveRequestsPerMinute", "10"));
        using var browser = Browser(factory, spa);

        async Task LoadAsync(string path) => Assert.NotEqual(HttpStatusCode.TooManyRequests, (await browser.GetAsync(path, Ct)).StatusCode);

        await LoadAsync("/api/online/auth/providers");
        await StartGoogleAsync(browser);
        await LoadAsync("/api/online/auth/providers");
        await SignInWithGoogleAsync(browser, google, $"kennung-{Guid.NewGuid():N}", email, verified: true);
        await LoadAsync("/api/online/auth/providers");
        await LoadAsync("/api/online/auth/external/pending");
        var code = await RequestCodeAsync(browser, email);
        var wrong = code == "000000" ? "000001" : "000000";
        await browser.PostAsJsonAsync("/api/online/auth/external/confirm", new { code = wrong }, Ct);
        var confirmed = await browser.PostAsJsonAsync("/api/online/auth/external/confirm", new { code }, Ct);
        var booked = await browser.PostAsJsonAsync("/api/online/bookings", Request(spa, TestSpa.At(11), email), TestSpa.Json, Ct);

        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.Created), (confirmed.StatusCode, booked.StatusCode));
    }

    [Fact]
    public async Task Given_zweites_Geraet_wartet_mit_derselben_Kennung_When_das_erste_schon_verknuepft_hat_Then_meldet_auch_dort_der_Code_an()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var email = NewEmail();
        var google = new FakeGoogle();
        await using var factory = WithGoogle(google);
        var key = $"kennung-{Guid.NewGuid():N}";
        using var first = Browser(factory, spa);
        using var second = Browser(factory, spa);
        await SignInWithGoogleAsync(first, google, key, email, verified: true);
        await SignInWithGoogleAsync(second, google, key, email, verified: true);
        var firstCode = await RequestCodeAsync(first, email);
        Assert.Equal(HttpStatusCode.OK, (await first.PostAsJsonAsync("/api/online/auth/external/confirm", new { code = firstCode }, Ct)).StatusCode);

        // Der Helfer nähme die erste Mail: hier zählt der Code der zweiten.
        await second.PostAsJsonAsync("/api/online/auth/code", new SignInCodeRequest(email, "en"), TestSpa.Json, Ct);
        // Dazwischen liegt auch die Meldung über das Verbinden.
        var next = await fixture.Mailbox.WaitForAsync(email, m => m.Subject.StartsWith("Your sign-in code", StringComparison.Ordinal)
            && SixDigits().Match(m.Subject).Value != firstCode, Ct);
        var code = SixDigits().Match(next.Subject).Value;
        var confirmed = await second.PostAsJsonAsync("/api/online/auth/external/confirm", new { code }, Ct);

        Assert.Equal(HttpStatusCode.OK, confirmed.StatusCode);
    }

    [Fact]
    public async Task Given_die_Kennung_haengt_schon_an_einem_Konto_When_ein_zweites_Geraet_ein_anderes_bestaetigt_Then_404()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var (email, other) = (NewEmail(), NewEmail());
        var google = new FakeGoogle();
        await using var factory = WithGoogle(google);
        var key = $"kennung-{Guid.NewGuid():N}";
        using var first = Browser(factory, spa);
        using var second = Browser(factory, spa);
        await SignInWithGoogleAsync(first, google, key, email, verified: true);
        await SignInWithGoogleAsync(second, google, key, other, verified: true);
        var firstCode = await RequestCodeAsync(first, email);
        Assert.Equal(HttpStatusCode.OK, (await first.PostAsJsonAsync("/api/online/auth/external/confirm", new { code = firstCode }, Ct)).StatusCode);

        var code = await RequestCodeAsync(second, other);
        var confirmed = await second.PostAsJsonAsync("/api/online/auth/external/confirm", new { code }, Ct);

        Assert.Equal(HttpStatusCode.NotFound, confirmed.StatusCode);
    }

    [Fact]
    public async Task Given_Adresse_mit_Apostroph_und_Umlaut_When_per_Code_angemeldet_Then_klappt_es()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        foreach (var local in new[] { "o'brien", "a&b", "\u00E9mile", "x=y" })
        {
            var email = $"{local}-{Guid.NewGuid():N}@example.at";
            using var client = spa.OnlineClient();
            var code = await RequestCodeAsync(client, email);

            Assert.Equal(HttpStatusCode.OK, await VerifyAsync(client, email, code));
        }
    }

    [Fact]
    public async Task Given_Konto_When_der_Code_in_aehnlicher_Schreibweise_verlangt_wird_Then_geht_er_an_die_gespeicherte_Adresse()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var suffix = $"-{Guid.NewGuid():N}@example.at";
        using var owner = spa.OnlineClient();
        Assert.Equal(HttpStatusCode.OK, await VerifyAsync(owner, "rosa" + suffix, await RequestCodeAsync(owner, "rosa" + suffix)));
        using var other = spa.OnlineClient();

        await other.PostAsJsonAsync("/api/online/auth/code", new SignInCodeRequest("ro\u017Fa" + suffix, "en"), TestSpa.Json, Ct);

        await fixture.Mailbox.WaitForAsync("rosa" + suffix, _ => fixture.Mailbox.To("rosa" + suffix).Count > 1, Ct);
        Assert.Empty(fixture.Mailbox.To("ro\u017Fa" + suffix));
    }

    [Fact]
    public async Task Given_Code_von_vor_dem_Update_When_eingeloest_Then_gilt_er_wie_ein_falscher()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var email = NewEmail();
        using var client = spa.OnlineClient();
        var code = await RequestCodeAsync(client, email);
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            var online = scope.ServiceProvider.GetRequiredService<OnlineDbContext>();
            await online.SignInCodes.Where(c => c.SentTo == email).ExecuteUpdateAsync(s => s.SetProperty(c => c.SentTo, ""), Ct);
        }

        Assert.Equal(HttpStatusCode.BadRequest, await VerifyAsync(client, email, code));
    }

    private static async Task AssertUsedUpAsync(HttpClient replay)
    {
        Assert.Equal(HttpStatusCode.NotFound, (await replay.GetAsync("/api/online/auth/external/pending", Ct)).StatusCode);
        var complete = await replay.GetAsync("/api/online/auth/external/complete", Ct);
        Assert.DoesNotContain(
            complete.Headers.TryGetValues("Set-Cookie", out var set) ? set : [],
            c => c.StartsWith("aispa.kunde=", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Given_Abbruch_bei_Google_When_zurueckgeleitet_wird_Then_Anmeldeseite_statt_Fehler()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await using var factory = WithGoogle(new FakeGoogle());
        using var browser = Browser(factory, spa);
        var state = await StartGoogleAsync(browser);

        var callback = await browser.GetAsync($"/api/online/auth/external/google-callback?error=access_denied&state={Uri.EscapeDataString(state)}", Ct);

        Assert.Equal(
            (HttpStatusCode.Redirect, "/buchen/?anmeldung=fehlgeschlagen#/anmelden"),
            (callback.StatusCode, callback.Headers.Location?.OriginalString));
    }

    private static readonly Uri Https = new("https://localhost");

    private WebApplicationFactory<Program> WithGoogle(FakeGoogle google) =>
        fixture.Factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("OnlineBooking:Google:ClientId", "test-client");
            b.UseSetting("OnlineBooking:Google:ClientSecret", "test-secret");
            b.ConfigureTestServices(s => s.Configure<GoogleOptions>("Google", o => o.BackchannelHttpHandler = google));
        });

    private static HttpClient Browser(WebApplicationFactory<Program> factory, TestSpa spa)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = Https, AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Add("X-Aispa-Spa", spa.TenantId.ToString());
        return client;
    }

    private static async Task<string> StartGoogleAsync(HttpClient browser)
    {
        var start = await browser.GetAsync(
            $"/api/online/auth/external/Google?returnUrl={Uri.EscapeDataString("/buchen/#/termine")}", Ct);
        Assert.Equal(HttpStatusCode.Redirect, start.StatusCode);
        return QueryHelpers.ParseQuery(start.Headers.Location!.Query)["state"].ToString();
    }

    /// <summary>Der ganze Weg bis zurück in den Kundenbereich: Start, Rückkehr von Google, Abschluss.</summary>
    private static async Task<(string Target, string ReturnCookie, string PendingCookie)> SignInWithGoogleAsync(
        HttpClient browser, FakeGoogle google, string key, string email, bool verified)
    {
        google.User = new { sub = key, email, email_verified = verified };
        var state = await StartGoogleAsync(browser);
        var callback = await browser.GetAsync($"/api/online/auth/external/google-callback?code=abc&state={Uri.EscapeDataString(state)}", Ct);
        Assert.Equal(HttpStatusCode.Redirect, callback.StatusCode);
        var cookie = ExternalCookie(callback)!;
        var complete = await browser.GetAsync(callback.Headers.Location, Ct);
        Assert.Equal(HttpStatusCode.Redirect, complete.StatusCode);
        // Für eine neue Kennung stellt der Abschluss den Zwischenstand aus, der auf den Code wartet.
        return (complete.Headers.Location!.OriginalString, cookie, ExternalCookie(complete) ?? cookie);
    }

    private static string? ExternalCookie(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var cookies)
            ? cookies.Select(c => c.Split(';')[0]).LastOrDefault(c => c.StartsWith("aispa.kunde.extern=", StringComparison.Ordinal) && !c.EndsWith('='))
            : null;

    private sealed class FakeGoogle : HttpMessageHandler
    {
        public object User { get; set; } = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.RequestUri!.AbsolutePath.EndsWith("/token", StringComparison.Ordinal)
                ? new { access_token = "token", token_type = "Bearer", expires_in = 3600 }
                : User;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json"),
            });
        }
    }
}
