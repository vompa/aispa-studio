using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using AispaStudio.Api.Sync;
using AispaStudio.Contracts;
using Microsoft.AspNetCore.Mvc.Testing;
using Npgsql;

namespace AispaStudio.Api.Tests;

/// <summary>Nachholen abgelehnter Zeilen.</summary>
public sealed partial class SyncTests
{
    [Theory]
    [InlineData("abgesagt")]
    [InlineData("hier abgesagt")]
    [InlineData("Platz wird frei")]
    [InlineData("ohne Gerät")]
    [InlineData("anderer Raum")]
    [InlineData("verlegt")]
    [InlineData("anderes Gerät")]
    [InlineData("abgesagt, Holen bricht ab")]
    public async Task Ein_bestehender_Termin_bekommt_keine_Belegung_nachgetragen(string way)
    {
        var (localDb, centralDb, runner) = await SyncedSpaAsync();
        var tenant = await ScalarAsync<Guid>(localDb, """SELECT "Id" FROM aispa."Tenants" """);
        var (appointment, room) = await AppointmentOnBothSidesAsync(localDb, centralDb);
        var (mine, theirs, replaced, device) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var kind = way is "anderes Gerät" or "ohne Gerät" ? "Equipment" : "Room";
        var resource = kind == "Equipment" ? device : room;
        var owner = $"'{appointment}'";
        // „hier abgesagt“ ist die Gegenrichtung: Die Belegung zum Termin kommt von der zentralen Seite und wird hier abgelehnt.
        var (here, there) = way == "hier abgesagt" ? ("NULL", owner) : (owner, "NULL");
        await ExecuteAsync(localDb, Booking(mine, kind, resource, 10, here, tenant));
        await ExecuteAsync(centralDb, Booking(theirs, kind, resource, 10, there, tenant));
        var cancel = $"""UPDATE aispa."Appointments" SET "Status" = 'Cancelled' WHERE "Id" = '{appointment}';""";
        var free = $"""DELETE FROM aispa."ResourceBookings" WHERE "Id" = '{theirs}';""";
        if (way == "abgesagt, Holen bricht ab")
        {
            // Zentral schon abgesagt, hier noch nicht angekommen: Der erste Lauf endet nach dem Senden.
            await ExecuteAsync(centralDb, cancel);
            await ExecuteAsync(localDb, """
                CREATE FUNCTION public.stop_pull() RETURNS trigger LANGUAGE plpgsql AS $f$
                BEGIN
                    IF current_setting('aispa.sync_origin', true) = 'zentrale' THEN RAISE EXCEPTION 'Verbindung weg'; END IF;
                    RETURN NEW;
                END $f$;
                CREATE TRIGGER stop_pull BEFORE INSERT OR UPDATE ON aispa."Appointments" FOR EACH ROW EXECUTE FUNCTION public.stop_pull();
                """);
            await Assert.ThrowsAnyAsync<PostgresException>(() => runner.RunOnceAsync(Ct));
            await ExecuteAsync(localDb, """DROP TRIGGER stop_pull ON aispa."Appointments" """);
            await ExecuteAsync(centralDb, free);
        }
        else
        {
            if (way == "anderer Raum")
            {
                var location = await ScalarAsync<Guid>(localDb, """SELECT "Id" FROM aispa."Locations" """);
                await ExecuteAsync(localDb, $"""
                    INSERT INTO aispa."Rooms" ("Id", "LocationId", "Name", "CleaningMinutes", "Places", "IsArea", "IsActive", "TenantId")
                    VALUES ('{device}', '{location}', 'Zwei', 0, 1, false, true, '{tenant}')
                    """);
            }
            else if (way == "ohne Gerät")
            {
                var planned = $"""
                    SET session_replication_role = replica;
                    UPDATE aispa."Appointments" SET "EquipmentId" = '{device}' WHERE "Id" = '{appointment}';
                    RESET session_replication_role;
                    """;
                await ExecuteAsync(localDb, planned);
                await ExecuteAsync(centralDb, planned);
            }

            await runner.RunOnceAsync(Ct);
            if (way == "hier abgesagt")
            {
                await ExecuteAsync(localDb, $"""DELETE FROM aispa."ResourceBookings" WHERE "Id" = '{mine}';""" + cancel);
            }
            else
            {
                // Die zentrale Seite ändert den Termin, und im selben Zug wird der alte Platz frei.
                await ExecuteAsync(centralDb, free + way switch
                {
                    "abgesagt" => cancel,
                    // Der Termin bleibt, wie er ist: Auch dann trägt der Abgleich nichts nach.
                    "Platz wird frei" => string.Empty,
                    // P30: neu geplant ohne Gerät.
                    "ohne Gerät" => $"""UPDATE aispa."Appointments" SET "EquipmentId" = NULL, "UpdatedAt" = now() WHERE "Id" = '{appointment}'""",
                    // P31: Die andere Stelle hat den Termin in einen anderen Raum verlegt.
                    "anderer Raum" => Booking(replaced, kind, device, 10, owner, tenant)
                        + $"""UPDATE aispa."Appointments" SET "RoomId" = '{device}', "UpdatedAt" = now() WHERE "Id" = '{appointment}'""",
                    "anderes Gerät" => Booking(replaced, kind, Guid.NewGuid(), 10, owner, tenant)
                        + $"""UPDATE aispa."Appointments" SET "UpdatedAt" = now() WHERE "Id" = '{appointment}'""",
                    _ => Booking(replaced, kind, resource, 14, owner, tenant)
                        + $"""UPDATE aispa."Appointments" SET "Start" = '2027-01-11 14:00+00' WHERE "Id" = '{appointment}'""",
                });
            }
        }

        for (var i = 0; i < 3; i++)
        {
            await runner.RunOnceAsync(Ct);
        }

        var (central, local) = way switch
        {
            // Ob die alte Belegung noch zum Termin gehört, weiß der Abgleich nicht: Sie bleibt, wo sie ist, und der Hinweis bleibt offen.
            "verlegt" or "anderes Gerät" or "anderer Raum" => (Ids(replaced), Ids(mine, replaced)),
            "Platz wird frei" or "ohne Gerät" => ("", Ids(mine)),
            _ => ("", ""),
        };
        var stays = way is not ("abgesagt" or "hier abgesagt" or "abgesagt, Holen bricht ab");
        var bookings = $"""
            SELECT coalesce(string_agg("Id"::text, ',' ORDER BY "Id"::text COLLATE "C"), '') FROM aispa."ResourceBookings"
             WHERE "AppointmentId" = '{appointment}'
            """;
        Assert.Equal(central, await ScalarAsync<string>(centralDb, bookings));
        Assert.Equal(local, await ScalarAsync<string>(localDb, bookings));
        Assert.Equal(stays ? 1L : 0L, await ScalarAsync<long>(localDb, OpenConflicts));
        if (stays)
        {
            Assert.EndsWith("neu speichern.", await ScalarAsync<string>(localDb, "SELECT reason FROM sync.conflicts WHERE resolved_at IS NULL"));
        }
    }

    [Theory]
    [InlineData("Raum kommt wieder")]
    [InlineData("Hinweis zum Termin erledigt")]
    public async Task Richtige_Belegung_eines_hier_verlegten_Termins_bleibt(string way)
    {
        var (localDb, centralDb, runner) = await SyncedSpaAsync();
        var tenant = await ScalarAsync<Guid>(localDb, """SELECT "Id" FROM aispa."Tenants" """);
        var location = await ScalarAsync<Guid>(localDb, """SELECT "Id" FROM aispa."Locations" """);
        var (appointment, _) = await AppointmentOnBothSidesAsync(localDb, centralDb);
        var (mine, theirs, fresh, person) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        await ExecuteAsync(localDb, $"""
            INSERT INTO aispa."Rooms" ("Id", "LocationId", "Name", "CleaningMinutes", "Places", "IsArea", "IsActive", "TenantId")
            VALUES ('{fresh}', '{location}', 'Neu', 0, 1, false, true, '{tenant}')
            """);
        await runner.RunOnceAsync(Ct);
        // Zentral löscht jemand den Raum und belegt die Person; hier zieht der Termin gleichzeitig in den Raum um.
        await ExecuteAsync(centralDb, $"""DELETE FROM aispa."Rooms" WHERE "Id" = '{fresh}';""" + Booking(theirs, "Employee", person, 10, "NULL", tenant));
        await ExecuteAsync(localDb, Booking(mine, "Employee", person, 10, $"'{appointment}'", tenant)
            + $"""UPDATE aispa."Appointments" SET "RoomId" = '{fresh}', "UpdatedAt" = now() WHERE "Id" = '{appointment}'""");
        await runner.RunOnceAsync(Ct);
        if (way == "Raum kommt wieder")
        {
            await ExecuteAsync(localDb, $"""UPDATE aispa."Rooms" SET "Name" = 'Neu 2' WHERE "Id" = '{fresh}'""");
        }
        else
        {
            await ExecuteAsync(localDb, "UPDATE sync.conflicts SET resolved_at = now() WHERE table_name = 'Appointments'");
        }

        await runner.RunOnceAsync(Ct);
        await runner.RunOnceAsync(Ct);

        Assert.Equal(1L, await ScalarAsync<long>(localDb, $"""SELECT count(*) FROM aispa."ResourceBookings" WHERE "Id" = '{mine}'"""));
    }

    [Theory]
    [InlineData("Tag zurückgesetzt")]
    [InlineData("Eintrag wartet auf Standort")]
    public async Task Zentraler_Dienst_kommt_an_sobald_hier_nichts_mehr_im_Weg_steht(string way)
    {
        var (localDb, centralDb, runner) = await SyncedSpaAsync();
        var tenant = await ScalarAsync<Guid>(localDb, """SELECT "Id" FROM aispa."Tenants" """);
        var (employee, day, place) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        await ExecuteAsync(localDb, $"""
            INSERT INTO aispa."Employees" ("Id", "DisplayName", "Color", "IsActive", "Languages", "TenantId")
            VALUES ('{employee}', 'Mia', '#000000', true, ARRAY[]::text[], '{tenant}')
            """);
        await runner.RunOnceAsync(Ct);
        string Day(Guid id) => $"""
            INSERT INTO aispa."RosterDays" ("Id", "EmployeeId", "Date", "UpdatedAt", "TenantId")
            VALUES ('{id}', '{employee}', '2027-01-11', now(), '{tenant}');
            """;
        if (way == "Tag zurückgesetzt")
        {
            await ExecuteAsync(localDb, Day(Guid.NewGuid()));
            await ExecuteAsync(centralDb, Day(day));
        }
        else
        {
            // Den Standort gibt es zentral, hier ist er noch nicht angekommen.
            await ExecuteAsync(centralDb, $"""
                SET session_replication_role = replica;
                INSERT INTO aispa."Locations" ("Id", "Name", "TimeZone", "Currency", "GuestMessageDelayMinutes", "TenantId")
                VALUES ('{place}', 'Ischl', 'Europe/Vienna', 'EUR', 0, '{tenant}');
                RESET session_replication_role;
                """ + Day(day) + $"""
                INSERT INTO aispa."RosterDayEntries" ("Id", "RosterDayId", "Kind", "LocationId", "Start", "End", "TenantId")
                VALUES (gen_random_uuid(), '{day}', 'Work', '{place}', '09:00', '17:00', '{tenant}');
                """);
        }

        await runner.RunOnceAsync(Ct);
        await ExecuteAsync(way == "Tag zurückgesetzt" ? localDb : centralDb, way == "Tag zurückgesetzt"
            ? """DELETE FROM aispa."RosterDays" """
            : $"""UPDATE aispa."Locations" SET "Name" = 'Bad Ischl' WHERE "Id" = '{place}'""");
        for (var i = 0; i < 3; i++)
        {
            await runner.RunOnceAsync(Ct);
        }

        const string State = """
            SELECT coalesce((SELECT string_agg("Id"::text, ',') FROM aispa."RosterDays"), 'kein Tag')
                || ', Einträge ' || (SELECT count(*) FROM aispa."RosterDayEntries")
            """;
        Assert.Equal(await ScalarAsync<string>(centralDb, State), await ScalarAsync<string>(localDb, State));
        Assert.Equal(0L, await ScalarAsync<long>(localDb, OpenConflicts));
    }

    [Theory]
    [InlineData("Raum fehlt drüben")]
    [InlineData("neu gespeichert")]
    [InlineData("Platz belegt, Abbruch vor dem Vermerk")]
    public async Task Ein_neuer_Termin_kommt_samt_Belegungen_nach_und_neu_Speichern_schliesst_den_Hinweis(string way)
    {
        var (localDb, centralDb, runner) = await SyncedSpaAsync();
        var tenant = await ScalarAsync<Guid>(localDb, """SELECT "Id" FROM aispa."Tenants" """);
        await using var local = fixture.Factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("ConnectionStrings:aispadb", localDb);
            b.UseSetting("Hosting:Standalone", "true");
        });
        using var anonymous = local.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var signedIn = await anonymous.PostAsJsonAsync("/api/auth/standalone/login", new PasswordLogin("eva", "seeblick-2026"), TestSpa.Json, Ct);
        using var team = local.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        team.DefaultRequestHeaders.Add("Cookie", string.Join("; ", signedIn.Headers.GetValues("Set-Cookie").Select(c => c.Split(';')[0])));
        async Task<T> Send<T>(HttpMethod method, string path, object body)
        {
            using var request = new HttpRequestMessage(method, path) { Content = JsonContent.Create(body, options: TestSpa.Json) };
            var response = await team.SendAsync(request, Ct);
            return await TestSpa.ReadAsync<T>(response, Ct);
        }

        // Ein echter Termin über die API dieser Stelle.
        var location = await Send<LocationDto>(HttpMethod.Post, "/api/locations",
            new LocationInput("Wien", "Europe/Vienna", "EUR", [new OpeningHours(DayOfWeek.Monday, new(9, 0), new(20, 0))]));
        var room = await Send<RoomDto>(HttpMethod.Post, $"/api/locations/{location.Id}/rooms", new RoomInput("Raum A", 0));
        if (way != "neu gespeichert")
        {
            // Der Raum geht nicht mit: Die zentrale Seite lehnt den neuen Termin samt Belegungen ab.
            await ExecuteAsync(localDb, "DELETE FROM sync.changes WHERE table_name = 'Rooms'");
        }

        var massage = await Send<QualificationDto>(HttpMethod.Post, "/api/qualifications", new QualificationInput("Massage"));
        await Send<EmployeeDto>(HttpMethod.Post, "/api/employees",
            new EmployeeInput("Anna", "#2f6f5e", [massage.Id], [new WorkingHours(location.Id, DayOfWeek.Monday, new(9, 0), new(17, 0))]));
        var treatment = await Send<TreatmentDto>(HttpMethod.Post, "/api/treatments",
            new TreatmentInput("Massage", 50, 0, 0, 79m, [massage.Id], [room.Id], []));
        var customer = await Send<CustomerDto>(HttpMethod.Post, "/api/customers",
            new CustomerInput("Eva", "Muster", "eva@example.at", "+43 664 000", null, null));
        var appointment = await Send<AppointmentDto>(HttpMethod.Post, "/api/appointments",
            new AppointmentRequest(location.Id, treatment.Id, customer.Id, TestSpa.At(10), null, null, null, null));
        await runner.RunOnceAsync(Ct);
        const string Bookings = """SELECT coalesce(string_agg("Id"::text, ',' ORDER BY "Id"), '') FROM aispa."ResourceBookings" WHERE "AppointmentId" IS NOT NULL""";
        if (way == "Raum fehlt drüben")
        {
            Assert.Equal("", await ScalarAsync<string>(centralDb, Bookings));
            await ExecuteAsync(localDb, """UPDATE aispa."Rooms" SET "Name" = 'Raum B' """);
            await runner.RunOnceAsync(Ct);
            await runner.RunOnceAsync(Ct);
            Assert.Equal(await ScalarAsync<string>(localDb, Bookings), await ScalarAsync<string>(centralDb, Bookings));
            Assert.NotEqual("", await ScalarAsync<string>(centralDb, Bookings));
            Assert.Equal(0L, await ScalarAsync<long>(localDb, OpenConflicts));
            return;
        }

        if (way == "Platz belegt, Abbruch vor dem Vermerk")
        {
            // Der Termin kommt nach, der Raum ist zentral vergeben, und der Lauf endet, bevor er das vermerken kann.
            await ExecuteAsync(centralDb, $"""
                INSERT INTO aispa."ResourceBookings" ("Id", "Kind", "ResourceId", "Slot", "From", "Until", "TenantId")
                VALUES (gen_random_uuid(), 'Room', '{room.Id}', 0, '2000-01-01', '2100-01-01', '{tenant}')
                """);
            await ExecuteAsync(localDb, """
                UPDATE aispa."Rooms" SET "Name" = 'Raum B';
                CREATE FUNCTION public.stop_note() RETURNS trigger LANGUAGE plpgsql AS $f$ BEGIN RAISE EXCEPTION 'Prozess weg'; END $f$;
                CREATE TRIGGER stop_note BEFORE INSERT OR UPDATE ON sync.conflicts FOR EACH ROW EXECUTE FUNCTION public.stop_note();
                """);
            await Assert.ThrowsAnyAsync<PostgresException>(() => runner.RunOnceAsync(Ct));
            await ExecuteAsync(localDb, "DROP TRIGGER stop_note ON sync.conflicts");
            await runner.RunOnceAsync(Ct);

            var reason = await ScalarAsync<string>(localDb,
                "SELECT reason FROM sync.conflicts WHERE resolved_at IS NULL AND table_name = 'ResourceBookings' AND direction = 'push'");
            Assert.StartsWith("Zentral abgelehnt: Der Termin steht dort schon.", reason, StringComparison.Ordinal);
            Assert.EndsWith("neu speichern.", reason, StringComparison.Ordinal);
            return;
        }

        // Eine Belegung dieses PCs ohne Gegenstück, wie nach einer Neuplanung an der zentralen Seite: Der Hinweis hängt.
        var stale = Guid.NewGuid();
        await ExecuteAsync(centralDb, Booking(Guid.NewGuid(), "Equipment", stale, 10, "NULL", tenant));
        await ExecuteAsync(localDb, Booking(Guid.NewGuid(), "Equipment", stale, 10, $"'{appointment.Id}'", tenant));
        await runner.RunOnceAsync(Ct);
        await ExecuteAsync(centralDb, Booking(Guid.NewGuid(), "Equipment", Guid.NewGuid(), 14, $"'{appointment.Id}'", tenant));
        await runner.RunOnceAsync(Ct);
        await runner.RunOnceAsync(Ct);
        const string Stuck = "SELECT count(*) FROM sync.conflicts WHERE resolved_at IS NULL AND direction = 'push'";
        Assert.Equal(1L, await ScalarAsync<long>(localDb, Stuck));

        // „Vor- und Nachbereitung ändern“, ohne etwas zu ändern, und „Übernehmen“.
        var current = await Send<AppointmentDto>(HttpMethod.Put, $"/api/appointments/{appointment.Id}/times", new AppointmentTimesRequest(0, 0, null));
        await runner.RunOnceAsync(Ct);
        await runner.RunOnceAsync(Ct);

        Assert.Equal(0L, await ScalarAsync<long>(localDb, OpenConflicts));
        Assert.Equal(await ScalarAsync<string>(centralDb, Bookings), await ScalarAsync<string>(localDb, Bookings));
        Assert.Equal(appointment.Id, current.Id);
    }

    private static string Ids(params Guid[] ids) => string.Join(',', ids.Select(i => i.ToString()).Order(StringComparer.Ordinal));

    private static string Booking(Guid id, string kind, Guid resource, int hour, string appointment, Guid tenant) => $"""
        INSERT INTO aispa."ResourceBookings" ("Id", "Kind", "ResourceId", "Slot", "From", "Until", "AppointmentId", "TenantId")
        VALUES ('{id}', '{kind}', '{resource}', 0, '2027-01-11 {hour}:00+00', '2027-01-11 {hour}:50+00', {appointment}, '{tenant}');
        """;

    /// <summary>Ein Termin um 10 Uhr, den beide Seiten haben (Behandlung und Gast dazu lässt der Test weg).</summary>
    private static async Task<(Guid Appointment, Guid Room)> AppointmentOnBothSidesAsync(string localDb, string centralDb)
    {
        var tenant = await ScalarAsync<Guid>(localDb, """SELECT "Id" FROM aispa."Tenants" """);
        var location = await ScalarAsync<Guid>(localDb, """SELECT "Id" FROM aispa."Locations" """);
        var (appointment, room) = (Guid.NewGuid(), Guid.NewGuid());
        var row = $"""
            SET session_replication_role = replica;
            INSERT INTO aispa."Appointments" ("Id", "LocationId", "TreatmentId", "CustomerId", "Source", "EmployeeId", "RoomId", "Start", "End", "BlockedFrom",
                "BlockedUntil", "PreparationMinutes", "FollowUpMinutes", "ExtraFollowUpMinutes", "HandsOnMinutes", "ProcessingMinutes", "Status", "Price",
                "CancelledByBusiness", "PlatformPayment", "AcceptInPlatformPending", "GuestMoves", "CreatedAt", "UpdatedAt", "TenantId")
            VALUES ('{appointment}', '{location}', '{Guid.Empty}', '{Guid.Empty}', 'Reception', '{Guid.Empty}', '{room}', '2027-01-11 10:00+00',
                '2027-01-11 10:50+00', '2027-01-11 10:00+00', '2027-01-11 10:50+00', 0, 0, 0, 50, 0, 'Booked', 80, false, 'None', false, 0,
                '2027-01-01', '2027-01-01', '{tenant}');
            RESET session_replication_role;
            """;
        await ExecuteAsync(localDb, row);
        await ExecuteAsync(centralDb, row);
        return (appointment, room);
    }

    [Fact]
    public async Task Nachholen_ueberschreibt_nichts_was_waehrend_des_Laufs_gespeichert_wird()
    {
        var (localDb, centralDb, runner) = await SyncedSpaAsync();
        var tenant = await ScalarAsync<Guid>(localDb, """SELECT "Id" FROM aispa."Tenants" """);
        var (first, second, other) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        await ExecuteAsync(localDb, Qualification(first, "alt", tenant) + Qualification(other, "andere", tenant));
        await runner.RunOnceAsync(Ct);
        await ExecuteAsync(localDb, Rename(first, "Sauna"));
        await ExecuteAsync(centralDb, Qualification(second, "Sauna", tenant));
        await runner.RunOnceAsync(Ct);
        await ExecuteAsync(centralDb, Rename(second, "frei"));
        await ExecuteAsync(localDb, Rename(other, "andere 2"));

        // Der Lauf wartet beim Einspielen an einer anderen Zeile; jetzt speichert jemand zentral die nachgeholte.
        await using var holder = new NpgsqlConnection(centralDb);
        await holder.OpenAsync(Ct);
        await using var tx = await holder.BeginTransactionAsync(Ct);
        await using (var hold = new NpgsqlCommand($"""SELECT 1 FROM aispa."Qualifications" WHERE "Id" = '{other}' FOR UPDATE""", holder, tx))
        {
            await hold.ExecuteNonQueryAsync(Ct);
        }

        var run = runner.RunOnceAsync(Ct);
        const string Waiting = "SELECT count(*) FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'";
        for (var i = 0; i < 100 && await ScalarAsync<long>(centralDb, Waiting) == 0; i++)
        {
            await Task.Delay(100, Ct);
        }

        var edit = ExecuteAsync(centralDb, Rename(first, "neu"));
        await Task.Delay(500, Ct);
        await tx.CommitAsync(Ct);
        await run;
        await edit;

        Assert.Equal("neu", await ScalarAsync<string>(centralDb, NameOf(first)));
    }

    [Fact]
    public async Task Offener_Hinweis_kommt_auch_nach_einer_neuen_Spalte_an()
    {
        var (localDb, centralDb, runner) = await SyncedSpaAsync();
        var tenant = await ScalarAsync<Guid>(localDb, """SELECT "Id" FROM aispa."Tenants" """);
        var (first, second) = (Guid.NewGuid(), Guid.NewGuid());
        await ExecuteAsync(localDb, Qualification(first, "alt", tenant));
        await runner.RunOnceAsync(Ct);
        await ExecuteAsync(localDb, Rename(first, "Sauna"));
        await ExecuteAsync(centralDb, Qualification(second, "Sauna", tenant));
        await runner.RunOnceAsync(Ct);

        const string Migration = """ALTER TABLE aispa."Qualifications" ADD COLUMN "Probe" boolean NOT NULL DEFAULT false""";
        await ExecuteAsync(localDb, Migration);
        await ExecuteAsync(centralDb, Migration);
        await ExecuteAsync(centralDb, Rename(second, "frei"));
        await runner.RunOnceAsync(Ct);

        Assert.Equal("Sauna", await ScalarAsync<string>(centralDb, NameOf(first)));
    }

    [Fact]
    public async Task Ganzer_Bestand_nimmt_weder_offene_noch_von_Hand_erledigte_Zeilen_zurueck()
    {
        var (localDb, centralDb, runner) = await SyncedSpaAsync();
        var tenant = await ScalarAsync<Guid>(localDb, """SELECT "Id" FROM aispa."Tenants" """);
        var (first, second, third) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        await ExecuteAsync(localDb, Qualification(first, "alt", tenant));
        await runner.RunOnceAsync(Ct);
        // „first“ lehnt die zentrale Seite ab (offen), „third“ lehnt diese Stelle ab und jemand erledigt den Hinweis.
        await ExecuteAsync(localDb, Rename(first, "Sauna") + Qualification(third, "Bad", tenant));
        await ExecuteAsync(centralDb, Qualification(second, "Sauna", tenant) + Qualification(Guid.NewGuid(), "Bad", tenant));
        await runner.RunOnceAsync(Ct);
        var theirs = await ScalarAsync<Guid>(centralDb, $"""SELECT "Id" FROM aispa."Qualifications" WHERE "Name" = 'Bad' AND "Id" <> '{third}'""");
        await ExecuteAsync(localDb, "UPDATE sync.conflicts SET resolved_at = now() WHERE table_name = 'Qualifications' AND direction = 'pull'");
        await ExecuteAsync(localDb, Rename(third, "hier frei"));

        // Eine andere Stelle ändert etwas und räumt nach der Frist auf.
        await ExecuteAsync(centralDb, Qualification(Guid.NewGuid(), "andere Stelle", tenant));
        await ExecuteAsync(centralDb, """
            WITH gone AS (DELETE FROM sync.changes WHERE xid < pg_snapshot_xmin(pg_current_snapshot()) RETURNING xid)
            INSERT INTO sync.pruned (up_to) SELECT max(xid) FROM gone HAVING count(*) > 0
            ON CONFLICT (single) DO UPDATE SET up_to = GREATEST(sync.pruned.up_to, EXCLUDED.up_to), pruned_at = now()
            """);
        await runner.RunOnceAsync(Ct);

        Assert.Equal("Sauna", await ScalarAsync<string>(localDb, NameOf(first)));
        Assert.Equal(0L, await ScalarAsync<long>(localDb, $"""SELECT count(*) FROM aispa."Qualifications" WHERE "Id" = '{theirs}'"""));
        Assert.Equal(1L, await ScalarAsync<long>(localDb, """SELECT count(*) FROM aispa."Qualifications" WHERE "Name" = 'andere Stelle'"""));
    }

    [Fact]
    public async Task Je_Zeile_ein_offener_Hinweis_und_das_Erloeskonto_bleibt_offen_bis_es_angekommen_ist()
    {
        var (localDb, centralDb, runner) = await SyncedSpaAsync();
        var tenant = await ScalarAsync<Guid>(localDb, """SELECT "Id" FROM aispa."Tenants" """);
        var (mine, theirs) = (Guid.NewGuid(), Guid.NewGuid());
        string Account(Guid id) => $"""INSERT INTO aispa."RevenueAccounts" ("Id", "Code", "Name", "TenantId") VALUES ('{id}', 'R1', 'Massagen', '{tenant}');""";
        await ExecuteAsync(localDb, Account(mine));
        await ExecuteAsync(centralDb, Account(theirs));
        await runner.RunOnceAsync(Ct);
        // Noch hat keine Belegzeile das Konto gebraucht; erledigt darf es trotzdem nicht werden.
        var account = await ScalarAsync<long>(localDb, "SELECT id FROM sync.conflicts WHERE table_name = 'RevenueAccounts' AND direction = 'push'");
        // Den Weg nennt nur der Hinweis zur eigenen Zeile; das Konto der anderen Stelle ist gültig.
        async Task<string> ReasonAsync(string direction) =>
            await ScalarAsync<string>(localDb, $"SELECT reason FROM sync.conflicts WHERE table_name = 'RevenueAccounts' AND direction = '{direction}'");
        Assert.Contains("Hier ein Konto mit eigener Nummer anlegen", await ReasonAsync("push"), StringComparison.Ordinal);
        Assert.EndsWith("fehlen deshalb auf diesem PC.", await ReasonAsync("pull"), StringComparison.Ordinal);
        await using (var local = fixture.Factory.WithWebHostBuilder(b =>
                     {
                         b.UseSetting("ConnectionStrings:aispadb", localDb);
                         b.UseSetting("Hosting:Standalone", "true");
                     }))
        {
            using var anonymous = local.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
            var signedIn = await anonymous.PostAsJsonAsync("/api/auth/standalone/login", new PasswordLogin("eva", "seeblick-2026"), TestSpa.Json, Ct);
            using var team = local.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
            team.DefaultRequestHeaders.Add("Cookie", string.Join("; ", signedIn.Headers.GetValues("Set-Cookie").Select(c => c.Split(';')[0])));
            Assert.Equal(global::System.Net.HttpStatusCode.Conflict,
                (await team.PostAsync($"/api/system/sync/conflicts/{account}/resolve", null, Ct)).StatusCode);
        }

        // Zweimal nimmt diese Stelle der letzten Inhaberin den Zugang: ein Hinweis, nicht zwei.
        for (var i = 0; i < 2; i++)
        {
            await ExecuteAsync(localDb, """UPDATE aispa."StaffAccess" SET "IsActive" = false""");
            await runner.RunOnceAsync(Ct);
        }

        Assert.Equal(1L, await ScalarAsync<long>(localDb,
            "SELECT count(*) FROM sync.conflicts WHERE table_name = 'StaffAccess' AND resolved_at IS NULL"));
    }

    [Fact]
    public async Task Viele_offene_Zeilen_laufen_gebuendelt_reihum_und_ohne_Sperre_fuer_andere()
    {
        var (localDb, centralDb, runner) = await SyncedSpaAsync();
        var tenant = await ScalarAsync<Guid>(localDb, """SELECT "Id" FROM aispa."Tenants" """);
        var location = await ScalarAsync<Guid>(localDb, """SELECT "Id" FROM aispa."Locations" """);
        var theirs = Guid.NewGuid();
        string Register(Guid id) => $"""
            INSERT INTO aispa."CashRegisters" ("Id", "LocationId", "Code", "FiscalId", "Country", "IsPractice", "ReceiptHeader", "IsActive", "CreatedAt",
                "LastReceiptNumber", "TurnoverCounter", "TenantId")
            VALUES ('{id}', '{location}', 'K1', 'K1', 'AT', true, '', true, now(), 0, 0, '{tenant}');
            """;
        var mine = Guid.NewGuid();
        await ExecuteAsync(localDb, Register(mine) + $"""
            INSERT INTO aispa."CashMovements" ("Id", "RegisterId", "Kind", "Amount", "Reason", "At", "TenantId")
            SELECT gen_random_uuid(), '{mine}', 'Deposit', 10, 'Wechselgeld', now(), '{tenant}' FROM generate_series(1, 200);
            """);
        await ExecuteAsync(centralDb, Register(theirs));
        await runner.RunOnceAsync(Ct);

        // Jemand an der zentralen Seite hat gerade gespeichert und noch nicht abgeschlossen: Kein Lauf darf dahinter warten.
        await using (var editor = new NpgsqlConnection(centralDb))
        {
            await editor.OpenAsync(Ct);
            await using var tx = await editor.BeginTransactionAsync(Ct);
            await using (var save = new NpgsqlCommand(Qualification(Guid.NewGuid(), "an der Rezeption", tenant), editor, tx))
            {
                await save.ExecuteNonQueryAsync(Ct);
            }

            await runner.RunOnceAsync(Ct).WaitAsync(TimeSpan.FromSeconds(30), Ct);
            await tx.CommitAsync(Ct);
        }

        // 16 ms je Umlauf zur zentralen Seite (die Verzögerung wird auf den Takt des Rechners aufgerundet).
        await using (var line = new SlowLine(new NpgsqlConnectionStringBuilder(centralDb), 10))
        {
            var slow = new SyncRunner(localDb, line.ConnectionString, "gmunden");
            foreach (var run in new[] { "erster Lauf", "zweiter Lauf" })
            {
                var (watch, before) = (Stopwatch.StartNew(), line.Sent);
                await slow.RunOnceAsync(Ct);
                TestContext.Current.TestOutputHelper!.WriteLine($"200 offene Zeilen, {run}: {watch.ElapsedMilliseconds} ms, {line.Sent - before} Anfragen");
                // Die Zeit hängt am Rechner, die Zahl der Umläufe am Code.
                Assert.InRange(line.Sent - before, 1, 110);
            }
        }

        // Sobald die Kasse ankommen kann, kommt jede Zeile an die Reihe.
        await ExecuteAsync(centralDb, $"""UPDATE aispa."CashRegisters" SET "FiscalId" = 'K2' WHERE "Id" = '{theirs}'""");
        for (var i = 0; i < 12 && await ScalarAsync<long>(localDb, OpenConflicts) > 0; i++)
        {
            await runner.RunOnceAsync(Ct);
        }

        Assert.Equal(200L, await ScalarAsync<long>(centralDb, """SELECT count(*) FROM aispa."CashMovements" """));
        Assert.Equal(0L, await ScalarAsync<long>(localDb, OpenConflicts));
    }

    private static string Qualification(Guid id, string name, Guid tenant) =>
        $"""INSERT INTO aispa."Qualifications" ("Id", "Name", "TenantId") VALUES ('{id}', '{name}', '{tenant}');""";

    private static string Rename(Guid id, string name) => $"""UPDATE aispa."Qualifications" SET "Name" = '{name}' WHERE "Id" = '{id}';""";

    private static string NameOf(Guid id) => $"""SELECT "Name" FROM aispa."Qualifications" WHERE "Id" = '{id}'""";

    /// <summary>Weg zur Datenbank mit Laufzeit: verzögert jede Anfrage und zählt sie.</summary>
    private sealed class SlowLine : IAsyncDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly CancellationTokenSource _stop = new();
        private readonly string _host;
        private readonly int _port;
        private readonly TimeSpan _delay;
        private int _sent;

        public SlowLine(NpgsqlConnectionStringBuilder target, int delayMilliseconds)
        {
            (_host, _port, _delay) = (target.Host!, target.Port, TimeSpan.FromMilliseconds(delayMilliseconds));
            _listener.Start();
            ConnectionString = new NpgsqlConnectionStringBuilder(target.ConnectionString)
            {
                Host = "127.0.0.1",
                Port = ((IPEndPoint)_listener.LocalEndpoint).Port,
                Pooling = false,
            }.ConnectionString;
            _ = AcceptAsync();
        }

        public string ConnectionString { get; }

        public int Sent => Volatile.Read(ref _sent);

        public async ValueTask DisposeAsync()
        {
            await _stop.CancelAsync();
            _listener.Dispose();
            _stop.Dispose();
        }

        private async Task AcceptAsync()
        {
            try
            {
                while (true)
                {
                    var client = await _listener.AcceptTcpClientAsync(_stop.Token);
                    var server = new TcpClient();
                    await server.ConnectAsync(_host, _port, _stop.Token);
                    (client.NoDelay, server.NoDelay) = (true, true);
                    _ = PumpAsync(client, server, request: true);
                    _ = PumpAsync(server, client, request: false);
                }
            }
            catch (Exception ex) when (ex is OperationCanceledException or SocketException or ObjectDisposedException)
            {
            }
        }

        private async Task PumpAsync(TcpClient from, TcpClient to, bool request)
        {
            var buffer = new byte[65536];
            try
            {
                int read;
                while ((read = await from.GetStream().ReadAsync(buffer, _stop.Token)) > 0)
                {
                    if (request)
                    {
                        Interlocked.Increment(ref _sent);
                        await Task.Delay(_delay, _stop.Token);
                    }

                    await to.GetStream().WriteAsync(buffer.AsMemory(0, read), _stop.Token);
                }
            }
            catch (Exception ex) when (ex is OperationCanceledException or IOException or ObjectDisposedException or InvalidOperationException)
            {
            }
            finally
            {
                to.Close();
            }
        }
    }
}
