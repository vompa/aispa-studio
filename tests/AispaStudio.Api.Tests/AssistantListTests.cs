using System.Text.Json;
using AispaStudio.Api.Assistant;
using AispaStudio.Api.Assistant.Answers;
using AispaStudio.Api.MailIntake.Assistant;
using AispaStudio.Contracts;

namespace AispaStudio.Api.Tests;

/// <summary>
/// Listen-Antworten des Assistenten (Ä316): oben ein Kopfsatz mit der Zahl, darunter eine einzige Liste; die ganze Zeile führt in Kalender, Kundenkarte oder Buchung.
/// Eine nicht verstandene Frage nennt, was erkannt wurde, und bietet passende Fragen an.
/// </summary>
public sealed class AssistantListTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>Sonntag, 28. Februar 2027, 12:00 Uhr in Wien: „morgen“ ist der Testmontag (<see cref="TestSpa.Monday"/>).</summary>
    private static readonly DateTimeOffset SundayNow = new(2027, 2, 28, 11, 0, 0, TimeSpan.Zero);

    private readonly AnswerKit _kit = new(fixture);

    [Fact]
    public async Task Termine_morgen_mit_15_Terminen_ergibt_Kopfsatz_mit_Zahl_und_15_Zeilen()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var guest = await spa.PostAsync<CustomerDto>("/api/customers", new CustomerInput("Lisa", "Berger", null, null, null, null), Ct);
        var brief = await spa.PostAsync<TreatmentDto>("/api/treatments",
            new TreatmentInput("Kurzmassage", 25, 0, 0, 39m, [spa.Massage.Id], [spa.RoomA.Id, spa.RoomB.Id], []), Ct);
        var anna = await BookSeriesAsync(spa, brief, guest.Id, spa.Anna.Id, 8);
        var ben = await BookSeriesAsync(spa, brief, guest.Id, spa.Ben.Id, 7);

        var answer = await _kit.StaffAsync(spa, new AssistantQuestion("termine morgen", null), role: StaffRole.Reception, now: SundayNow);

        Assert.Equal("Montag, 1. März, Wien: 15 Termine.", answer.Text);
        var items = answer.Block!.Items!;
        Assert.Equal(15, items.Count);
        Assert.Equal(("09:00", "Lisa Berger", "Kurzmassage · Anna", "Im Kalender zeigen"), (items[0].Lead, items[0].Title, items[0].Detail, items[0].Action));
        Assert.Equal(AssistantSuggestionKind.OpenAppointment, items[0].Suggestion!.Kind);
        Assert.Equal(anna[0].Id, items[0].Suggestion!.AppointmentId);
        Assert.Equal(anna.Concat(ben).Select(a => a.Id).Order(), items.Select(i => i.Suggestion!.AppointmentId!.Value).Order());
        // Keine zweite Liste: weder Vorschläge für dieselben Termine noch Termine im Text.
        Assert.DoesNotContain(answer.Suggestions, s => s.Kind == AssistantSuggestionKind.OpenAppointment);
        Assert.Null(answer.Block.Table);
    }

    [Fact]
    public async Task Freie_Zeiten_stehen_als_Zeilen_und_nicht_im_Text()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);

        var answer = await _kit.StaffAsync(spa, new AssistantQuestion("Ist am 01.03.2027 um 10 Uhr eine Massage bei Anna frei?", null), role: StaffRole.Reception,
            now: SundayNow);

        var items = answer.Block!.Items!;
        Assert.Equal($"Freie Zeiten für Massage in Wien mit Anna: {items.Count} Vorschläge.", answer.Text);
        Assert.Contains(("10:00", "Montag, 1. März", "Anna", "Buchen …"), items.Select(i => (i.Lead, i.Title, i.Detail, i.Action)));
        Assert.All(items, i => Assert.Equal(AssistantSuggestionKind.BookSlot, i.Suggestion!.Kind));
        Assert.Equal([AssistantSuggestionKind.SearchFreeTime], answer.Suggestions.Select(s => s.Kind));
    }

    [Fact]
    public async Task Kundensuche_mit_zwei_Treffern_ergibt_zwei_Zeilen_zur_Kundenkarte()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var lisa = await spa.PostAsync<CustomerDto>("/api/customers", new CustomerInput("Lisa", "Bergmeister", null, "+43 660 111", null, null), Ct);
        var lukas = await spa.PostAsync<CustomerDto>("/api/customers", new CustomerInput("Lukas", "Bergmeister", null, null, null, null), Ct);

        var answer = await _kit.StaffAsync(spa, new AssistantQuestion("Kunde Bergmeister", null), role: StaffRole.Reception, now: SundayNow);

        Assert.Equal("2 Gäste gefunden.", answer.Text);
        var items = answer.Block!.Items!;
        Assert.Equal([("Lisa Bergmeister", "+43 660 111 · kein kommender Termin"), ("Lukas Bergmeister", "kein kommender Termin")],
            items.Select(i => (i.Title, i.Detail)));
        Assert.Equal([lisa.Id, lukas.Id], items.Select(i => i.Suggestion!.CustomerId!.Value));
        Assert.All(items, i => Assert.Equal((AssistantSuggestionKind.OpenCustomer, "Kundenkarte öffnen"), (i.Suggestion!.Kind, i.Action)));
        Assert.Empty(answer.Suggestions);
    }

    [Fact]
    public async Task Unverstaendliche_Frage_mit_morgen_nennt_es_und_bietet_drei_Fragen()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);

        var answer = await _kit.StaffAsync(spa, new AssistantQuestion("Kaffee morgen mit Anna?", null), role: StaffRole.Reception);

        Assert.Equal(AssistantBlockKind.NoIntent, answer.Block!.Kind);
        Assert.Equal("Dazu habe ich nichts gefunden. Erkannt: morgen, Anna. Meinen Sie vielleicht eine dieser Fragen?", answer.Text);
        Assert.Equal(["Was steht morgen an?", "Wer arbeitet morgen?", "Ist Anna morgen da?"], answer.Block.FollowUps.Select(f => f.Question));
        // Die Angebote sind Fragen, die der Assistent beantwortet (nicht wieder „Dazu habe ich nichts gefunden“).
        foreach (var offer in new[] { "Ist Anna morgen da?", "Wer arbeitet morgen?" })
        {
            var reply = await _kit.StaffAsync(spa, new AssistantQuestion(offer, null), role: StaffRole.Reception);
            Assert.NotEqual(AssistantBlockKind.NoIntent, reply.Block!.Kind);
        }
    }

    [Fact]
    public async Task Unverstaendliche_Frage_im_Backoffice_nennt_weder_Tag_noch_Team()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);

        var answer = await _kit.StaffAsync(spa, new AssistantQuestion("Kaffee morgen mit Anna?", null), role: StaffRole.Backoffice);

        Assert.Equal(AssistantBlockKind.NoIntent, answer.Block!.Kind);
        Assert.Equal("Dazu habe ich nichts gefunden. Meinen Sie vielleicht eine dieser Fragen?", answer.Text);
        Assert.Equal(["Wie lange haben wir heute offen?", "Top-Behandlungen diesen Monat"], answer.Block.FollowUps.Select(f => f.Question));
    }

    [Fact]
    public async Task Namenssuche_zeigt_keine_Termine_aus_nicht_sichtbaren_Standorten()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var guest = await GuestAsync(spa, "Wanda", "Probst");
        await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id, customer: guest.Id);
        var other = await spa.CreateLocationAsync("Graz", [DayOfWeek.Monday], Ct);

        var answer = await _kit.StaffAsync(spa, new AssistantQuestion("Probst", other.Id), role: StaffRole.Reception,
            locations: new HashSet<Guid> { other.Id }, now: SundayNow);

        var row = Assert.Single(answer.Blocks![0].Items!);
        Assert.Contains("kein kommender Termin", row.Detail, StringComparison.Ordinal);
        Assert.DoesNotContain(answer.Suggestions, s => s.Kind == AssistantSuggestionKind.OpenAppointment);
    }

    [Fact]
    public async Task Klick_auf_die_Gastauswahl_zeigt_den_gewaehlten_Gast()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var eva = await GuestAsync(spa, "Eva", "Steiner");
        await GuestAsync(spa, "Karl", "Steiner");
        var first = await _kit.StaffAsync(spa, new AssistantQuestion("Steiner", null), role: StaffRole.Reception, now: SundayNow);
        var choice = first.Blocks!.SelectMany(b => b.FollowUps ?? []).First(f => f.GuestId == eva.Id);

        var answer = await _kit.StaffAsync(spa, new AssistantQuestion(choice.Question, null, GuestId: choice.GuestId), role: StaffRole.Reception, now: SundayNow);

        Assert.Equal("Eva Steiner", Assert.Single(answer.Blocks![0].Items!).Title);
    }

    [Fact]
    public async Task Ohne_KI_Modul_antwortet_die_freie_Suche_nicht_aus_den_Betriebsinformationen()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await spa.PostAsync<BusinessContactDto>("/api/business-contacts", BusinessContactTests.Input("Einbruch"), Ct);

        var answer = await _kit.StaffAsync(spa, new AssistantQuestion("Einbruch", null), availability: new ModuleOff());

        Assert.NotEqual(nameof(BusinessTopic.BusinessContacts), answer.Block?.Topic);
    }

    [Fact]
    public async Task Person_Baustein_ohne_Namen_meint_den_Gast_der_offenen_Karte()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var guest = await GuestAsync(spa, "Wanda", "Probst");

        var answer = await _kit.StaffAsync(spa,
            new AssistantQuestion("Wer ist sie?", null, Reference: new AssistantReference(null, guest.Id, null)),
            model: new PersonBlockModel(), role: StaffRole.Reception);

        Assert.Equal("Wanda Probst", Assert.Single(answer.Blocks![0].Items!).Title);
    }

    private static Task<CustomerDto> GuestAsync(TestSpa spa, string first, string last) =>
        spa.PostAsync<CustomerDto>("/api/customers", new CustomerInput(first, last, null, null, null, null), Ct);

    private sealed class ModuleOff : IAssistantAvailability
    {
        public Task<bool> ModuleOnAsync(CancellationToken ct) => Task.FromResult(false);

        public Task<bool> AiConfiguredAsync(CancellationToken ct) => Task.FromResult(false);
    }

    /// <summary>Ordnet jede Frage als Baustein „Person“ ohne Namen ein, wie das Modell bei „sie“.</summary>
    private sealed class PersonBlockModel : IAiJson
    {
        public Task<T> AskAsync<T>(AiUsageTask task, string system, string prompt, Dictionary<string, JsonElement> schema, CancellationToken ct) =>
            Task.FromResult(JsonSerializer.Deserialize<T>(
                """{"task":"Unknown","blocks":[{"type":"Person","subject":"","period":"","date":{"day":0,"month":0,"year":0}}]}""", ClaudeJson.Json)!);
    }

    /// <summary>Bucht <paramref name="count"/> Termine am Testmontag ab 9:00 Uhr im Abstand von 45 Minuten (Raum A braucht 15 Minuten Pflege).</summary>
    private static async Task<List<AppointmentDto>> BookSeriesAsync(TestSpa spa, TreatmentDto treatment, Guid customer, Guid employee, int count)
    {
        var booked = new List<AppointmentDto>();
        for (var i = 0; i < count; i++)
        {
            var response = await spa.BookAsync(TestSpa.At(9).AddMinutes(45 * i), Ct, employee, treatment: treatment, customer: customer);
            booked.Add(await TestSpa.ReadAsync<AppointmentDto>(response, Ct));
        }

        return booked;
    }
}
