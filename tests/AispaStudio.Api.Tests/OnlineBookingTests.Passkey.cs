using System.Net;
using AispaStudio.Api.Online;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AispaStudio.Api.Tests;

public sealed partial class OnlineBookingTests
{
    [Fact]
    public async Task Der_stille_Passkey_Vorschlag_verbraucht_nicht_das_Kontingent_fuer_den_Code()
    {
        await using var strict = fixture.Factory.WithWebHostBuilder(b => b.UseSetting("OnlineBooking:SensitiveRequestsPerMinute", "2"));
        using var client = strict.CreateClient();

        // Jeder Gast im selben WLAN holt beim Öffnen der Anmeldung eine Aufgabe für den Vorschlag im Mailfeld.
        for (var i = 0; i < 5; i++)
        {
            Assert.Equal(HttpStatusCode.OK, (await client.PostAsync("/api/online/auth/passkey/request-options", null, Ct)).StatusCode);
        }

        var code = await client.PostAsJsonAsync("/api/online/auth/code", new SignInCodeRequest(NewEmail(), "de"), TestSpa.Json, Ct);

        Assert.Equal(HttpStatusCode.Accepted, code.StatusCode);
    }

    [Fact]
    public async Task Passkey_Anmeldung_bei_gleichzeitigem_Speichern_gibt_eine_gueltige_Sitzung()
    {
        var email = NewEmail();
        await SignInWithCodeAsync(email);
        await using var factory = fixture.Factory.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
            s.AddScoped<IPasskeyHandler<CustomerAccount>>(sp => new ChangedMeanwhile(sp, email))));
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

        // Wie die Seite: erst die Aufgabe holen, sie liegt danach im Cookie.
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync("/api/online/auth/passkey/request-options", null, Ct)).StatusCode);
        var login = await client.PostAsJsonAsync("/api/online/auth/passkey/login", new PasskeyCredential("{}"), TestSpa.Json, Ct);
        var me = await client.GetAsync("/api/online/me", Ct);

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
    }

    /// <summary>Bestätigt jeden Passkey; bevor die Anmeldung speichert, ändert ein anderer Weg dasselbe Konto.</summary>
    private sealed class ChangedMeanwhile(IServiceProvider services, string email) : IPasskeyHandler<CustomerAccount>
    {
        public async Task<PasskeyAssertionResult<CustomerAccount>> PerformAssertionAsync(PasskeyAssertionContext context)
        {
            var account = (await services.GetRequiredService<UserManager<CustomerAccount>>().FindByEmailAsync(email))!;
            await using var scope = services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<OnlineDbContext>().Users.Where(u => u.Id == account.Id).ExecuteUpdateAsync(
                s => s.SetProperty(u => u.ConcurrencyStamp, Guid.NewGuid().ToString())
                    .SetProperty(u => u.SecurityStamp, Guid.NewGuid().ToString()), Ct);
            var passkey = new UserPasskeyInfo([1, 2, 3, .. account.Id.ToByteArray()], [4], DateTimeOffset.UtcNow, 1, null, true, false, false, [5], [6]);
            return PasskeyAssertionResult.Success(passkey, account);
        }

        public Task<PasskeyCreationOptionsResult> MakeCreationOptionsAsync(PasskeyUserEntity userEntity, HttpContext httpContext) =>
            throw new NotSupportedException();

        public Task<PasskeyRequestOptionsResult> MakeRequestOptionsAsync(CustomerAccount? user, HttpContext httpContext) =>
            Task.FromResult(new PasskeyRequestOptionsResult { RequestOptionsJson = "{}", AssertionState = "{}" });

        public Task<PasskeyAttestationResult> PerformAttestationAsync(PasskeyAttestationContext context) =>
            throw new NotSupportedException();
    }
}
