using System.Net;
using System.Reflection;
using AispaStudio.Api.Data;
using AispaStudio.Api.Mail;
using AispaStudio.Api.MailIntake;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Wolverine;

namespace AispaStudio.Api.Tests;

/// <summary>
/// „Per Mail senden“ ohne Versandweg (T-363): Mit dem <see cref="LoggingMailSender"/> und ohne selbst versendendes Postfach antwortet die API mit einem Fehler,
/// legt nichts in die Queue und vermerkt nichts als gesendet.
/// </summary>
public sealed class DocumentMailRouteTests(ApiFixture fixture)
{
    private const string NoRoute = "kein Mailversand eingerichtet";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Ohne_Versandweg_wird_der_Beleg_nicht_gesendet_und_nichts_vermerkt()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var receipt = await ReceiptPdfTests.SellTeaAsync(spa);

        var (response, published) = await SendAsync(spa, $"/api/pos/receipts/{receipt.Id}/send");

        await AssertNotSentAsync(spa, response, published);
    }

    [Fact]
    public async Task Ohne_Versandweg_wird_die_Bestellung_nicht_gesendet_und_nichts_vermerkt()
    {
        var (spa, order, _) = await PurchaseOrderPdfTests.OrderAsync(fixture);

        var (response, published) = await SendAsync(spa, $"/api/purchase-orders/{order.Id}/send");

        await AssertNotSentAsync(spa, response, published);
    }

    [Fact]
    public async Task Ohne_Versandweg_wird_der_Bericht_nicht_gesendet_und_steht_nicht_im_Export_Protokoll()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var query = $"from={TestSpa.Monday:yyyy-MM-dd}&until={TestSpa.Monday:yyyy-MM-dd}";

        var (response, published) = await SendAsync(spa, $"/api/reports/locations/{spa.Location.Id}/management/send?{query}");

        await AssertNotSentAsync(spa, response, published);
        await using var scope = ScopeOf(spa);
        Assert.False(await Db(scope).Exports.AnyAsync(Ct));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Ohne_Versandweg_werden_Gutschein_und_Terminbestaetigung_nicht_gesendet(bool voucher)
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var path = voucher
            ? $"/api/pos/vouchers/{(await VoucherPdfTests.SellVoucherAsync(spa)).Voucher.Id}/send"
            : $"/api/appointments/{(await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id)).Id}/confirmation/send";

        var (response, published) = await SendAsync(spa, path);

        await AssertNotSentAsync(spa, response, published);
    }

    [Fact]
    public async Task Ohne_Versandweg_werden_persoenliche_Dienstplaene_nicht_gesendet_und_nichts_vermerkt()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await spa.PutAsync<RosterDayResult>($"/api/locations/{spa.Location.Id}/roster/{spa.Anna.Id}/{TestSpa.Monday:yyyy-MM-dd}",
            new RosterDayInput([new RosterEntry(RosterKind.Work, spa.Location.Id, new TimeOnly(8, 0), new TimeOnly(12, 0))], null), Ct);
        using var anna = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Therapist, [spa.Location.Id], spa.Anna.Id);

        var (response, published) = await SendAsync(spa, $"/api/locations/{spa.Location.Id}/roster/personal/send", new SendPersonalRostersRequest(TestSpa.Monday, 1, spa.Anna.Id));

        await AssertNotSentAsync(spa, response, published);
    }

    [Fact]
    public async Task Mit_selbst_versendendem_Postfach_geht_der_Beleg_in_die_Queue_und_wird_vermerkt()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var receipt = await ReceiptPdfTests.SellTeaAsync(spa);
        await AddSendingMailboxAsync(spa);

        var (response, published) = await SendAsync(spa, $"/api/pos/receipts/{receipt.Id}/send");

        using (response)
        {
            Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        }

        Assert.Single(published.OfType<SendSpaMail>());
        await using var check = ScopeOf(spa);
        Assert.Single(await Db(check).SentDocuments.AsNoTracking().ToListAsync(Ct));
    }

    [Fact]
    public async Task Ein_gesendeter_Bericht_steht_sofort_im_Export_Protokoll_auch_wenn_der_Client_erst_nach_dem_Speichern_bestaetigen_will()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await AddSendingMailboxAsync(spa);
        var query = $"from={TestSpa.Monday:yyyy-MM-dd}&until={TestSpa.Monday:yyyy-MM-dd}";

        var (response, _) = await SendAsync(spa, $"/api/reports/locations/{spa.Location.Id}/management/send?{query}", confirmsExport: true);

        using (response)
        {
            Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
            Assert.False(response.Headers.Contains(ExportConfirmation.ReceiptHeader));
        }

        await using var scope = ScopeOf(spa);
        Assert.Single(await Db(scope).Exports.AsNoTracking().ToListAsync(Ct));
    }

    private async Task AddSendingMailboxAsync(TestSpa spa)
    {
        await using var scope = ScopeOf(spa);
        // Das Geheimnis wird hier nie gelesen: Die Queue ist in diesem Host durch die Aufzeichnung ersetzt.
        Db(scope).SpaMailboxes.Add(new SpaMailbox { Name = $"Postfach {Guid.NewGuid():N}", Kind = MailboxKind.Graph, Address = $"spa-{Guid.NewGuid():N}@example.test", SendReplies = true, ProtectedSecret = "test" });
        await Db(scope).SaveChangesAsync(Ct);
    }

    /// <summary>Sendet an einer API ohne gemeinsamen Versand; die Queue ist durch eine Aufzeichnung ersetzt, damit „nichts in der Queue“ ohne Warten prüfbar ist.</summary>
    private async Task<(HttpResponseMessage Response, IReadOnlyList<object> Published)> SendAsync(TestSpa spa, string path, object? body = null, bool confirmsExport = false)
    {
        var published = new List<object>();
        var bus = DispatchProxy.Create<IMessageBus, RecordingBus>();
        ((RecordingBus)(object)bus).Published = published;
        await using var host = fixture.Factory.WithWebHostBuilder(b => b.ConfigureTestServices(services =>
        {
            services.AddSingleton<IMailSender>(sp => ActivatorUtilities.CreateInstance<LoggingMailSender>(sp));
            services.AddScoped<IMessageBus>(_ => bus);
        }));
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        client.DefaultRequestHeaders.Add("Cookie", spa.Cookie);
        if (confirmsExport)
        {
            client.DefaultRequestHeaders.Add(ExportConfirmation.RequestHeader, ExportConfirmation.AfterSave);
        }

        var response = await client.PostAsJsonAsync(path, body ?? new SendDocumentRequest("anna@example.at"), TestSpa.Json, Ct);
        await response.Content.LoadIntoBufferAsync(Ct);
        return (response, published);
    }

    private async Task AssertNotSentAsync(TestSpa spa, HttpResponseMessage response, IReadOnlyList<object> published)
    {
        using (response)
        {
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Contains(NoRoute, await response.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
        }

        Assert.Empty(published.OfType<SendSpaMail>());
        await using var scope = ScopeOf(spa);
        Assert.False(await Db(scope).SentDocuments.AnyAsync(Ct));
    }

    private AsyncServiceScope ScopeOf(TestSpa spa)
    {
        var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        return scope;
    }

    private static AispaDbContext Db(AsyncServiceScope scope) => scope.ServiceProvider.GetRequiredService<AispaDbContext>();

    public class RecordingBus : DispatchProxy
    {
        public List<object> Published { get; set; } = [];

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod?.Name != nameof(IMessageBus.PublishAsync))
            {
                throw new NotSupportedException(targetMethod?.Name);
            }

            lock (Published)
            {
                Published.Add(args![0]!);
            }

            return ValueTask.CompletedTask;
        }
    }
}
