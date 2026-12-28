using System.Net;
using System.Text.Json;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels;
using AispaStudio.Help;

namespace AispaStudio.Desktop.Tests;

/// <summary>KI und Hilfe rechts: Erklärung zur offenen Seite und der KI-Assistent, offen oder zu bleibt gemerkt.</summary>
public sealed class CompanionTests
{
    private static readonly AssistantAnswer Answer = new(AssistantAudience.Reception, "Heute stehen 5 Termine an.",
        [new AssistantFigure("Termine", "5", "4")], [], "Antwort einer KI. Zahlen aus Kalender und Kassa.", []);

    [Fact]
    public void Leiste_zeigt_die_Erklaerung_zur_Seite_und_merkt_sich_offen_oder_zu()
    {
        var store = new MemorySettingsStore();
        var shell = new ShellViewModel(new StubApi().Client(), TestData.Reception(), null, TimeProvider.System,
            new ThemeController(store), "Test", () => Task.CompletedTask);

        Assert.False(shell.Companion.IsOpen);

        Assert.Equal("seite-kalender", shell.Companion.Topic?.Id);
        shell.SelectedPage = Assert.Single(shell.Pages, p => p.Title == "Kassa");
        Assert.Equal("seite-kassa", shell.Companion.Topic?.Id);
        Assert.NotEmpty(shell.Companion.Intro);

        shell.Companion.ToggleCommand.Execute(null);
        Assert.True(store.Load().CompanionOpen);
        var again = new ShellViewModel(new StubApi().Client(), TestData.Reception(), null, TimeProvider.System,
            new ThemeController(store), "Test", () => Task.CompletedTask);
        Assert.True(again.Companion.IsOpen);
        shell.Companion.CloseCommand.Execute(null);
        Assert.False(store.Load().CompanionOpen);
    }

    [Fact]
    public void Erklaerung_kommt_aus_dem_Seitenthema_der_Hilfe()
    {
        var page = new HelpTopic("seite-kassa", "Kassa-Seite", [new HelpParagraph([new HelpSpan("Hier wird kassiert.")]), new HelpHeading(2, "Mehr", "mehr")]);
        var companion = new CompanionViewModel(new StubApi().Client(), new MemorySettingsStore(), true,
            find: id => id == page.Id ? page : null);

        companion.ShowPage("kassa");

        Assert.Same(page, companion.Topic);
        Assert.Equal("Hier wird kassiert.", Assert.Single(companion.Intro).Spans[0].Text);

        // Seite ohne Thema: die Leiste bietet alle Hilfethemen an.
        companion.ShowPage("kunden-ohne-thema");
        Assert.False(companion.HasTopic);
        Assert.Empty(companion.Intro);
    }

    private static CompanionViewModel CompanionWithPages()
    {
        var pages = new[] { new HelpTopic("seite-kassa", "Kassa-Seite", [new HelpParagraph([new HelpSpan("Hier wird kassiert.")])]),
            new HelpTopic("seite-kalender", "Kalender-Seite", [new HelpParagraph([new HelpSpan("Hier stehen die Termine.")])]) };
        return new CompanionViewModel(new StubApi().Client(), new MemorySettingsStore(), true,
            find: id => pages.FirstOrDefault(t => t.Id == id));
    }

    [Fact]
    public void Erklaerung_zur_Seite_ist_standardmaessig_eingeklappt()
    {
        var companion = CompanionWithPages();

        companion.ShowPage("kassa");

        Assert.True(companion.HasTopic);
        Assert.False(companion.TopicOpen);
    }

    [Fact]
    public void Aufgeklappte_Erklaerung_bleibt_beim_Seitenwechsel_aufgeklappt()
    {
        var companion = CompanionWithPages();
        companion.ShowPage("kassa");

        companion.TopicOpen = true;
        companion.ShowPage("kalender");

        Assert.True(companion.TopicOpen);
        Assert.Equal("seite-kalender", companion.Topic?.Id);
    }

    [Fact]
    public void Eingeklappte_Erklaerung_bleibt_beim_Seitenwechsel_eingeklappt()
    {
        var companion = CompanionWithPages();
        companion.ShowPage("kassa");
        companion.TopicOpen = true;
        companion.TopicOpen = false;

        companion.ShowPage("kalender");

        Assert.False(companion.TopicOpen);
    }

    [Fact]
    public async Task Ohne_Modul_stehen_Ueberblick_und_Suche_bereit_und_die_Karte_springt_in_den_Kalender()
    {
        var appointment = Guid.NewGuid();
        var overview = new AssistantOverview(false,
            [new AssistantItem("Termin ohne Raum.", null, null,
                new AssistantSuggestion(AssistantSuggestionKind.OpenAppointment, "Termin", null, null, null, null, appointment, null), null, "Im Kalender zeigen")],
            [], []);
        var stub = new StubApi().On("GET /api/assistant/overview", overview);
        var shell = new ShellViewModel(stub.Client(), TestData.Reception(), null, TimeProvider.System, new ThemeController(new MemorySettingsStore()), "Test",
            () => Task.CompletedTask, modules: new SystemModules(true, false, false, false, false, false, false, false));
        Guid? shown = null;
        shell.Companion.AppointmentRequested = (id, _) => shown = id;

        shell.Companion.ToggleCommand.Execute(null);
        await shell.Companion.LoadOverviewAsync();

        Assert.True(shell.Companion.CanAsk);
        Assert.True(shell.Companion.ShowsOverview);
        Assert.False(shell.Companion.AiConfigured);
        await shell.Companion.OpenRowCommand.ExecuteAsync(Assert.Single(shell.Companion.ActionRows));
        Assert.Equal(appointment, shown);
        shell.Dispose();
    }

    [Fact]
    public async Task Jeder_weitere_Baustein_bekommt_seine_Vorlage_und_die_Zahlen_stehen_bei_der_Auswertung()
    {
        var first = new AssistantBlock(AssistantBlockKind.Answer, "DayOverview", "Heute 2 Termine.", null, "Kalender", null, null, null, [], Type: AssistantBlockType.Appointments);
        var second = new AssistantBlock(AssistantBlockKind.Answer, "Figures", "Letzte 7 Tage.", null, "Kassa", null, null, null, [], Type: AssistantBlockType.Figures);
        var reply = new AssistantAnswer(AssistantAudience.Management, first.Text, [new AssistantFigure("Umsatz", "100 €", null)], [], "Antwort einer KI.", [], first,
            Blocks: [first, second], AiConfigured: true);
        var companion = new CompanionViewModel(new StubApi().On("POST /api/assistant", reply).Client(), new MemorySettingsStore(), true);

        await companion.AskExampleCommand.ExecuteAsync("Heute und Umsatz");

        Assert.Empty(companion.FirstFigures);
        var part = Assert.Single(companion.MoreParts);
        Assert.Equal("100 €", Assert.Single(part.Figures).Value);
        Assert.NotEqual(companion.BlockIcon, part.Icon);
        Assert.True(companion.AiConfigured);
    }

    [Fact]
    public async Task Fragt_den_Assistenten_mit_dem_Standort_des_Kalenders()
    {
        var location = Guid.NewGuid();
        var stub = new StubApi().On("POST /api/assistant", Answer);
        var companion = new CompanionViewModel(stub.Client(), new MemorySettingsStore(), true, () => location);

        Assert.False(companion.AskCommand.CanExecute(null));
        companion.ShowPage("kassa");
        await companion.AskExampleCommand.ExecuteAsync("Was steht heute an?");

        Assert.Equal("Was steht heute an?", companion.Asked);
        Assert.Equal("Heute stehen 5 Termine an.", companion.Answer?.Text);
        Assert.Equal("", companion.Question);
        var sent = JsonSerializer.Deserialize<AssistantQuestion>(Assert.Single(stub.Calls, c => c.Route == "POST /api/assistant").Body!, ApiClient.Json);
        Assert.Equal(new AssistantQuestion("Was steht heute an?", location, "kassa", "windows-app"), sent);
    }

    [Fact]
    public async Task Ohne_KI_bleibt_nur_die_Erklaerung_und_Fehler_sagen_es_deutlich()
    {
        var off = new CompanionViewModel(new StubApi().Client(), new MemorySettingsStore(), false);
        off.Question = "Was steht heute an?";
        Assert.False(off.AskCommand.CanExecute(null));

        var broken = new CompanionViewModel(new StubApi().Client(), new MemorySettingsStore(), true);
        broken.Question = "Umsatz letzte Woche?";
        await broken.AskCommand.ExecuteAsync(null);
        Assert.Null(broken.Answer);
        Assert.Equal("Der Assistent konnte die Frage gerade nicht beantworten.", broken.Error);
        Assert.Equal("Umsatz letzte Woche?", broken.Question);
    }

    private static readonly Guid Location = Guid.NewGuid();
    private static readonly Guid Treatment = Guid.NewGuid();
    private static readonly Guid Lena = Guid.NewGuid();
    private static readonly DateTimeOffset Slot = new(2026, 10, 21, 13, 0, 0, TimeSpan.Zero);

    private static AssistantAnswer WithSuggestions(params AssistantSuggestion[] suggestions) =>
        new(AssistantAudience.Reception, "Morgen ist um 15:00 eine Massage frei.", [], suggestions, "Antwort einer KI.", []);

    private static AssistantSuggestion Free() =>
        new(AssistantSuggestionKind.BookSlot, "Mi., 15:00 Klassische Massage bei Lena", Location, Treatment, Lena, null, null, Slot);

    [Fact]
    public async Task Vorschlaege_sind_Knoepfe_und_oeffnen_Kunde_oder_Termin()
    {
        var customer = Guid.NewGuid();
        var appointment = Guid.NewGuid();
        var stub = new StubApi().On("POST /api/assistant", WithSuggestions(Free(),
            new AssistantSuggestion(AssistantSuggestionKind.OpenCustomer, "Maria Brunner", null, null, null, customer, null, null),
            new AssistantSuggestion(AssistantSuggestionKind.OpenAppointment, "Termin morgen 10:00", null, null, null, null, appointment, Slot)));
        Guid? opened = null;
        (Guid Id, DateTimeOffset? Start)? shown = null;
        var companion = new CompanionViewModel(stub.Client(), new MemorySettingsStore(), true)
        {
            CustomerRequested = id =>
            {
                opened = id;
                return Task.CompletedTask;
            },
            AppointmentRequested = (id, start) => shown = (id, start),
        };

        await companion.AskExampleCommand.ExecuteAsync("Wer ist Frau Brunner?");

        // Ohne Buchungsrecht kein Buchungsknopf.
        Assert.Equal(["Kunde öffnen", "Im Kalender zeigen"], companion.Suggestions.Select(s => s.Action));
        await companion.UseSuggestionCommand.ExecuteAsync(companion.Suggestions[0]);
        Assert.Equal(customer, opened);
        await companion.UseSuggestionCommand.ExecuteAsync(companion.Suggestions[1]);
        Assert.Equal((appointment, (DateTimeOffset?)Slot), shown);
    }

    [Fact]
    public async Task Neuer_Gast_laesst_sich_beim_Buchen_aus_der_Leiste_anlegen_und_ist_dann_gewaehlt()
    {
        var created = new CustomerDto(Guid.NewGuid(), "Mara", "Neu", null, "+43 660 7654321", null, null, null);
        var stub = new StubApi()
            .On("POST /api/assistant", WithSuggestions(Free()))
            .On("GET /api/customers?search=mara neu", new List<CustomerDto>())
            .On("POST /api/customers", created, HttpStatusCode.Created);
        var companion = new CompanionViewModel(stub.Client(), new MemorySettingsStore(), true) { CanBook = true };
        await companion.AskExampleCommand.ExecuteAsync("Wann ist morgen eine Massage frei?");
        await companion.UseSuggestionCommand.ExecuteAsync(Assert.Single(companion.Suggestions));
        companion.Guest!.Query = "Mara Neu";

        companion.StartNewGuestCommand.Execute(null);
        var form = companion.NewGuest!;
        Assert.True(companion.IsCreatingGuest);
        Assert.Equal(("Mara", "Neu"), (form.FirstName, form.LastName));
        form.Phone = "+43 660 7654321";
        await form.CreateCommand.ExecuteAsync(null);

        var call = Assert.Single(stub.Calls, c => c.Route == "POST /api/customers");
        var sent = System.Text.Json.JsonSerializer.Deserialize<CustomerInput>(call.Body!, AispaStudio.Desktop.Services.ApiClient.Json)!;
        Assert.Equal(("Mara", "Neu", "+43 660 7654321"), (sent.FirstName, sent.LastName, sent.Phone));
        Assert.False(companion.IsCreatingGuest);
        Assert.Equal(created, companion.Guest.Customer);
        Assert.True(companion.BookCommand.CanExecute(null));

        // Abbrechen schließt nur die Neuanlage.
        companion.StartNewGuestCommand.Execute(null);
        companion.NewGuest!.CancelCommand.Execute(null);
        Assert.False(companion.IsCreatingGuest);
        Assert.True(companion.IsBooking);
    }

    [Fact]
    public async Task Neuer_Gast_ohne_Namen_meldet_den_Fehler_am_Feld_und_legt_nichts_an()
    {
        var stub = new StubApi()
            .On("POST /api/assistant", WithSuggestions(Free()))
            .On("POST /api/customers", new CustomerDto(Guid.NewGuid(), "Mara", "Neu", null, null, null, null, null), HttpStatusCode.Created);
        var companion = new CompanionViewModel(stub.Client(), new MemorySettingsStore(), true) { CanBook = true };
        await companion.AskExampleCommand.ExecuteAsync("Wann ist morgen eine Massage frei?");
        await companion.UseSuggestionCommand.ExecuteAsync(Assert.Single(companion.Suggestions));
        companion.StartNewGuestCommand.Execute(null);
        var form = companion.NewGuest!;
        string? focus = null;
        form.FocusRequested += field => focus = field;

        Assert.True(form.CreateCommand.CanExecute(null));
        await form.CreateCommand.ExecuteAsync(null);

        Assert.Equal("Bitte einen Vor- oder Nachnamen eintragen.", form.NameError);
        Assert.Equal(NewGuestFormViewModel.NameField, focus);
        Assert.DoesNotContain(stub.Calls, c => c.Route == "POST /api/customers");
        Assert.True(companion.IsCreatingGuest);
        form.LastName = "Neu";
        Assert.Null(form.NameError);
    }

    [Fact]
    public async Task Freie_Zeit_bucht_erst_nach_Wahl_des_Kunden_und_meldet_den_fehlenden_Gast_am_Feld()
    {
        var maria = new CustomerDto(Guid.NewGuid(), "Maria", "Brunner", "maria@example.at", "+43 660 1234567", null, null, null);
        var booked = new List<AppointmentDto>();
        var stub = new StubApi()
            .On("POST /api/assistant", WithSuggestions(Free()))
            .On("GET /api/customers?search=br", new List<CustomerDto> { maria })
            .On("POST /api/appointments", new BookingRejected("Zu dieser Zeit ist nicht alles frei.", []), HttpStatusCode.Conflict);
        var companion = new CompanionViewModel(stub.Client(), new MemorySettingsStore(), true)
        {
            CanBook = true,
            Booked = booked.Add,
        };
        await companion.AskExampleCommand.ExecuteAsync("Wann ist morgen eine Massage frei?");

        var slot = Assert.Single(companion.Suggestions);
        Assert.Equal("Buchen …", slot.Action);
        await companion.UseSuggestionCommand.ExecuteAsync(slot);
        Assert.True(companion.IsBooking);
        string? focus = null;
        companion.FocusRequested += field => focus = field;
        Assert.True(companion.BookCommand.CanExecute(null));
        await companion.BookCommand.ExecuteAsync(null);
        Assert.Equal("Bitte einen Gast wählen.", companion.Guest!.Error);
        Assert.Equal(CompanionViewModel.GuestField, focus);
        Assert.DoesNotContain(stub.Calls, c => c.Route == "POST /api/appointments");

        await companion.Guest!.SearchAsync("br");
        companion.Guest.Customer = Assert.Single(companion.Guest.Results);
        Assert.True(companion.BookCommand.CanExecute(null));

        // Inzwischen vergeben: Hinweis, Auswahl bleibt.
        await companion.BookCommand.ExecuteAsync(null);
        Assert.Equal("Diese Zeit ist inzwischen vergeben. Bitte die Frage noch einmal stellen.", companion.Error);
        Assert.True(companion.IsBooking);
        Assert.Empty(booked);

        // Sonderregelung (R05 Slice 111): nennt die Regel, nicht „vergeben“.
        stub.On("POST /api/appointments", new BookingRejected("Maria hat eine Sonderregelung.", [], StaffRule: true), HttpStatusCode.Conflict);
        await companion.BookCommand.ExecuteAsync(null);
        Assert.Equal("Maria hat eine Sonderregelung. Trotzdem buchen geht im Kalender.", companion.Error);
        Assert.Empty(booked);

        stub.On("POST /api/appointments", TestData.Appointment(10, TestData.Anna));
        await companion.BookCommand.ExecuteAsync(null);
        Assert.False(companion.IsBooking);
        Assert.Equal("Gebucht: Mi., 15:00 Klassische Massage bei Lena für Maria Brunner.", companion.BookedText);
        Assert.Single(booked);
        var sent = JsonSerializer.Deserialize<AppointmentRequest>(stub.Calls.Last(c => c.Route == "POST /api/appointments").Body!, ApiClient.Json)!;
        Assert.Equal((Location, Treatment, maria.Id, Slot, (Guid?)Lena), (sent.LocationId, sent.TreatmentId, sent.CustomerId, sent.Start, sent.EmployeeId));
        Assert.NotNull(sent.ClientId);
    }

    [Fact]
    public void Strg_Leertaste_aus_dem_eingebetteten_Browser_schaltet_die_Leiste_ohne_Bewegung_und_nur_auf_der_eigenen_Seite()
    {
        // R02 Slice 31 (Ä74): die Hilfe meldet die Taste als Nachricht; sie zählt wie der Kurzbefehl, aber nur, solange die Seite offen ist.
        var shell = new ShellViewModel(new StubApi().Client(), TestData.Reception(), null, TimeProvider.System,
            new ThemeController(new MemorySettingsStore()), "Test", () => Task.CompletedTask);

        shell.Help.OnWebMessage("""{"type":"companion"}""");
        Assert.False(shell.Companion.IsOpen);

        shell.SelectedPage = Assert.Single(shell.Pages, p => p.Title == "Hilfe");
        shell.Help.OnWebMessage("""{"type":"companion"}""");
        Assert.True(shell.Companion.IsOpen);
        Assert.True(shell.Companion.Presence.UsingKeyboard);
        shell.Help.OnWebMessage("""{"type":"companion"}""");
        Assert.False(shell.Companion.IsOpen);
    }
}
