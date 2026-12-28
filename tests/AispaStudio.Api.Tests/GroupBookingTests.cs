using System.Net;
using AispaStudio.Api.Data;
using AispaStudio.Api.Online;
using AispaStudio.Api.Scheduling;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AispaStudio.Api.Tests;

/// <summary>Paar- und Spa-Tag-Buchung: mehrere Behandlungen gemeinsam, alle oder keine, Paare bevorzugt in der Paarsuite.</summary>
public sealed class GroupBookingTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<CustomerDto> GuestAsync(TestSpa spa, string name) =>
        await spa.PostAsync<CustomerDto>("/api/customers", new CustomerInput(name, $"Gast{Guid.NewGuid():N}", null, null, null, null), Ct);

    private static async Task<RoomDto> CoupleSuiteAsync(TestSpa spa)
    {
        var suite = await spa.PostAsync<RoomDto>($"/api/locations/{spa.Location.Id}/rooms", new RoomInput("Paarsuite", 10, 2), Ct);
        var t = spa.MassageTreatment;
        await spa.PutAsync<TreatmentDto>($"/api/treatments/{t.Id}", new TreatmentInput(t.Name, t.DurationMinutes, t.PreparationMinutes,
            t.FollowUpMinutes, t.Price, t.RequiredQualificationIds, [.. t.RoomIds, suite.Id], t.EquipmentIds), Ct);
        return suite;
    }

    private static Task<HttpResponseMessage> BookGroupAsync(TestSpa spa, DateTimeOffset start, int gap, params GroupBookingItem[] items) =>
        spa.Client.PostAsJsonAsync("/api/appointment-groups", new GroupBookingRequest(spa.Location.Id, start, items, gap), TestSpa.Json, Ct);

    private static async Task<GroupBookingResult> BookGroupOkAsync(TestSpa spa, DateTimeOffset start, int gap, params GroupBookingItem[] items)
    {
        var response = await BookGroupAsync(spa, start, gap, items);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await TestSpa.ReadAsync<GroupBookingResult>(response, Ct);
    }

    [Fact]
    public async Task Gemeinsam_geladene_Planungsdaten_gleichen_den_einzeln_geladenen()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var massage = spa.MassageTreatment;
        var cabin = await spa.PostAsync<RoomDto>($"/api/locations/{spa.Location.Id}/rooms", new RoomInput("Kabine B", 10), Ct);
        var other = await spa.PostAsync<TreatmentDto>("/api/treatments", new TreatmentInput("Peeling", 30, 0, 0, 50m,
            massage.RequiredQualificationIds, [cabin.Id], []), Ct);
        await spa.BookOkAsync(TestSpa.At(10), Ct);
        Assert.Equal(HttpStatusCode.Created, (await spa.BookAsync(TestSpa.At(13), Ct, treatment: other)).StatusCode);

        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        var booking = scope.ServiceProvider.GetRequiredService<BookingService>();
        var loaded = await booking.LoadContextsAsync(spa.Location.Id, [massage.Id, other.Id], TestSpa.Monday, Ct);

        foreach (var treatment in new[] { massage.Id, other.Id })
        {
            var single = (await booking.LoadContextAsync(spa.Location.Id, treatment, TestSpa.Monday, null, Ct))!;
            Assert.Equal(single.Bookings.Select(b => b.Id).Order(), loaded[treatment].Bookings.Select(b => b.Id).Order());
            Assert.Equal(single.Rooms.Select(r => r.Id), loaded[treatment].Rooms.Select(r => r.Id));
            Assert.Equal(single.Employees.Select(e => e.Id).Order(), loaded[treatment].Employees.Select(e => e.Id).Order());
        }

        // Die Belegung der Kabine B gehört nicht in die Planung der Massage.
        Assert.DoesNotContain(loaded[massage.Id].Bookings, b => b.ResourceId == cabin.Id);

        var request = new GroupAvailabilityRequest(TestSpa.Monday, [new(massage.Id, spa.Customer.Id, 0), new(other.Id, spa.Customer.Id, 1)]);
        static IEnumerable<string> Slots(BookingOutcome outcome) => ((BookingOutcome.GroupSlots)outcome).Slots
            .Select(s => string.Join(" ", s.Items.Select(i => $"{i.Start:O} {i.EmployeeId} {i.RoomId}")));
        Assert.Equal(Slots(await booking.GroupAvailabilityAsync(spa.Location.Id, request, Ct)),
            Slots(await booking.GroupAvailabilityAsync(spa.Location.Id, request, Ct, loaded)));
    }

    [Fact]
    public async Task Paar_kommt_gemeinsam_in_die_Paarsuite_einzelne_Gaeste_nicht()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var suite = await CoupleSuiteAsync(spa);
        var partner = await GuestAsync(spa, "Paul");
        var massage = spa.MassageTreatment.Id;

        var couple = await BookGroupOkAsync(spa, TestSpa.At(10), 0,
            new GroupBookingItem(massage, spa.Customer.Id, 0), new GroupBookingItem(massage, partner.Id, 0));
        var single = await spa.BookOkAsync(TestSpa.At(12), Ct);

        Assert.Equal(2, couple.Appointments.Count);
        Assert.All(couple.Appointments, a => Assert.Equal(suite.Id, a.RoomId));
        Assert.All(couple.Appointments, a => Assert.Equal(couple.GroupId, a.GroupId));
        Assert.Equal(TestSpa.At(10), Assert.Single(couple.Appointments.Select(a => a.Start).Distinct()));
        Assert.NotEqual(couple.Appointments[0].EmployeeId, couple.Appointments[1].EmployeeId);
        Assert.NotEqual(suite.Id, single.RoomId);
        Assert.Equal(2, suite.Places);
    }

    [Fact]
    public async Task Gaeste_ohne_Namen_buchen_und_spaeter_nachtragen()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await CoupleSuiteAsync(spa);
        var paul = await GuestAsync(spa, "Paul");
        var massage = spa.MassageTreatment.Id;
        var booker = spa.Customer.Id;

        // Gast 1 und Gast 2 ohne Namen zuerst, danach die buchende Person und noch einmal Gast 1.
        var group = await BookGroupOkAsync(spa, TestSpa.At(10), 30,
            new GroupBookingItem(massage, booker, 0, PlaceholderGuest: 1), new GroupBookingItem(massage, booker, 0, PlaceholderGuest: 2),
            new GroupBookingItem(massage, booker, 1), new GroupBookingItem(massage, booker, 1, PlaceholderGuest: 1));
        Assert.Equal([1, 2, null, 1], group.Appointments.Select(a => a.PlaceholderGuest));
        Assert.All(group.Appointments, a => Assert.Equal(booker, a.CustomerId));

        var named = await spa.PutAsync<GroupBookingResult>($"/api/appointments/{group.Appointments[0].Id}/guest", new AssignGuestRequest(paul.Id), Ct);
        Assert.Equal([group.Appointments[0].Id, group.Appointments[3].Id], named.Appointments.Select(a => a.Id));
        Assert.All(named.Appointments, a => Assert.Equal((paul.Id, (int?)null), (a.CustomerId, a.PlaceholderGuest)));
        var day = await spa.GetAsync<CalendarDay>($"/api/locations/{spa.Location.Id}/calendar?date={TestSpa.Monday:yyyy-MM-dd}", Ct);
        Assert.Equal(2, day.Appointments.Single(a => a.Id == group.Appointments[1].Id).PlaceholderGuest);

        var again = await spa.Client.PutAsJsonAsync($"/api/appointments/{group.Appointments[0].Id}/guest", new AssignGuestRequest(paul.Id), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
        var twice = await BookGroupAsync(spa, TestSpa.At(14), 0,
            new GroupBookingItem(massage, booker, 0, PlaceholderGuest: 1), new GroupBookingItem(massage, booker, 0, PlaceholderGuest: 1));
        Assert.Equal(HttpStatusCode.BadRequest, twice.StatusCode);
    }

    [Fact]
    public async Task Ohne_Verbindung_vorgemerkte_Paarbuchung_wird_mit_ihrer_Id_genau_einmal_gebucht()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var other = await TestSpa.CreateAsync(fixture, Ct);
        var partner = await GuestAsync(spa, "Paul");
        var massage = spa.MassageTreatment.Id;
        var request = new GroupBookingRequest(spa.Location.Id, TestSpa.At(10),
            [new GroupBookingItem(massage, spa.Customer.Id, 0), new GroupBookingItem(massage, partner.Id, 0)], ClientId: Guid.NewGuid());

        var first = await TestSpa.ReadAsync<GroupBookingResult>(
            await spa.Client.PostAsJsonAsync("/api/appointment-groups", request, TestSpa.Json, Ct), Ct);
        var again = await spa.Client.PostAsJsonAsync("/api/appointment-groups", request, TestSpa.Json, Ct);
        var foreign = await other.Client.PostAsJsonAsync("/api/appointment-groups", request with
        {
            LocationId = other.Location.Id,
            Items = [new GroupBookingItem(other.MassageTreatment.Id, other.Customer.Id, 0), new GroupBookingItem(other.MassageTreatment.Id, other.Customer.Id, 1)],
        }, TestSpa.Json, Ct);
        var day = await spa.GetAsync<CalendarDay>($"/api/locations/{spa.Location.Id}/calendar?date={TestSpa.Monday:yyyy-MM-dd}", Ct);

        Assert.Equal(request.ClientId, first.GroupId);
        Assert.Equal(HttpStatusCode.Created, again.StatusCode);
        var repeated = await TestSpa.ReadAsync<GroupBookingResult>(again, Ct);
        Assert.Equal(first.GroupId, repeated.GroupId);
        Assert.Equal(first.Appointments.Select(a => a.Id).Order(), repeated.Appointments.Select(a => a.Id).Order());
        Assert.Equal(HttpStatusCode.BadRequest, foreign.StatusCode);
        Assert.Equal(2, day.Appointments.Count);
    }

    [Fact]
    public async Task Ohne_Paarsuite_gehen_getrennte_Raeume()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var partner = await GuestAsync(spa, "Paul");
        var massage = spa.MassageTreatment.Id;

        var couple = await BookGroupOkAsync(spa, TestSpa.At(10), 0,
            new GroupBookingItem(massage, spa.Customer.Id, 0), new GroupBookingItem(massage, partner.Id, 0));

        Assert.Equal([spa.RoomA.Id, spa.RoomB.Id], couple.Appointments.Select(a => a.RoomId).Order());
    }

    [Fact]
    public async Task Spa_Tag_folgt_nach_Ende_und_Pause()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var massage = spa.MassageTreatment.Id;

        var day = await BookGroupOkAsync(spa, TestSpa.At(10), 15,
            new GroupBookingItem(massage, spa.Customer.Id, 0), new GroupBookingItem(massage, spa.Customer.Id, 1));

        Assert.Equal(TestSpa.At(10), day.Appointments[0].Start);
        Assert.Equal(day.Appointments[0].End.AddMinutes(15), day.Appointments[1].Start);
    }

    [Fact]
    public async Task Bucht_alles_oder_nichts()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var partner = await GuestAsync(spa, "Paul");
        var massage = spa.MassageTreatment.Id;
        await spa.BookOkAsync(TestSpa.At(11), Ct, employee: spa.Ben.Id);

        var response = await BookGroupAsync(spa, TestSpa.At(11), 0,
            new GroupBookingItem(massage, spa.Customer.Id, 0), new GroupBookingItem(massage, partner.Id, 0));
        var rejected = await response.Content.ReadFromJsonAsync<BookingRejected>(TestSpa.Json, Ct);
        var calendar = await spa.GetAsync<CalendarDay>($"/api/locations/{spa.Location.Id}/calendar?date={TestSpa.Monday:yyyy-MM-dd}", Ct);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.StartsWith("Massage:", rejected!.Message, StringComparison.Ordinal);
        Assert.Single(calendar.Appointments);
    }

    [Fact]
    public async Task Ein_Gast_kann_nicht_zwei_Behandlungen_gleichzeitig_haben()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var massage = spa.MassageTreatment.Id;

        var same = await BookGroupAsync(spa, TestSpa.At(10), 0,
            new GroupBookingItem(massage, spa.Customer.Id, 0), new GroupBookingItem(massage, spa.Customer.Id, 0));
        var gap = await BookGroupAsync(spa, TestSpa.At(10), 0,
            new GroupBookingItem(massage, spa.Customer.Id, 0), new GroupBookingItem(massage, spa.Customer.Id, 2));

        Assert.Equal(HttpStatusCode.BadRequest, same.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, gap.StatusCode);
    }

    [Fact]
    public async Task Freie_Zeiten_passen_fuer_alle_und_lassen_sich_buchen()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var partner = await GuestAsync(spa, "Paul");
        var massage = spa.MassageTreatment.Id;
        await spa.BookOkAsync(TestSpa.At(9, 15), Ct, employee: spa.Anna.Id);
        GroupBookingItem[] items = [new(massage, spa.Customer.Id, 0), new(massage, partner.Id, 0)];

        var slots = await spa.PostAsync<List<GroupSlot>>($"/api/locations/{spa.Location.Id}/appointment-groups/availability",
            new GroupAvailabilityRequest(TestSpa.Monday, items), Ct);
        var first = slots[0];
        var booked = await BookGroupOkAsync(spa, first.Start, 0, items);

        // Anna ist mit Nachbereitung bis 10:15 gebunden, Raum A mit Raumpflege bis 10:30; mit 5 min Vorbereitung geht es erst um 10:45.
        Assert.Equal(TestSpa.At(10, 45), first.Start);
        Assert.All(slots, s => Assert.NotEqual(s.Items[0].EmployeeId, s.Items[1].EmployeeId));
        Assert.Equal(first.Items.Select(i => i.EmployeeId), booked.Appointments.Select(a => a.EmployeeId));
    }

    [Fact]
    public async Task Gemeinsam_stornieren_gibt_alles_frei()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var suite = await CoupleSuiteAsync(spa);
        var partner = await GuestAsync(spa, "Paul");
        var massage = spa.MassageTreatment.Id;
        GroupBookingItem[] items = [new(massage, spa.Customer.Id, 0), new(massage, partner.Id, 0)];
        var couple = await BookGroupOkAsync(spa, TestSpa.At(10), 0, items);

        var cancelled = await spa.PostAsync<GroupBookingResult>(
            $"/api/locations/{spa.Location.Id}/appointment-groups/{couple.GroupId}/cancel", new CancelAppointmentRequest("Krank"), Ct);
        var again = await BookGroupOkAsync(spa, TestSpa.At(10), 0, items);

        Assert.All(cancelled.Appointments, a => Assert.Equal(AppointmentStatus.Cancelled, a.Status));
        Assert.All(again.Appointments, a => Assert.Equal(suite.Id, a.RoomId));
    }

    [Fact]
    public async Task Therapeutin_darf_keine_gemeinsame_Buchung_anlegen()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        using var anna = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Therapist, [spa.Location.Id], spa.Anna.Id);
        var massage = spa.MassageTreatment.Id;

        var response = await anna.PostAsJsonAsync("/api/appointment-groups", new GroupBookingRequest(spa.Location.Id, TestSpa.At(10),
            [new(massage, spa.Customer.Id, 0), new(massage, spa.Customer.Id, 1)]), TestSpa.Json, Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
    private static Task<HttpResponseMessage> MoveGroupAsync(TestSpa spa, Guid groupId, DateTimeOffset start) =>
        spa.Client.PostAsJsonAsync($"/api/locations/{spa.Location.Id}/appointment-groups/{groupId}/move", new MoveGroupRequest(start), TestSpa.Json, Ct);

    [Fact]
    public async Task Paar_wird_gemeinsam_verschoben_und_behaelt_Paarsuite_und_Personen()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var suite = await CoupleSuiteAsync(spa);
        var partner = await GuestAsync(spa, "Paul");
        var massage = spa.MassageTreatment.Id;
        var couple = await BookGroupOkAsync(spa, TestSpa.At(10), 0,
            new GroupBookingItem(massage, spa.Customer.Id, 0), new GroupBookingItem(massage, partner.Id, 0));

        var moved = await TestSpa.ReadAsync<GroupBookingResult>(await MoveGroupAsync(spa, couple.GroupId, TestSpa.At(14)), Ct);
        var oldTimeFree = await spa.BookAsync(TestSpa.At(10), Ct, employee: couple.Appointments[0].EmployeeId);

        Assert.Equal(couple.GroupId, moved.GroupId);
        Assert.Equal(couple.Appointments.Select(a => a.Id).Order(), moved.Appointments.Select(a => a.Id).Order());
        Assert.All(moved.Appointments, a => Assert.Equal(TestSpa.At(14), a.Start));
        Assert.All(moved.Appointments, a => Assert.Equal(suite.Id, a.RoomId));
        Assert.Equal(couple.Appointments.ToDictionary(a => a.Id, a => a.EmployeeId), moved.Appointments.ToDictionary(a => a.Id, a => a.EmployeeId));
        Assert.Equal(HttpStatusCode.Created, oldTimeFree.StatusCode);
    }

    [Fact]
    public async Task Spa_Tag_behaelt_beim_Verschieben_Ablauf_und_Pause()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var massage = spa.MassageTreatment.Id;
        var day = await BookGroupOkAsync(spa, TestSpa.At(10), 15,
            new GroupBookingItem(massage, spa.Customer.Id, 0), new GroupBookingItem(massage, spa.Customer.Id, 1));

        var moved = await TestSpa.ReadAsync<GroupBookingResult>(await MoveGroupAsync(spa, day.GroupId, TestSpa.At(13)), Ct);

        Assert.Equal(TestSpa.At(13), moved.Appointments[0].Start);
        Assert.Equal(moved.Appointments[0].End.AddMinutes(15), moved.Appointments[1].Start);
    }

    [Fact]
    public async Task Verschieben_gelingt_ganz_oder_gar_nicht()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var partner = await GuestAsync(spa, "Paul");
        var massage = spa.MassageTreatment.Id;
        var couple = await BookGroupOkAsync(spa, TestSpa.At(10), 0,
            new GroupBookingItem(massage, spa.Customer.Id, 0), new GroupBookingItem(massage, partner.Id, 0));
        await spa.PostAsync<BlockDto>("/api/blocks", new BlockInput(ResourceKind.Employee, spa.Ben.Id, TestSpa.At(14), TestSpa.At(15), "Schulung"), Ct);

        var response = await MoveGroupAsync(spa, couple.GroupId, TestSpa.At(14));
        var day = await spa.GetAsync<CalendarDay>($"/api/locations/{spa.Location.Id}/calendar?date={TestSpa.Monday:yyyy-MM-dd}", Ct);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.All(day.Appointments.Where(a => a.GroupId == couple.GroupId), a => Assert.Equal(TestSpa.At(10), a.Start));
    }

    [Fact]
    public async Task Eingecheckte_Buchung_wird_nicht_gemeinsam_verschoben()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var partner = await GuestAsync(spa, "Paul");
        var massage = spa.MassageTreatment.Id;
        var couple = await BookGroupOkAsync(spa, TestSpa.At(10), 0,
            new GroupBookingItem(massage, spa.Customer.Id, 0), new GroupBookingItem(massage, partner.Id, 0));
        await spa.SetStatusAsync(couple.Appointments[0].Id, AppointmentStatus.CheckedIn, Ct);

        var response = await MoveGroupAsync(spa, couple.GroupId, TestSpa.At(14));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private async Task SubmitByTabletAsync(TestSpa spa, Guid customerId)
    {
        var link = await spa.PostAsync<AnamnesisTabletLink>($"/api/customers/{customerId}/anamnesis/tablet", new AnamnesisLinkRequest(null, "de"), Ct);
        using var tablet = fixture.CreateClient();
        var submitted = await tablet.PostAsJsonAsync($"/api/online/anamnesis/{AnamnesisChannelTests.Token(link.Url)}",
            new AnamnesisSubmission(AnamnesisChannelTests.Answers(), true, "Eva Muster", "de"), TestSpa.Json, Ct);
        Assert.Equal(HttpStatusCode.NoContent, submitted.StatusCode);
    }

    /// <summary>Ein Foto, das schon an einem Termin hängt, an dem man heute keines mehr hochladen kann.</summary>
    private async Task<Guid> EarlierScanAsync(TestSpa spa, Guid customerId, Guid appointmentId)
    {
        var upload = await AnamnesisChannelTests.UploadAsync(spa, customerId, FakeAnamnesisReader.Unreadable());
        var scan = await AnamnesisChannelTests.WaitReadAsync(spa, customerId, (await TestSpa.ReadAsync<AnamnesisScanDto>(upload, Ct)).Id);
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        await scope.ServiceProvider.GetRequiredService<OnlineDbContext>().AnamnesisScans.Where(s => s.Id == scan.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.AppointmentId, appointmentId), Ct);
        return scan.Id;
    }

    private static Task<HttpResponseMessage> ConfirmScanAsync(TestSpa spa, Guid customerId, Guid scanId) =>
        spa.Client.PostAsJsonAsync($"/api/customers/{customerId}/anamnesis/scans/{scanId}/confirm",
            new AnamnesisScanConfirmation(AnamnesisChannelTests.Answers(), true, true, "Eva Muster", null), TestSpa.Json, Ct);

    [Theory]
    [InlineData("tablet", HttpStatusCode.OK)]
    [InlineData("papier", HttpStatusCode.OK)]
    [InlineData("foto", HttpStatusCode.Accepted)]
    [InlineData("lesen", HttpStatusCode.OK)]
    [InlineData("bestaetigen", HttpStatusCode.OK)]
    public async Task Gast_ohne_Namen_hat_keinen_Anamnesebogen(string way, HttpStatusCode named)
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var paul = await GuestAsync(spa, "Paul");
        var massage = spa.MassageTreatment.Id;
        var group = await BookGroupOkAsync(spa, TestSpa.At(10), 30,
            new GroupBookingItem(massage, spa.Customer.Id, 0, PlaceholderGuest: 1), new GroupBookingItem(massage, paul.Id, 1));
        await SubmitByTabletAsync(spa, spa.Customer.Id);
        await SubmitByTabletAsync(spa, paul.Id);

        // Ein Foto zu einem Termin ohne Namen lässt sich nicht mehr hochladen; zum Bestätigen steht hier eines, das von früher stammt.
        async Task<HttpResponseMessage> ConfirmAsync(Guid customerId, Guid appointmentId)
        {
            var scanId = await EarlierScanAsync(spa, customerId, appointmentId);
            var confirmed = await ConfirmScanAsync(spa, customerId, scanId);
            if (!confirmed.IsSuccessStatusCode)
            {
                Assert.Equal(HttpStatusCode.NoContent, (await spa.Client.DeleteAsync($"/api/customers/{customerId}/anamnesis/scans/{scanId}", Ct)).StatusCode);
            }

            return confirmed;
        }

        Task<HttpResponseMessage> CallAsync(Guid customerId, Guid appointmentId)
        {
            var path = $"/api/customers/{customerId}/anamnesis";
            var input = new AnamnesisLinkRequest(appointmentId, "de");
            return way switch
            {
                "tablet" => spa.Client.PostAsJsonAsync($"{path}/tablet", input, TestSpa.Json, Ct),
                "papier" => spa.Client.PostAsJsonAsync($"{path}/paper", input, TestSpa.Json, Ct),
                "foto" => AnamnesisChannelTests.UploadAsync(spa, customerId, FakeAnamnesisReader.Unreadable(), appointmentId),
                "lesen" => spa.Client.GetAsync($"{path}?appointmentId={appointmentId}", Ct),
                _ => ConfirmAsync(customerId, appointmentId),
            };
        }

        var unnamed = await CallAsync(spa.Customer.Id, group.Appointments[0].Id);
        var other = await CallAsync(paul.Id, group.Appointments[1].Id);

        Assert.Equal(HttpStatusCode.BadRequest, unnamed.StatusCode);
        Assert.Contains("Erst den Namen nachtragen.", await unnamed.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
        Assert.Equal(named, other.StatusCode);
    }

    [Fact]
    public async Task Anamnese_Link_gilt_nicht_ohne_Namen_und_nicht_nach_dem_Nachtragen()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var paul = await GuestAsync(spa, "Paul");
        var massage = spa.MassageTreatment.Id;
        var group = await BookGroupOkAsync(spa, TestSpa.At(10), 30,
            new GroupBookingItem(massage, spa.Customer.Id, 0, PlaceholderGuest: 1), new GroupBookingItem(massage, spa.Customer.Id, 1));
        var placeholder = group.Appointments[0].Id;
        // Die App legt dafür keinen Link mehr an; dieser stammt von früher.
        string token;
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
            token = scope.ServiceProvider.GetRequiredService<AccessLinks>()
                .Create(AccessLinkPurpose.Anamnesis, spa.Customer.Id, placeholder, DateTimeOffset.UtcNow.AddDays(1));
            await scope.ServiceProvider.GetRequiredService<OnlineDbContext>().SaveChangesAsync(Ct);
        }

        using var phone = fixture.CreateClient();
        async Task<HttpStatusCode[]> TryAsync() =>
        [
            (await phone.GetAsync($"/api/online/anamnesis/{token}", Ct)).StatusCode,
            (await phone.PostAsJsonAsync($"/api/online/anamnesis/{token}",
                new AnamnesisSubmission(AnamnesisChannelTests.Answers(), true, "Eva Muster", "de"), TestSpa.Json, Ct)).StatusCode,
        ];

        var unnamed = await TryAsync();
        var scanId = await EarlierScanAsync(spa, spa.Customer.Id, placeholder);
        await spa.PutAsync<GroupBookingResult>($"/api/appointments/{placeholder}/guest", new AssignGuestRequest(paul.Id), Ct);
        var renamed = await TryAsync();
        // Der Termin gehört jetzt Paul: das Foto der buchenden Person wird nicht mehr zu ihrem Bogen, verwerfen lässt es sich.
        var confirmed = await ConfirmScanAsync(spa, spa.Customer.Id, scanId);
        var discarded = await spa.Client.DeleteAsync($"/api/customers/{spa.Customer.Id}/anamnesis/scans/{scanId}", Ct);

        Assert.Equal([HttpStatusCode.NotFound, HttpStatusCode.NotFound], unnamed);
        Assert.Equal([HttpStatusCode.NotFound, HttpStatusCode.NotFound], renamed);
        Assert.Equal((HttpStatusCode.BadRequest, HttpStatusCode.NoContent), (confirmed.StatusCode, discarded.StatusCode));
    }

    [Fact]
    public async Task Karte_eines_Gastes_ohne_Namen_zeigt_nichts_von_der_buchenden_Person()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var booker = await spa.PostAsync<CustomerDto>("/api/customers",
            new CustomerInput("Eva", "Bucher", null, null, new DateOnly(1980, TestSpa.Monday.Month, TestSpa.Monday.Day), null), Ct);
        await SubmitByTabletAsync(spa, booker.Id);
        await spa.PutAsync<CustomerPreferences>($"/api/reports/customers/{booker.Id}/preferences",
            new CustomerPreferences("fest", "Lavendel", null, null, true, null, null, "Pfefferminztee"), Ct);
        var massage = spa.MassageTreatment.Id;
        await spa.PutAsync<List<TreatmentExtraDto>>($"/api/treatments/{massage}/extras", new TreatmentExtraInput[] { new("Wasser", ExtraTiming.OnArrival) }, Ct);
        var group = await BookGroupOkAsync(spa, TestSpa.At(10), 30,
            new GroupBookingItem(massage, booker.Id, 0, spa.Anna.Id, PlaceholderGuest: 1), new GroupBookingItem(massage, booker.Id, 1, spa.Anna.Id));
        var (guestId, ownId) = (group.Appointments[0].Id, group.Appointments[1].Id);
        (await spa.Client.PutAsJsonAsync($"/api/reports/appointments/{guestId}/follow-up", new FollowUpNote("Notiz zum Gast"), TestSpa.Json, Ct))
            .EnsureSuccessStatusCode();
        using var anna = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Therapist, [spa.Location.Id], spa.Anna.Id);

        var plan = await anna.GetFromJsonAsync<DayPlanDto>($"/api/reports/locations/{spa.Location.Id}/day-plan?date={TestSpa.Monday:yyyy-MM-dd}", TestSpa.Json, Ct);
        var health = await anna.GetFromJsonAsync<TreatmentHealthHints>($"/api/reports/appointments/{guestId}/health", TestSpa.Json, Ct);
        var servings = await spa.GetAsync<ServingDayDto>($"/api/locations/{spa.Location.Id}/servings?date={TestSpa.Monday:yyyy-MM-dd}", Ct);
        var accesses = await spa.GetAsync<List<HealthAccessEntry>>($"/api/customers/{booker.Id}/anamnesis/accesses", Ct);

        var guest = plan!.Cards.Single(c => c.AppointmentId == guestId);
        Assert.Equal(((int?)1, "Gast 1 · Name folgt", "Fragebogen erst nach dem Nachtragen des Namens"),
            (guest.PlaceholderGuest, guest.CustomerName, guest.AnamnesisStatus));
        Assert.Equal((0, (DateTimeOffset?)null, (string?)null), (guest.VisitNumber, guest.LastVisit, guest.Occasion));
        Assert.Equal(new CustomerPreferences(null, null, null, null, null, null, null, null), guest.Preferences);
        Assert.Empty(guest.History);
        Assert.DoesNotContain(guest.Todo, t => t.Source is "Vorliebe" or "Notiz" or "Anlass");
        Assert.Equal("Notiz zum Gast", guest.FollowUpNote);
        Assert.Equal((false, false, false), (guest.AllergyFlag, guest.CheckAnamnesis, guest.HasHealthHints));

        var own = plan.Cards.Single(c => c.AppointmentId == ownId);
        Assert.Equal((1, true, true), (own.VisitNumber, own.AllergyFlag, own.HasHealthHints));
        Assert.Empty(own.History);
        Assert.DoesNotContain(own.Todo, t => t.Text.Contains("Notiz zum Gast", StringComparison.Ordinal));

        Assert.Equal((null, 0), (health!.SubmittedAt, health.Hints.Count));
        // Nur der eigene Plan mit dem Bogen der buchenden Person schreibt (Kennzeichen); die Karte des Gastes ohne Namen und sein Abruf nichts.
        Assert.Equal([HealthAccessPurpose.AllergyFlag], accesses.Select(a => a.Purpose));
        var serving = servings.Items.Single(i => i.AppointmentId == guestId);
        Assert.Equal(("Gast 1 · Name folgt", (string?)null, false), (serving.CustomerName, serving.Wishes, serving.AnamnesisOnFile));
    }

    [Fact]
    public async Task Karte_und_Auskunft_der_buchenden_Person_kennzeichnen_den_Gast_Termin_ohne_dessen_Notizen()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var booker = spa.Customer.Id;
        var massage = spa.MassageTreatment.Id;
        var group = await BookGroupOkAsync(spa, TestSpa.At(10), 30,
            new GroupBookingItem(massage, booker, 0, spa.Anna.Id, PlaceholderGuest: 1), new GroupBookingItem(massage, booker, 1, spa.Anna.Id));
        var (guestId, ownId) = (group.Appointments[0].Id, group.Appointments[1].Id);
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
            var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
            var guestAppointment = await db.Appointments.SingleAsync(a => a.Id == guestId, Ct);
            var ownAppointment = await db.Appointments.SingleAsync(a => a.Id == ownId, Ct);
            (guestAppointment.Note, guestAppointment.CancelReason) = ("Gastnotiz", "Gaststorno");
            (ownAppointment.Note, ownAppointment.CancelReason) = ("Eigennotiz", "Eigenstorno");
            db.AreaVisits.Add(new AispaStudio.Api.Scheduling.AreaVisit
            {
                LocationId = group.Appointments[0].LocationId,
                RoomId = spa.RoomA.Id,
                CustomerId = booker,
                PlaceholderGuest = 3,
                Note = "Gasteintritt",
                Persons = 1,
                From = TestSpa.At(14),
                Until = TestSpa.At(15),
                CreatedAt = TestSpa.At(8),
                UpdatedAt = TestSpa.At(8),
            });
            db.AreaVisits.Add(new AispaStudio.Api.Scheduling.AreaVisit
            {
                LocationId = group.Appointments[0].LocationId,
                RoomId = spa.RoomA.Id,
                CustomerId = booker,
                Note = "Eigeneintritt",
                Persons = 1,
                From = TestSpa.At(16),
                Until = TestSpa.At(17),
                CreatedAt = TestSpa.At(8),
                UpdatedAt = TestSpa.At(8),
            });
            await db.SaveChangesAsync(Ct);
        }

        foreach (var (id, note) in new[] { (guestId, "Gastnachsorge"), (ownId, "Eigennachsorge") })
        {
            (await spa.Client.PutAsJsonAsync($"/api/reports/appointments/{id}/follow-up", new FollowUpNote(note), TestSpa.Json, Ct))
                .EnsureSuccessStatusCode();
        }

        var list = await spa.GetAsync<List<AppointmentDto>>($"/api/customers/{booker}/appointments", Ct);
        var card = PdfText.Text(await spa.Client.GetByteArrayAsync($"/api/customers/{booker}/card/pdf", Ct));
        var disclosure = PdfText.Text(await spa.Client.GetByteArrayAsync($"/api/customers/{booker}/history/pdf", Ct));
        var export = await spa.Client.GetStringAsync($"/api/customers/{booker}/export", Ct);

        Assert.Equal([null, 1], list.Select(a => a.PlaceholderGuest));
        Assert.Contains("für Gast 1", card, StringComparison.Ordinal);
        Assert.Contains("für Gast 1", disclosure, StringComparison.Ordinal);
        Assert.Contains("Eigennotiz", disclosure, StringComparison.Ordinal);
        Assert.Contains("Eigennachsorge", disclosure, StringComparison.Ordinal);
        Assert.DoesNotContain("Gastnotiz", disclosure, StringComparison.Ordinal);
        Assert.DoesNotContain("Gastnachsorge", disclosure, StringComparison.Ordinal);
        Assert.Contains("Eigenstorno", disclosure, StringComparison.Ordinal);
        Assert.Contains("Eigeneintritt", disclosure, StringComparison.Ordinal);
        Assert.DoesNotContain("Gaststorno", disclosure, StringComparison.Ordinal);
        Assert.DoesNotContain("Gasteintritt", disclosure, StringComparison.Ordinal);
        Assert.Contains("\"placeholderGuest\": 1", export, StringComparison.Ordinal);
        Assert.Contains("für Gast 3", disclosure, StringComparison.Ordinal);
        Assert.Contains("\"placeholderGuest\": 3", export, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assistent_nennt_beim_Termin_ohne_Namen_keinen_Gast_und_schlaegt_keinen_Bogen_vor()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var booker = await spa.PostAsync<CustomerDto>("/api/customers", new CustomerInput("Christian", "Steiner", null, null, null, null), Ct);
        var massage = spa.MassageTreatment.Id;
        var nextMonday = TestSpa.Monday.AddDays(7);
        var group = await BookGroupOkAsync(spa, TestSpa.At(10, date: nextMonday), 30,
            new GroupBookingItem(massage, booker.Id, 0, PlaceholderGuest: 1), new GroupBookingItem(massage, booker.Id, 1, PlaceholderGuest: 2));
        var kit = new AnswerKit(fixture);
        var reference = new AssistantReference(group.Appointments[0].Id, null, booker.Id);

        var state = await kit.StaffAsync(spa, new AssistantQuestion("hat sie die anamnese ausgefüllt", null, Reference: reference), role: StaffRole.Reception);
        var open = await kit.StaffAsync(spa, new AssistantQuestion("schick den bogen", null, Reference: reference), role: StaffRole.Reception);
        var byName = await kit.StaffAsync(spa, new AssistantQuestion("schick steiner den bogen", null), role: StaffRole.Reception);

        var cancel = await kit.StaffAsync(spa, new AssistantQuestion("sag den termin ab", null, Reference: reference), role: StaffRole.Reception);

        Assert.Contains("Gast 1", cancel.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("Steiner", cancel.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("Steiner", state.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("Steiner", open.Text, StringComparison.Ordinal);
        Assert.All(new[] { open, byName }, a => Assert.DoesNotContain(a.Suggestions, s => s.Kind == AssistantSuggestionKind.SendQuestionnaire));
    }
}
