using System.Net;
using AispaStudio.Api.Online;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace AispaStudio.Api.Tests;

/// <summary>Google und Apple im Kundenkonto verbinden und lösen (T-475 c).</summary>
public sealed partial class OnlineBookingTests
{
    [Fact]
    public async Task Given_angemeldet_When_Google_verbunden_wird_Then_erst_der_Code_an_die_Kontoadresse_verbindet()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var google = new FakeGoogle();
        await using var factory = WithGoogle(google);
        var (email, other, key) = (NewEmail(), NewEmail(), $"g-{Guid.NewGuid():N}");
        using var browser = Browser(factory, spa);
        await SignInByCodeAsync(browser, email);

        var target = await ConnectGoogleAsync(browser, google, key, other);
        var waiting = await LinksAsync(browser);
        var wrong = await ConfirmLinkAsync(browser, "000000");
        var code = await LinkCodeAsync(browser, email);
        var confirmed = await ConfirmLinkAsync(browser, code);

        Assert.Equal("/buchen/?verknuepfung=bestaetigen#/termine", target);
        Assert.Equal((false, "Google", other), (waiting.Providers.Single().Linked, waiting.Pending!.Provider, waiting.Pending.Email));
        Assert.Equal((HttpStatusCode.BadRequest, HttpStatusCode.NoContent), (wrong.StatusCode, confirmed.StatusCode));
        Assert.True((await LinksAsync(browser)).Providers.Single().Linked);
        await fixture.Mailbox.WaitForAsync(email, m => m.Subject.Contains("Google", StringComparison.Ordinal), Ct);
        Assert.Empty(fixture.Mailbox.To(other));
        using var fresh = Browser(factory, spa);
        var signIn = await SignInWithGoogleAsync(fresh, google, key, other, verified: true);
        Assert.Equal("/buchen/#/termine", signIn.Target);
    }

    [Fact]
    public async Task Given_Kennung_eines_anderen_Kontos_When_verbunden_wird_Then_neutrale_Meldung_und_die_Sitzung_bleibt()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var google = new FakeGoogle();
        await using var factory = WithGoogle(google);
        var (owner, email, key) = (NewEmail(), NewEmail(), $"g-{Guid.NewGuid():N}");
        await AddLoginAsync(factory, owner, key);
        using var browser = Browser(factory, spa);
        await SignInByCodeAsync(browser, email);

        var target = await ConnectGoogleAsync(browser, google, key, owner);

        Assert.Equal("/buchen/?verknuepfung=vergeben#/termine", target);
        Assert.Equal(email, (await SessionAsync(browser))!.Email);
        var links = await LinksAsync(browser);
        Assert.Equal((false, (PendingSignInLink?)null), (links.Providers.Single().Linked, links.Pending));
    }

    [Fact]
    public async Task Given_Zwischenstand_zum_Verbinden_When_anderes_Konto_oder_Anmeldeweg_einloest_Then_nichts()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var google = new FakeGoogle();
        await using var factory = WithGoogle(google);
        var (email, second, key) = (NewEmail(), NewEmail(), $"g-{Guid.NewGuid():N}");
        using var browser = Browser(factory, spa);
        await SignInByCodeAsync(browser, email);
        await ConnectGoogleAsync(browser, google, key, second);

        // Derselbe Browser: erst der Anmeldeweg, dann ein anderes Konto.
        var asSignIn = await browser.PostAsJsonAsync("/api/online/auth/external/confirm",
            new ExternalSignInConfirmation("123456"), TestSpa.Json, Ct);
        var pendingSignIn = await browser.GetAsync("/api/online/auth/external/pending", Ct);
        await SignInByCodeAsync(browser, second);
        var links = await LinksAsync(browser);
        var asOther = await ConfirmLinkAsync(browser, await LinkCodeAsync(browser, second));

        Assert.Equal((HttpStatusCode.NotFound, HttpStatusCode.NotFound, HttpStatusCode.NotFound),
            (asSignIn.StatusCode, pendingSignIn.StatusCode, asOther.StatusCode));
        Assert.Null(links.Pending);
    }

    [Fact]
    public async Task Given_verbundenes_Google_When_geloest_Then_nur_mit_Code_andere_Sitzungen_enden_und_der_Mail_Code_geht_weiter()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var google = new FakeGoogle();
        await using var factory = WithGoogle(google);
        var (email, key) = (NewEmail(), $"g-{Guid.NewGuid():N}");
        await AddLoginAsync(factory, email, key);
        using var browser = Browser(factory, spa);
        using var elsewhere = Browser(factory, spa);
        await SignInByCodeAsync(browser, email);
        await SignInWithGoogleAsync(elsewhere, google, key, email, verified: true);

        var wrong = await browser.PostAsJsonAsync("/api/online/auth/links/Google/remove",
            new CustomerLinkConfirmation("000000", "de"), TestSpa.Json, Ct);
        var removed = await browser.PostAsJsonAsync("/api/online/auth/links/Google/remove",
            new CustomerLinkConfirmation(await LinkCodeAsync(browser, email), "de"), TestSpa.Json, Ct);

        Assert.Equal((HttpStatusCode.BadRequest, HttpStatusCode.NoContent), (wrong.StatusCode, removed.StatusCode));
        Assert.NotNull(await SessionAsync(browser));
        Assert.Null(await SessionAsync(elsewhere));
        await fixture.Mailbox.WaitForAsync(email, m => m.Subject == "Anmeldung mit Google gelöst", Ct);
        using var again = Browser(factory, spa);
        var google2 = await SignInWithGoogleAsync(again, google, key, email, verified: true);
        Assert.Contains("anmeldung=bestaetigen", google2.Target, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Given_Verbinden_beim_Anbieter_abgebrochen_Then_zurueck_ins_Konto()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var google = new FakeGoogle();
        await using var factory = WithGoogle(google);
        using var browser = Browser(factory, spa);
        await SignInByCodeAsync(browser, NewEmail());

        var state = await StartLinkAsync(browser);
        var callback = await browser.GetAsync(
            $"/api/online/auth/external/google-callback?error=access_denied&state={Uri.EscapeDataString(state)}", Ct);

        Assert.Equal("/buchen/?verknuepfung=abgebrochen#/termine", callback.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Given_verborgene_Apple_Adresse_When_eigene_Adresse_bestaetigt_wird_Then_gilt_sie_fuer_das_Konto()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await using var factory = WithGoogle(new FakeGoogle());
        var (relay, own) = ($"{Guid.NewGuid():N}@privaterelay.appleid.com", NewEmail());
        using var browser = Browser(factory, spa);
        await SignInByCodeAsync(browser, relay);
        var before = await SessionAsync(browser);

        var code = await ContactCodeAsync(browser, relay, own);
        // Der Code zum Bestätigen der Adresse meldet nirgends an.
        using var stranger = Browser(factory, spa);
        var asSignIn = await VerifyAsync(stranger, own, code);
        var changed = await browser.PostAsJsonAsync("/api/online/auth/contact-address",
            new SignInCodeVerification(own, code), TestSpa.Json, Ct);

        Assert.True(before!.NeedsContactAddress);
        Assert.Equal((HttpStatusCode.BadRequest, HttpStatusCode.OK), (asSignIn, changed.StatusCode));
        var after = await SessionAsync(browser);
        Assert.Equal((own, false), (after!.Email, after.NeedsContactAddress));
        await fixture.Mailbox.WaitForAsync(relay, m => m.Text.Contains(own, StringComparison.Ordinal), Ct);
    }

    [Fact]
    public async Task Given_verborgene_Apple_Adresse_When_Apple_geloest_wird_Then_fuehrt_der_Mail_Code_in_dasselbe_Konto()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await using var factory = WithGoogle(new FakeGoogle());
        var relay = $"{Guid.NewGuid():N}@privaterelay.appleid.com";
        var account = await AddLoginAsync(factory, relay, $"a-{Guid.NewGuid():N}", "Apple");
        using var browser = Browser(factory, spa);
        await SignInByCodeAsync(browser, relay);

        var removed = await browser.PostAsJsonAsync("/api/online/auth/links/Apple/remove",
            new CustomerLinkConfirmation(await LinkCodeAsync(browser, relay), "de"), TestSpa.Json, Ct);
        using var again = Browser(factory, spa);
        var seen = fixture.Mailbox.To(relay).Count;
        await again.PostAsJsonAsync("/api/online/auth/code", new SignInCodeRequest(relay, "en"), TestSpa.Json, Ct);
        await fixture.Mailbox.WaitForAsync(relay, _ => fixture.Mailbox.To(relay).Count > seen, Ct);
        var mail = await fixture.Mailbox.WaitForAsync(relay, m => m.Subject.StartsWith("Your sign-in code", StringComparison.Ordinal), Ct);
        var status = await VerifyAsync(again, relay, SixDigits().Match(mail.Subject).Value);

        Assert.Equal((HttpStatusCode.NoContent, HttpStatusCode.OK), (removed.StatusCode, status));
        await using var scope = factory.Services.CreateAsyncScope();
        var same = await scope.ServiceProvider.GetRequiredService<CustomerAccounts>().FindOrCreateAsync(relay, Ct);
        Assert.Equal(account, same!.Id);
    }

    [Fact]
    public async Task Given_offene_Sitzung_mit_verborgener_Adresse_When_ohne_Code_an_diese_Then_geht_keiner_an_die_neue()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await using var factory = WithGoogle(new FakeGoogle());
        var (relay, own) = ($"{Guid.NewGuid():N}@privaterelay.appleid.com", NewEmail());
        using var browser = Browser(factory, spa);
        await SignInByCodeAsync(browser, relay);

        var asked = await browser.PostAsJsonAsync("/api/online/auth/contact-address/code",
            new { email = own, currentCode = "000000", language = "de" }, TestSpa.Json, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, asked.StatusCode);
        Assert.Empty(fixture.Mailbox.To(own));
    }

    [Fact]
    public async Task Given_eigene_Adresse_hat_schon_ein_Konto_When_beide_Codes_stimmen_Then_neutral_abgelehnt()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await using var factory = WithGoogle(new FakeGoogle());
        var (relay, own, key) = ($"{Guid.NewGuid():N}@privaterelay.appleid.com", NewEmail(), $"a-{Guid.NewGuid():N}");
        await AddLoginAsync(factory, own, $"g-{Guid.NewGuid():N}");
        var account = await AddLoginAsync(factory, relay, key, "Apple");
        using var browser = Browser(factory, spa);
        await SignInByCodeAsync(browser, relay);

        var code = await ContactCodeAsync(browser, relay, own);
        var changed = await browser.PostAsJsonAsync("/api/online/auth/contact-address",
            new SignInCodeVerification(own, code, "de"), TestSpa.Json, Ct);

        Assert.Equal(HttpStatusCode.Conflict, changed.StatusCode);
        Assert.Equal(relay, (await SessionAsync(browser))!.Email);
        await using var scope = factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<CustomerAccount>>();
        Assert.Equal(account, (await users.FindByLoginAsync("Apple", key))!.Id);
    }

    [Fact]
    public async Task Given_das_Konto_wird_gleichzeitig_gespeichert_When_geloest_wird_Then_ist_wirklich_geloest()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var other = new SaveBetween();
        await using var withGoogle = WithGoogle(new FakeGoogle());
        await using var factory = WithBetween(withGoogle, other);
        var (email, key) = (NewEmail(), $"g-{Guid.NewGuid():N}");
        var account = await AddLoginAsync(factory, email, key);
        using var browser = Browser(factory, spa);
        await SignInByCodeAsync(browser, email);
        var code = await LinkCodeAsync(browser, email);

        other.Next = async () =>
        {
            await using var scope = fixture.Factory.Services.CreateAsyncScope();
            var stamp = Guid.NewGuid().ToString();
            await scope.ServiceProvider.GetRequiredService<OnlineDbContext>().Users.Where(u => u.Id == account)
                .ExecuteUpdateAsync(s => s.SetProperty(u => u.ConcurrencyStamp, stamp), Ct);
        };
        var removed = await browser.PostAsJsonAsync("/api/online/auth/links/Google/remove",
            new CustomerLinkConfirmation(code, "de"), TestSpa.Json, Ct);

        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
        Assert.NotNull(await SessionAsync(browser));
        await using var check = factory.Services.CreateAsyncScope();
        Assert.Null(await check.ServiceProvider.GetRequiredService<UserManager<CustomerAccount>>().FindByLoginAsync("Google", key));
    }

    [Fact]
    public async Task Given_Buchung_waehrend_das_Konto_speichert_Then_bleibt_der_Termin_im_Konto()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var other = new SaveBetween();
        await using var withGoogle = WithGoogle(new FakeGoogle());
        await using var factory = WithBetween(withGoogle, other);
        var (email, key) = (NewEmail(), $"g-{Guid.NewGuid():N}");
        await AddLoginAsync(factory, email, key);
        using var browser = Browser(factory, spa);
        using var tab = Browser(factory, spa);
        await SignInByCodeAsync(browser, email);
        await SignInByCodeAsync(tab, email);
        var code = await LinkCodeAsync(browser, email);

        HttpStatusCode? booked = null;
        other.Next = async () => booked = (await tab.PostAsJsonAsync(
            "/api/online/bookings", Request(spa, TestSpa.At(11), email), TestSpa.Json, Ct)).StatusCode;
        await browser.PostAsJsonAsync("/api/online/auth/links/Google/remove", new CustomerLinkConfirmation(code, "de"), TestSpa.Json, Ct);

        Assert.Equal(HttpStatusCode.Created, booked);
        Assert.True((await SessionAsync(browser))!.HasProfile);
    }

    [Fact]
    public async Task Given_fremde_Anmeldecodes_When_bestaetigt_wird_Then_gilt_der_eigene_Code_weiter()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await using var factory = WithGoogle(new FakeGoogle());
        var email = NewEmail();
        await AddLoginAsync(factory, email, $"g-{Guid.NewGuid():N}");
        using var browser = Browser(factory, spa);
        using var stranger = Browser(factory, spa);
        await SignInByCodeAsync(browser, email);
        var code = await LinkCodeAsync(browser, email);
        for (var i = 0; i < 5; i++)
        {
            await stranger.PostAsJsonAsync("/api/online/auth/code", new SignInCodeRequest(email, "de"), TestSpa.Json, Ct);
        }

        var removed = await browser.PostAsJsonAsync("/api/online/auth/links/Google/remove",
            new CustomerLinkConfirmation(code, "de"), TestSpa.Json, Ct);

        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
    }

    [Fact]
    public async Task Given_viele_gleichzeitige_Anforderungen_Then_entstehen_hoechstens_fuenf_Codes()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await using var factory = WithGoogle(new FakeGoogle());
        var email = NewEmail();
        using var browser = Browser(factory, spa);

        await Task.WhenAll(Enumerable.Range(0, 8).Select(_ =>
            browser.PostAsJsonAsync("/api/online/auth/code", new SignInCodeRequest(email, "de"), TestSpa.Json, Ct)));

        await using var scope = factory.Services.CreateAsyncScope();
        var codes = await scope.ServiceProvider.GetRequiredService<OnlineDbContext>().SignInCodes.CountAsync(c => c.SentTo == email, Ct);
        Assert.InRange(codes, 1, 5);
    }

    /// <summary>Führt vor dem nächsten Speichern eines geänderten Kundenkontos einen zweiten Schreiber aus.</summary>
    private sealed class SaveBetween : SaveChangesInterceptor
    {
        public Func<Task>? Next { get; set; }

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (Next is { } next && eventData.Context is OnlineDbContext context
                && context.ChangeTracker.Entries<CustomerAccount>().Any(e => e.State == EntityState.Modified))
            {
                Next = null;
                await next();
            }

            return result;
        }
    }

    private static WebApplicationFactory<Program> WithBetween(WebApplicationFactory<Program> host, SaveBetween between) =>
        host.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
            s.ConfigureDbContext<OnlineDbContext>((_, o) => o.AddInterceptors(between))));

    /// <summary>Erst der Code an die gespeicherte Adresse, dann der an die neue; liefert den zweiten.</summary>
    private async Task<string> ContactCodeAsync(HttpClient browser, string current, string own)
    {
        await browser.PostAsJsonAsync("/api/online/auth/contact-address/current-code", new { language = "de" }, TestSpa.Json, Ct);
        var first = await fixture.Mailbox.WaitForAsync(current, m => m.Subject.StartsWith("Ihr Bestätigungscode", StringComparison.Ordinal), Ct);
        var asked = await browser.PostAsJsonAsync("/api/online/auth/contact-address/code",
            new { email = own, currentCode = SixDigits().Match(first.Subject).Value, language = "de" }, TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.Accepted, asked.StatusCode);
        var second = await fixture.Mailbox.WaitForAsync(own, m => m.Subject.StartsWith("Ihr Bestätigungscode", StringComparison.Ordinal), Ct);
        return SixDigits().Match(second.Subject).Value;
    }

    private async Task SignInByCodeAsync(HttpClient browser, string email)
    {
        var seen = fixture.Mailbox.To(email).ToList();
        await browser.PostAsJsonAsync("/api/online/auth/code", new SignInCodeRequest(email, "de"), TestSpa.Json, Ct);
        var mail = await fixture.Mailbox.WaitForAsync(
            email, m => m.Subject.StartsWith("Ihr Anmeldecode", StringComparison.Ordinal) && !seen.Contains(m), Ct);
        var status = await VerifyAsync(browser, email, SixDigits().Match(mail.Subject).Value);
        Assert.Equal(HttpStatusCode.OK, status);
    }

    private static async Task<string> StartLinkAsync(HttpClient browser)
    {
        var start = await browser.GetAsync(
            $"/api/online/auth/links/Google?returnUrl={Uri.EscapeDataString("/buchen/#/termine")}", Ct);
        Assert.Equal(HttpStatusCode.Redirect, start.StatusCode);
        return QueryHelpers.ParseQuery(start.Headers.Location!.Query)["state"].ToString();
    }

    private static async Task<string> ConnectGoogleAsync(HttpClient browser, FakeGoogle google, string key, string email)
    {
        google.User = new { sub = key, email, email_verified = true };
        var state = await StartLinkAsync(browser);
        var callback = await browser.GetAsync($"/api/online/auth/external/google-callback?code=abc&state={Uri.EscapeDataString(state)}", Ct);
        var complete = await browser.GetAsync(callback.Headers.Location, Ct);
        return complete.Headers.Location!.OriginalString;
    }

    private async Task<string> LinkCodeAsync(HttpClient browser, string email)
    {
        var response = await browser.PostAsJsonAsync("/api/online/auth/links/code", new CustomerLinkCodeRequest("de"), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var mail = await fixture.Mailbox.WaitForAsync(email, m => m.Subject.StartsWith("Ihr Bestätigungscode", StringComparison.Ordinal), Ct);
        return SixDigits().Match(mail.Subject).Value;
    }

    private static Task<HttpResponseMessage> ConfirmLinkAsync(HttpClient browser, string code) =>
        browser.PostAsJsonAsync("/api/online/auth/links/confirm", new CustomerLinkConfirmation(code, "de"), TestSpa.Json, Ct);

    private static async Task<CustomerSignInLinks> LinksAsync(HttpClient browser) =>
        (await browser.GetFromJsonAsync<CustomerSignInLinks>("/api/online/auth/links", TestSpa.Json, Ct))!;

    private static async Task<CustomerSession?> SessionAsync(HttpClient browser)
    {
        var response = await browser.GetAsync("/api/online/me", Ct);
        return response.StatusCode == HttpStatusCode.Unauthorized ? null : await TestSpa.ReadAsync<CustomerSession>(response, Ct);
    }

    private static async Task<Guid> AddLoginAsync(
        WebApplicationFactory<Program> factory, string email, string key, string provider = "Google")
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var account = (await scope.ServiceProvider.GetRequiredService<CustomerAccounts>().FindOrCreateAsync(email, Ct))!;
        var users = scope.ServiceProvider.GetRequiredService<UserManager<CustomerAccount>>();
        var added = await users.AddLoginAsync(account, new UserLoginInfo(provider, key, provider));
        Assert.True(added.Succeeded);
        return account.Id;
    }
}
