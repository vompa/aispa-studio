using AispaStudio.Contracts;

namespace AispaStudio.Api.Tests;

/// <summary>Kundensuche nach Relevanz statt Alphabet (T-288): Rangfolge, letzter Besuch, Gesamtzahl, Seiten und Mandantentrennung.</summary>
public sealed class CustomerSearchRankTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static Task<CustomerDto> AddAsync(TestSpa spa, string firstName, string lastName, string? email = null, string? phone = null) =>
        spa.PostAsync<CustomerDto>("/api/customers", new CustomerInput(firstName, lastName, email, phone, null, null), Ct);

    private static Task<CustomerSearchPage> HitsAsync(TestSpa spa, string search, int skip = 0, int take = 25) =>
        spa.GetAsync<CustomerSearchPage>($"/api/customers/hits?search={Uri.EscapeDataString(search)}&skip={skip}&take={take}", Ct);

    [Fact]
    public async Task Nachname_der_mit_dem_Suchtext_beginnt_steht_vor_dem_Teiltreffer_obwohl_er_im_Alphabet_hinten_liegt()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var tag = Guid.NewGuid().ToString("N")[..6];
        var partial = await AddAsync(spa, "Anna", $"A{tag}ber");
        var prefix = await AddAsync(spa, "Berta", $"{tag}Berger");

        var page = await HitsAsync(spa, tag);

        Assert.Equal([prefix.Id, partial.Id], page.Items.Select(h => h.Id));
        Assert.Equal(2, page.Total);
    }

    [Fact]
    public async Task Telefonnummer_die_genau_passt_steht_vor_einer_die_nur_teilweise_passt()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var partial = await AddAsync(spa, "Anna", "Aaa", phone: "+43 664 87654321");
        var exact = await AddAsync(spa, "Zoe", "Zzz", phone: "+43 664 7654321");

        var page = await HitsAsync(spa, "+43 664 7654321");

        Assert.Equal([exact.Id, partial.Id], page.Items.Select(h => h.Id));
    }

    [Fact]
    public async Task Mailadresse_die_genau_passt_steht_vor_einer_die_nur_teilweise_passt()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var partial = await AddAsync(spa, "Anna", "Aaa", email: "banna@mail.example");
        var exact = await AddAsync(spa, "Zoe", "Zzz", email: "anna@mail.example");

        var page = await HitsAsync(spa, "anna@mail.example");

        Assert.Equal([exact.Id], page.Items.Select(h => h.Id).Take(1));
        Assert.Contains(partial.Id, page.Items.Select(h => h.Id));
    }

    [Fact]
    public async Task Im_gleichen_Rang_steht_der_zuletzt_besuchte_Gast_zuerst_und_der_Besuch_wird_mitgeliefert()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var tag = Guid.NewGuid().ToString("N")[..6];
        var never = await AddAsync(spa, "Anna", $"{tag}Huber");
        var visited = await AddAsync(spa, "Zoe", $"{tag}Hubert");
        var past = await spa.BookInThePastAsync(TestSpa.At(10, date: new DateOnly(2026, 11, 30)), Ct, customer: visited.Id);
        await spa.SetStatusAsync(past.Id, AppointmentStatus.Completed, Ct);

        var page = await HitsAsync(spa, $"{tag}Hub");

        Assert.Equal([visited.Id, never.Id], page.Items.Select(h => h.Id));
        Assert.Equal(past.Start, page.Items[0].LastVisit);
        Assert.Null(page.Items[1].LastVisit);
    }

    [Fact]
    public async Task Gesamtzahl_zaehlt_alle_Treffer_und_die_zweite_Seite_setzt_fort()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var tag = Guid.NewGuid().ToString("N")[..6];
        for (var i = 0; i < 5; i++)
        {
            await AddAsync(spa, $"Gast{i}", $"{tag}Seite{i}");
        }

        var first = await HitsAsync(spa, $"{tag}Seite", take: 3);
        var second = await HitsAsync(spa, $"{tag}Seite", skip: 3, take: 3);

        Assert.Equal((5, 3, 2), (first.Total, first.Items.Count, second.Items.Count));
        Assert.Empty(first.Items.Select(h => h.Id).Intersect(second.Items.Select(h => h.Id)));
    }

    [Fact]
    public async Task Gaeste_eines_anderen_Mandanten_zaehlen_und_erscheinen_nicht()
    {
        var a = await TestSpa.CreateAsync(fixture, Ct);
        var b = await TestSpa.CreateAsync(fixture, Ct);
        var name = $"Mandant{Guid.NewGuid():N}";
        await AddAsync(a, "Anna", name);

        var page = await HitsAsync(b, name);

        Assert.Equal((0, 0), (page.Total, page.Items.Count));
    }
}
