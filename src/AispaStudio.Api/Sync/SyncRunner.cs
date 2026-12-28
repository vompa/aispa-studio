using System.Data;
using AispaStudio.Api.Access;
using AispaStudio.Api.Data;
using Npgsql;
using NpgsqlTypes;

namespace AispaStudio.Api.Sync;

/// <summary>Ergebnis eines Abgleichs: gesendete und geholte Zeilen, abgelehnte Zeilen (Konflikte).</summary>
public sealed record SyncResult(int Pushed, int Pulled, int Conflicts);

/// <summary>
/// Gleicht eine Einzelplatz-Datenbank mit der zentralen PostgreSQL ab (ADR 0041, Schritt 4b). Grundlage ist das Änderungsprotokoll
/// <c>sync.changes</c> auf beiden Seiten (<see cref="ChangeLog"/>). Übertragen wird der aktuelle Stand jeder geänderten Zeile;
/// gelöschte Zeilen werden gelöscht. Gelesen werden nur abgeschlossene Transaktionen unterhalb von <c>pg_snapshot_xmin</c>, der
/// Stand je Gegenstelle liegt in <c>sync.peers</c>.
/// Ein aktiver Inhaber-Zugang bleibt auf beiden Seiten: Lehnt die zentrale Seite eine Zeile ab, die ihr den letzten nähme, gilt ihr
/// Stand und kommt im selben Lauf zurück.
/// Was eine Seite abgelehnt hat, wird bei jedem Lauf erneut versucht, bis es ankommt oder jemand den Hinweis erledigt.
/// Mit <paramref name="healthKeys"/> tauschen die Stellen vorher ihre Schlüssel für Gesundheitsdaten aus (ADR 0048).
/// Nach <paramref name="centralRetention"/> räumt jede Stelle das Protokoll der zentralen Seite auf; wer länger nicht geholt hat (oder
/// neu dazukommt), holt dann den ganzen Bestand seines Spas.
/// </summary>
public sealed partial class SyncRunner(string localConnectionString, string centralConnectionString, string siteId, HealthKeyExchange? healthKeys = null,
    TimeSpan? centralRetention = null)
{
    /// <summary>So lange bleiben Änderungen im Protokoll der zentralen Seite, wenn nichts anderes eingestellt ist.</summary>
    public static readonly TimeSpan DefaultCentralRetention = TimeSpan.FromDays(90);

    /// <summary>Herkunft der Änderungen, die von der zentralen Seite kommen (im lokalen Protokoll).</summary>
    public const string CentralOrigin = "zentrale";

    /// <summary>Kassa: Belege und Kassenjournal werden nur eingefügt, nie überschrieben oder gelöscht (ADR 0041 Abschnitt 4, ADR 0010).</summary>
    internal static readonly HashSet<string> InsertOnly =
        ["aispa.Receipts", "aispa.ReceiptLine", "aispa.ReceiptPayment", "aispa.CashMovements", "aispa.DayClosings"];

    private const string Peer = "zentrale";

    public async Task<SyncResult> RunOnceAsync(CancellationToken ct)
    {
        await using var local = await OpenAsync(localConnectionString, ct);
        await using var central = await OpenAsync(centralConnectionString, ct);
        if (await DatabaseMigrations.LastBeforeBaselineAsync(central, ct) is { } old)
        {
            throw new DatabaseBeforeBaselineException([old]);
        }

        await ChangeLogInstall(local, ct);
        await ChangeLogInstall(central, ct);

        await Execute(local, $"INSERT INTO sync.peers (peer) VALUES ('{Peer}') ON CONFLICT DO NOTHING", ct);

        try
        {
            var tenant = await TenantAsync(local, central, ct);
            if (healthKeys is not null)
            {
                await healthKeys.ExchangeAsync(local, central, tenant, ct);
            }

            var open = await OpenConflictsAsync(local, tenant, ct);

            // Senden: eigene Änderungen (ohne Herkunft) an die zentrale Seite, dazu was sie früher abgelehnt hat.
            var (pushedBelow, pulledBelow) = await PeerStateAsync(local, ct);
            var (outgoing, again, pushUpper, _) = await ReadChangesAsync(local, pushedBelow,
                "origin IS NULL", [], ct, again: KeysOf(open, Push));
            var sent = await ApplyAsync(central, local, outgoing, again, open, Push, siteId, PushRefused, tenant, ct);
            // Was der zentralen Seite die letzte Inhaberin genommen hätte, holt sich diese Stelle in ihrem zentralen Stand zurück.
            var takeBack = sent.Refused.Where(c => c.LastOwner).Select(c => c.Change).ToList();
            var conflicts = await RecordAsync(local, tenant, Push, sent, open, ct,
                // Sonst erst am Ende: Bricht das Holen ab, lehnt die zentrale Seite beim nächsten Lauf wieder ab und nichts geht verloren.
                takeBack.Count == 0 ? pushUpper : null);

            // Holen: Änderungen der zentralen Seite und anderer Stellen für diesen Mandanten, nicht die eigenen.
            var (incoming, fromCentral, pullUpper, everything) = await ReadChangesAsync(central, pulledBelow,
                """
                origin IS DISTINCT FROM @site AND (tenant_id = @tenant OR (table_name = 'Tenants' AND row_key ->> 'Id' = @tenant::text)
                    OR (tenant_id IS NULL AND table_name <> 'Tenants' AND sync.key_tenant(table_schema, table_name, row_key) = @tenant))
                """,
                [("site", siteId, NpgsqlDbType.Text), ("tenant", tenant, NpgsqlDbType.Uuid)], ct, snapshotTenant: tenant,
                again: [.. takeBack, .. KeysOf(open, Pull)]);
            if (everything)
            {
                // Im ganzen Bestand steht auch, was schon entschieden ist: offen Abgelehntes und von Hand Erledigtes bleiben, wie sie sind.
                var kept = await KeptAsync(local, tenant, ct);
                incoming.RemoveAll(c => kept.Contains((KeyOf(c), c.Version!)));
            }

            incoming = [.. incoming.Concat(fromCentral.Where(c => takeBack.Exists(t => KeyOf(t) == KeyOf(c)))).DistinctBy(KeyOf)];
            var received = await ApplyAsync(local, central, incoming, fromCentral, open, Pull, CentralOrigin, PullRefused, tenant, ct);

            // Hier ist seit dem Senden eine Inhaberin weggefallen: dasselbe noch einmal holen, damit die zentrale Seite dann darüber entscheidet.
            // Hat sie selbst keine, käme bei jedem Lauf dasselbe; dann nicht.
            var pullAgain = received.Refused.Exists(c => c.LastOwner) && await HasActiveOwnerAsync(central, tenant, ct);
            conflicts += await RecordAsync(local, tenant, Pull, received, open, ct);

            await using (var tx = await local.BeginTransactionAsync(ct))
            {
                await Execute(local, """
                    UPDATE sync.peers SET pushed_below = @pushed, pulled_below = @pulled, last_run = now(), last_error = NULL WHERE peer = @peer
                    """, ct, ("pushed", pushUpper, NpgsqlDbType.Unknown),
                    ("pulled", pullAgain ? pulledBelow : pullUpper, NpgsqlDbType.Unknown), ("peer", Peer, NpgsqlDbType.Text));
                // Gesendetes braucht lokal niemand mehr; Geholtes liegt im Protokoll der zentralen Seite.
                await Execute(local, "DELETE FROM sync.changes WHERE xid < @upper::xid8", ct, ("upper", pushUpper, NpgsqlDbType.Unknown));
                await tx.CommitAsync(ct);
            }

            await PruneCentralAsync(central, centralRetention ?? DefaultCentralRetention, ct);
            return new SyncResult(outgoing.Count, incoming.Count, conflicts);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await Execute(local, "UPDATE sync.peers SET last_run = now(), last_error = @error WHERE peer = @peer", CancellationToken.None,
                ("error", ex.Message, NpgsqlDbType.Text), ("peer", Peer, NpgsqlDbType.Text));
            throw;
        }
    }

    /// <summary>Eine Zeile mit ihrem Stand; <c>Version</c> ist die Transaktion (<c>xmin</c>), die ihn geschrieben hat.</summary>
    private sealed record Change(string Schema, string Table, string Key, string? Row, string? Version = null)
    {
        public string Name => $"{Schema}.{Table}";
    }

    private sealed record Conflict(Change Change, string Reason, bool LastOwner = false, bool Duplicate = false, string? Seen = null);

    private static async Task<NpgsqlConnection> OpenAsync(string connectionString, CancellationToken ct)
    {
        var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(ct);
        return connection;
    }

    /// <summary>Richtet nur ein, was fehlt oder alt ist: Das Ändern der Tabellen wartet sonst auf jeden, der dort gerade schreibt.</summary>
    private static async Task ChangeLogInstall(NpgsqlConnection connection, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand($"SELECT to_regclass('{ChangeLog.NewestObject}') IS NOT NULL", connection);
        if (!(bool)(await command.ExecuteScalarAsync(ct))!)
        {
            await Execute(connection, ChangeLog.InstallSql, ct);
        }
    }

    /// <summary>
    /// Das Spa dieses Einzelplatzes. Ein neuer PC ohne Spa verbindet sich mit einem bestehenden: welches, sagt der Schlüsselcode
    /// (ADR 0048), und der erste Abgleich holt den ganzen Bestand samt Zugängen.
    /// </summary>
    private async Task<Guid> TenantAsync(NpgsqlConnection local, NpgsqlConnection central, CancellationToken ct)
    {
        var tenants = await TenantsAsync(local, ct);
        return tenants.Count switch
        {
            1 => tenants[0],
            0 when healthKeys is not null => await healthKeys.FindTenantAsync(central, ct),
            0 => throw new InvalidOperationException(
                "Auf diesem PC ist noch kein Spa. Zum Verbinden mit einem bestehenden Spa den Schlüsselcode des Spas eintragen."),
            _ => throw new InvalidOperationException("Der Abgleich braucht eine Einzelplatz-Datenbank mit genau einem Spa."),
        };
    }

    private static async Task<List<Guid>> TenantsAsync(NpgsqlConnection local, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("""SELECT "Id" FROM aispa."Tenants" LIMIT 2""", local);
        await using var reader = await command.ExecuteReaderAsync(ct);
        var tenants = new List<Guid>();
        while (await reader.ReadAsync(ct))
        {
            tenants.Add(reader.GetGuid(0));
        }

        return tenants;
    }

    private static async Task<(string PushedBelow, string PulledBelow)> PeerStateAsync(NpgsqlConnection local, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("SELECT pushed_below::text, pulled_below::text FROM sync.peers WHERE peer = @peer", local);
        command.Parameters.AddWithValue("peer", Peer);
        await using var reader = await command.ExecuteReaderAsync(ct);
        await reader.ReadAsync(ct);
        return (reader.GetString(0), reader.GetString(1));
    }

    /// <summary>
    /// Liest alle Zeilen, die in Transaktionen zwischen <paramref name="below"/> (einschließlich) und dem aktuellen
    /// <c>pg_snapshot_xmin</c> geändert wurden, mit ihrem jetzigen Stand (<c>null</c> = gelöscht). Unterhalb von xmin ist jede
    /// Transaktion abgeschlossen; was darüber liegt, kommt beim nächsten Lauf.
    /// Mit <paramref name="snapshotTenant"/>: ist das Protokoll über <paramref name="below"/> hinaus aufgeräumt, kommt stattdessen der
    /// ganze Bestand dieses Spas (im selben Snapshot, damit nichts zwischen Aufräumen und Lesen verloren geht).
    /// Die Zeilen in <paramref name="again"/> werden im selben Snapshot gelesen, auch ohne Eintrag im Protokoll, und getrennt zurückgegeben.
    /// </summary>
    private static async Task<(List<Change> Changes, List<Change> Again, string Upper, bool Everything)> ReadChangesAsync(
        NpgsqlConnection connection, string below, string filter,
        (string Name, object Value, NpgsqlDbType Type)[] parameters, CancellationToken ct, Guid? snapshotTenant = null,
        IReadOnlyList<Change>? again = null)
    {
        await using var tx = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        string upper;
        await using (var command = new NpgsqlCommand("SELECT pg_snapshot_xmin(pg_current_snapshot())::text", connection, tx))
        {
            upper = (string)(await command.ExecuteScalarAsync(ct))!;
        }

        if (snapshotTenant is { } tenant)
        {
            await using var command = new NpgsqlCommand("SELECT EXISTS (SELECT 1 FROM sync.pruned WHERE up_to >= @below::xid8)", connection, tx);
            command.Parameters.Add(new NpgsqlParameter("below", NpgsqlDbType.Unknown) { Value = below });
            if ((bool)(await command.ExecuteScalarAsync(ct))!)
            {
                var all = await ReadTenantAsync(connection, tx, tenant, ct);
                var wanted = await ReadRowsAsync(connection, tx, (again ?? []).Select(KeyOf), ct);
                await tx.CommitAsync(ct);
                return (all, wanted, upper, true);
            }
        }

        var keys = new List<(string Schema, string Table, string Key)>();
        await using (var command = new NpgsqlCommand($"""
            SELECT DISTINCT table_schema, table_name, row_key::text FROM sync.changes
             WHERE xid >= @below::xid8 AND xid < @upper::xid8 AND {filter}
            """, connection, tx))
        {
            command.Parameters.Add(new NpgsqlParameter("below", NpgsqlDbType.Unknown) { Value = below });
            command.Parameters.Add(new NpgsqlParameter("upper", NpgsqlDbType.Unknown) { Value = upper });
            foreach (var (name, value, type) in parameters)
            {
                command.Parameters.Add(new NpgsqlParameter(name, type) { Value = value });
            }

            await using var reader = await command.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                keys.Add((reader.GetString(0), reader.GetString(1), reader.GetString(2)));
            }
        }

        var changes = await ReadRowsAsync(connection, tx, keys, ct);
        var more = await ReadRowsAsync(connection, tx, (again ?? []).Select(KeyOf), ct);
        await tx.CommitAsync(ct);
        return (changes, more, upper, false);
    }

    /// <summary>Der jetzige Stand der Zeilen zu den Schlüsseln, je Tabelle in einer Abfrage; Zeilen unbekannter Tabellen fehlen.</summary>
    private static async Task<List<Change>> ReadRowsAsync(NpgsqlConnection connection, NpgsqlTransaction tx,
        IEnumerable<(string Schema, string Table, string Key)> keys, CancellationToken ct)
    {
        var wanted = keys.ToList();
        var tables = new Dictionary<string, TableInfo>();
        var rows = new Dictionary<(string, string, string), Change>();
        foreach (var group in wanted.GroupBy(k => (k.Schema, k.Table)))
        {
            var (schema, table) = group.Key;
            var info = await TableAsync(connection, tx, tables, schema, table, ct);
            if (info is null)
            {
                continue;
            }

            await using var command = new NpgsqlCommand($"""
                SELECT q.key, to_jsonb(t)::text, t.xmin::text
                  FROM unnest(@keys) AS q(key)
                 CROSS JOIN LATERAL jsonb_populate_record(NULL::{info.Name}, q.key::jsonb) k
                  LEFT JOIN {info.Name} t ON {info.KeyMatch}
                """, connection, tx);
            command.Parameters.AddWithValue("keys", group.Select(k => k.Key).ToArray());
            await using var reader = await command.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                var key = reader.GetString(0);
                rows[(schema, table, key)] = new Change(schema, table, key,
                    reader.IsDBNull(1) ? null : reader.GetString(1), reader.IsDBNull(2) ? null : reader.GetString(2));
            }
        }

        return [.. wanted.Where(rows.ContainsKey).Select(k => rows[k])];
    }

    /// <summary>
    /// Der ganze Bestand eines Spas aus allen abgeglichenen Tabellen, für eine Stelle, deren Stand im Protokoll nicht mehr vorliegt.
    /// Was zentral in der Zwischenzeit gelöscht wurde, bleibt bei ihr stehen; das Protokoll kennt es nicht mehr.
    /// </summary>
    private static async Task<List<Change>> ReadTenantAsync(NpgsqlConnection connection, NpgsqlTransaction tx, Guid tenant, CancellationToken ct)
    {
        var tables = new List<(string Schema, string Table)>();
        await using (var command = new NpgsqlCommand("""
            SELECT DISTINCT event_object_schema::text, event_object_table::text FROM information_schema.triggers
             WHERE trigger_name = 'aispa_sync_log' ORDER BY 1, 2
            """, connection, tx))
        await using (var reader = await command.ExecuteReaderAsync(ct))
        {
            while (await reader.ReadAsync(ct))
            {
                tables.Add((reader.GetString(0), reader.GetString(1)));
            }
        }

        var cache = new Dictionary<string, TableInfo>();
        var changes = new List<Change>();
        foreach (var (schema, table) in tables)
        {
            var info = await TableAsync(connection, tx, cache, schema, table, ct);
            if (info is null)
            {
                continue;
            }

            var filter = table == "Tenants" ? "(to_jsonb(t) ->> 'Id')::uuid = @tenant" : "sync.row_tenant(@schema, @table, to_jsonb(t)) = @tenant";
            var key = string.Join(", ", info.Key.Select(c => $"'{c.Trim('"')}', t.{c}"));
            await using var command = new NpgsqlCommand($"SELECT jsonb_build_object({key})::text, to_jsonb(t)::text, t.xmin::text FROM {info.Name} t WHERE {filter}",
                connection, tx);
            command.Parameters.AddWithValue("schema", schema);
            command.Parameters.AddWithValue("table", table);
            command.Parameters.AddWithValue("tenant", tenant);
            await using var reader = await command.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                changes.Add(new Change(schema, table, reader.GetString(0), reader.GetString(1), reader.GetString(2)));
            }
        }

        return changes;
    }

    /// <summary>
    /// Löscht im Protokoll der zentralen Seite, was älter als <paramref name="retention"/> ist, und merkt sich bis wohin. Nur
    /// abgeschlossene Transaktionen (unter xmin); Löschen und Merken in einer Transaktion, damit ein Leser beides oder keines sieht.
    /// </summary>
    private static async Task PruneCentralAsync(NpgsqlConnection central, TimeSpan retention, CancellationToken ct)
    {
        if (retention <= TimeSpan.Zero)
        {
            return;
        }

        await using var tx = await central.BeginTransactionAsync(ct);
        await using var command = new NpgsqlCommand("""
            WITH gone AS (
                DELETE FROM sync.changes
                 WHERE changed_at < now() - @retention AND xid < pg_snapshot_xmin(pg_current_snapshot())
                RETURNING xid
            )
            INSERT INTO sync.pruned (up_to)
            SELECT max(xid) FROM gone HAVING count(*) > 0
            ON CONFLICT (single) DO UPDATE SET up_to = GREATEST(sync.pruned.up_to, EXCLUDED.up_to), pruned_at = now()
            """, central, tx);
        command.Parameters.AddWithValue("retention", retention);
        await command.ExecuteNonQueryAsync(ct);
        await tx.CommitAsync(ct);
    }

    /// <summary>
    /// Spielt Änderungen in einer Transaktion ein. Fremdschlüssel sind aufschiebbar, die Reihenfolge ist deshalb egal. Eindeutigkeitsindizes
    /// prüfen dagegen sofort: Eine abgelehnte Zeile wird zurückgenommen und erneut versucht, solange ein Durchgang noch etwas einspielt
    /// (getauschter Zustand, Ketten, Übergabe der Inhaberrolle). Was dann noch abgelehnt ist, wird als Konflikt vermerkt.
    /// Keine Zeile darf dem Spa <paramref name="tenant"/> den letzten aktiven Inhaber-Zugang nehmen, wie beim Sperren im Betrieb.
    /// Belegungen und Fremdschlüssel prüft die Datenbank erst am Ende, damit auch ein Tausch durchgeht. Scheitert diese Prüfung, wird alles
    /// ohne die verursachenden Zeilen neu eingespielt.
    /// Von den früher abgelehnten Zeilen <paramref name="again"/> kommt in derselben Transaktion dazu, was noch dran ist
    /// (<see cref="SelectRetriesAsync"/>).
    /// Für einen Termin, den <paramref name="target"/> vor diesem Lauf schon hat, wird eine Belegung mit offenem Eintrag nie geschrieben:
    /// Ob sie noch zu ihm passt, lässt sich hier nicht sicher sagen. Ist er beidseits abgesagt, geht sie auf <paramref name="source"/> weg.
    /// </summary>
    private async Task<Applied> ApplyAsync(NpgsqlConnection target, NpgsqlConnection source, List<Change> fresh, List<Change> again,
        OpenConflicts open, string direction, string origin, string side, Guid tenant, CancellationToken ct)
    {
        if (fresh.Count == 0 && again.Count == 0)
        {
            return new Applied([], [], [], []);
        }

        await using var tx = await target.BeginTransactionAsync(ct);
        await Execute(target, "SET CONSTRAINTS ALL DEFERRED", ct);
        await Execute(target, $"SELECT set_config('{ChangeLog.OriginSetting}', @origin, true)", ct, ("origin", origin, NpgsqlDbType.Text));

        if (fresh.Concat(again).Any(TouchesAccess))
        {
            // Dieselbe Sperre je Spa wie beim Ändern von Zugängen (SessionStamp), damit die API nicht gleichzeitig die andere sperrt.
            await Execute(target, "SELECT pg_advisory_xact_lock(hashtextextended(@key, 0))", ct,
                ("key", $"person:spa:{tenant}", NpgsqlDbType.Text));
        }

        var tables = new Dictionary<string, TableInfo>();
        var (retries, done) = await SelectRetriesAsync(target, tx, tables, fresh, again, open, direction, ct);
        var rejectedBefore = fresh.Concat(retries)
            .Where(c => c.Name == Bookings && ParentOf(c) is not null && open.ContainsKey((direction, KeyOf(c)))).ToList();
        var owners = await StatesAsync(target, tx, tables, rejectedBefore.Select(c => ParentOf(c)!.Value).Distinct()
            .Select(o => new Change(o.Schema, o.Table, o.Key, null)), "", ct, asOwner: true);
        var held = rejectedBefore.Where(c => owners.ContainsKey(ParentOf(c)!.Value)).ToList();
        List<Change> changes = [.. fresh.Concat(retries).Except(held)];
        var blocked = new List<Conflict>();
        List<Conflict> refused;
        var remaining = changes;
        await Execute(target, "SAVEPOINT sync_batch", ct);
        while (true)
        {
            var rejected = await ApplyRowsAsync(target, tx, tables, remaining, tenant, ct);
            await Execute(target, "SAVEPOINT sync_check", ct);
            try
            {
                await Execute(target, "SET CONSTRAINTS ALL IMMEDIATE", ct);
                refused = [.. blocked.Concat(rejected).Select(c => c with
                {
                    Reason = InsertOnly.Contains(c.Change.Name)
                        ? $"{side}: Noch nicht übertragen, der Abgleich versucht es weiter. {c.Reason}"
                        : $"{side}: {c.Reason}{Advice(c, direction)}",
                })];
                break;
            }
            catch (PostgresException ex) when (ex.SqlState is PostgresErrorCodes.ExclusionViolation or PostgresErrorCodes.ForeignKeyViolation)
            {
                await Execute(target, "ROLLBACK TO SAVEPOINT sync_check", ct);
                var applied = remaining.Except(rejected.Select(c => c.Change)).ToList();
                var offenders = await OffendersAsync(target, tx, tables, applied, ex, ct);
                if (offenders.Count == 0)
                {
                    throw;
                }

                blocked.AddRange(offenders);
                remaining = [.. remaining.Except(offenders.Select(c => c.Change))];
                await Execute(target, "ROLLBACK TO SAVEPOINT sync_batch", ct);
            }
        }

        refused = await WithStatesAsync(target, tx, tables, refused, ct);
        await tx.CommitAsync(ct);

        // Die Löschung auf der Quellseite trägt die Herkunft der anderen, damit der Abgleich sie nicht zurückbringt.
        var removed = await RemoveCancelledAsync(source, [.. held.Where(c => owners[ParentOf(c)!.Value].Version == "true")],
            direction == Push ? CentralOrigin : siteId, ct);
        return new Applied(refused, changes, [.. done, .. removed.Select(c => open[(direction, KeyOf(c))].Id)], [.. held.Except(removed)]);
    }

    /// <summary>Spielt die Zeilen ein und gibt zurück, was die Datenbank sofort abgelehnt hat.</summary>
    private static async Task<List<Conflict>> ApplyRowsAsync(NpgsqlConnection connection, NpgsqlTransaction tx,
        Dictionary<string, TableInfo> tables, List<Change> changes, Guid tenant, CancellationToken ct)
    {
        var pending = changes;
        while (true)
        {
            var rejected = new List<Conflict>();
            foreach (var change in pending)
            {
                if (await TryApplyAsync(connection, tx, tables, change, tenant, ct) is { } no)
                {
                    rejected.Add(new Conflict(change, no.Reason, no.LastOwner, no.Duplicate));
                }
            }

            if (rejected.Count == 0 || rejected.Count == pending.Count)
            {
                return rejected;
            }

            pending = [.. rejected.Select(r => r.Change)];
        }
    }

    /// <summary>
    /// Die eingespielten Zeilen, an denen die Prüfung <paramref name="violation"/> scheitert: Belegungen, die sich mit einer anderen
    /// überschneiden, Zeilen ohne den Eintrag, auf den sie verweisen, und Löschungen von Einträgen, auf die noch verwiesen wird.
    /// </summary>
    private static async Task<List<Conflict>> OffendersAsync(NpgsqlConnection connection, NpgsqlTransaction tx,
        Dictionary<string, TableInfo> tables, List<Change> applied, PostgresException violation, CancellationToken ct)
    {
        var checks = new List<(string Table, bool Deleted, string Sql, string Reason)>();
        if (violation.SqlState == PostgresErrorCodes.ExclusionViolation)
        {
            checks.Add(("aispa.ResourceBookings", false, """
                SELECT EXISTS (SELECT 1 FROM aispa."ResourceBookings" t,
                       jsonb_populate_record(NULL::aispa."ResourceBookings", @key) k, aispa."ResourceBookings" o
                 WHERE t."Id" = k."Id" AND o."Id" <> t."Id" AND o."ResourceId" = t."ResourceId" AND o."Slot" = t."Slot"
                   AND tstzrange(o."From", o."Until") && tstzrange(t."From", t."Until"))
                """, "Raum, Person oder Gerät ist zur selben Zeit schon gebucht."));
        }
        else
        {
            await using var command = new NpgsqlCommand("""
                SELECT cn.nspname::text, c.relname::text, pn.nspname::text, p.relname::text, ca.attname::text, pa.attname::text
                  FROM pg_constraint con
                  JOIN pg_class c ON c.oid = con.conrelid JOIN pg_namespace cn ON cn.oid = c.relnamespace
                  JOIN pg_class p ON p.oid = con.confrelid JOIN pg_namespace pn ON pn.oid = p.relnamespace
                  CROSS JOIN LATERAL unnest(con.conkey, con.confkey) AS cols(child, parent)
                  JOIN pg_attribute ca ON ca.attrelid = c.oid AND ca.attnum = cols.child
                  JOIN pg_attribute pa ON pa.attrelid = p.oid AND pa.attnum = cols.parent
                 WHERE con.conname = @name AND cn.nspname = @schema AND c.relname = @table
                """, connection, tx);
            command.Parameters.AddWithValue("name", violation.ConstraintName!);
            command.Parameters.AddWithValue("schema", violation.SchemaName!);
            command.Parameters.AddWithValue("table", violation.TableName!);
            var columns = new List<(string Child, string Parent)>();
            var (childName, parentName, child, parent) = ("", "", "", "");
            await using (var reader = await command.ExecuteReaderAsync(ct))
            {
                while (await reader.ReadAsync(ct))
                {
                    (childName, parentName) = ($"{reader.GetString(0)}.{reader.GetString(1)}", $"{reader.GetString(2)}.{reader.GetString(3)}");
                    (child, parent) = ($"{Quote(reader.GetString(0))}.{Quote(reader.GetString(1))}", $"{Quote(reader.GetString(2))}.{Quote(reader.GetString(3))}");
                    columns.Add((Quote(reader.GetString(4)), Quote(reader.GetString(5))));
                }
            }

            if (columns.Count == 0 || await TableAsync(connection, tx, tables, violation.SchemaName!, violation.TableName!, ct) is not { } info)
            {
                return [];
            }

            var set = string.Join(" AND ", columns.Select(c => $"t.{c.Child} IS NOT NULL"));
            var missing = string.Join(" AND ", columns.Select(c => $"p.{c.Parent} = t.{c.Child}"));
            checks.Add((childName, false, $"""
                SELECT EXISTS (SELECT 1 FROM {child} t, jsonb_populate_record(NULL::{child}, @key) k
                 WHERE {info.KeyMatch} AND {set} AND NOT EXISTS (SELECT 1 FROM {parent} p WHERE {missing}))
                """, MissingParent));
            checks.Add((parentName, true, $"""
                SELECT EXISTS (SELECT 1 FROM {child} t, jsonb_populate_record(NULL::{parent}, @key) k
                 WHERE {string.Join(" AND ", columns.Select(c => $"t.{c.Child} = k.{c.Parent}"))})
                """, "Wird noch verwendet und bleibt deshalb bestehen."));
        }

        var suspects = checks
            .SelectMany(check => applied.Where(c => c.Name == check.Table && c.Row is null == check.Deleted)
                .Select(change => (Change: change, check.Sql, check.Reason)))
            .ToList();
        var offenders = new List<Conflict>();
        if (suspects.Count == 0)
        {
            return offenders;
        }

        await using var batch = new NpgsqlBatch(connection, tx);
        foreach (var (change, sql, _) in suspects)
        {
            var command = new NpgsqlBatchCommand(sql);
            command.Parameters.Add(new NpgsqlParameter("key", NpgsqlDbType.Jsonb) { Value = change.Key });
            batch.BatchCommands.Add(command);
        }

        await using var answers = await batch.ExecuteReaderAsync(ct);
        foreach (var (change, _, reason) in suspects)
        {
            if (await answers.ReadAsync(ct) && answers.GetBoolean(0))
            {
                offenders.Add(new Conflict(change, reason));
            }

            await answers.NextResultAsync(ct);
        }

        return offenders;
    }

    /// <summary>Spielt eine Zeile ein; lehnt die Datenbank sie ab, bleibt alles wie vorher und die Antwort nennt den Grund.</summary>
    private static async Task<(string Reason, bool LastOwner, bool Duplicate)?> TryApplyAsync(NpgsqlConnection connection, NpgsqlTransaction tx,
        Dictionary<string, TableInfo> tables, Change change, Guid tenant, CancellationToken ct)
    {
        var info = await TableAsync(connection, tx, tables, change.Schema, change.Table, ct);
        if (info is null)
        {
            return null;
        }

        var insertOnly = InsertOnly.Contains(change.Name);
        string sql;
        if (change.Row is null)
        {
            if (insertOnly)
            {
                return null;
            }

            sql = $"DELETE FROM {info.Name} t USING jsonb_populate_record(NULL::{info.Name}, @row) k WHERE {info.KeyMatch}";
        }
        else
        {
            var update = insertOnly || info.Updatable.Length == 0
                ? "DO NOTHING"
                : $"DO UPDATE SET ({string.Join(", ", info.Updatable)}) = ROW({string.Join(", ", info.Updatable.Select(c => "EXCLUDED." + c))})";
            sql = $"""
                INSERT INTO {info.Name} ({string.Join(", ", info.Columns)}) OVERRIDING SYSTEM VALUE
                SELECT {string.Join(", ", info.Columns)} FROM jsonb_populate_record(NULL::{info.Name}, @row)
                ON CONFLICT ({string.Join(", ", info.Key)}) {update}
                """;
        }

        var hadOwner = TouchesAccess(change) && await HasActiveOwnerAsync(connection, tenant, ct);
        try
        {
            // In einem Umlauf: Der Weg zur zentralen Seite ist lang.
            await using var batch = new NpgsqlBatch(connection, tx);
            batch.BatchCommands.Add(new NpgsqlBatchCommand("SAVEPOINT sync_row"));
            var apply = new NpgsqlBatchCommand(sql);
            apply.Parameters.Add(new NpgsqlParameter("row", NpgsqlDbType.Jsonb) { Value = change.Row ?? change.Key });
            batch.BatchCommands.Add(apply);
            if (!hadOwner)
            {
                batch.BatchCommands.Add(new NpgsqlBatchCommand("RELEASE SAVEPOINT sync_row"));
            }

            await batch.ExecuteNonQueryAsync(ct);
            if (hadOwner)
            {
                if (!await HasActiveOwnerAsync(connection, tenant, ct))
                {
                    await Execute(connection, "ROLLBACK TO SAVEPOINT sync_row", ct);
                    return (StaffEndpoints.LastOwner, true, false);
                }

                await Execute(connection, "RELEASE SAVEPOINT sync_row", ct);
            }

            return null;
        }
        catch (PostgresException ex) when (ex.SqlState is PostgresErrorCodes.ForeignKeyViolation or PostgresErrorCodes.UniqueViolation)
        {
            await Execute(connection, "ROLLBACK TO SAVEPOINT sync_row", ct);
            return (ex.SqlState == PostgresErrorCodes.ForeignKeyViolation
                ? "Wird noch verwendet und bleibt deshalb bestehen."
                : DuplicateReason(change.Name, ex.ConstraintName), false, ex.SqlState == PostgresErrorCodes.UniqueViolation);
        }
    }

    /// <summary>Kasse und Erlöskonto heilen nicht von selbst; den Weg dazu nennt <see cref="Advice"/>.</summary>
    private static string DuplicateReason(string table, string? constraint) => table switch
    {
        "aispa.CashRegisters" => "Diese Kassen-ID ist an zwei Stellen vergeben.",
        "aispa.RevenueAccounts" => "Dieses Erlöskonto ist an zwei Stellen angelegt.",
        _ => $"schon vorhanden ({constraint}).",
    };

    /// <summary>Zugänge und Konten; mit einem Konto verschwindet auch sein Zugang.</summary>
    private static bool TouchesAccess(Change change) => change.Name is "aispa.StaffAccess" or "aispa.AspNetUsers";

    /// <summary>Die Regel des Betriebs (<see cref="StaffEndpoints.HasOtherOwnerAsync"/>), dazu unbefristet: Inhaber-Zugänge sind es immer.</summary>
    private static async Task<bool> HasActiveOwnerAsync(NpgsqlConnection connection, Guid tenant, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("""
            SELECT EXISTS (SELECT 1 FROM aispa."StaffAccess" WHERE "TenantId" = @tenant AND "Role" = 'Owner' AND "IsActive"
                                                              AND "ExpiresAt" IS NULL)
            """, connection);
        command.Parameters.AddWithValue("tenant", tenant);
        return (bool)(await command.ExecuteScalarAsync(ct))!;
    }

    private sealed record TableInfo(string Name, string[] Key, string[] Columns, string[] Updatable)
    {
        public string KeyMatch => string.Join(" AND ", Key.Select(c => $"t.{c} = k.{c}"));
    }

    private static async Task<TableInfo?> TableAsync(NpgsqlConnection connection, NpgsqlTransaction tx, Dictionary<string, TableInfo> cache,
        string schema, string table, CancellationToken ct)
    {
        var name = $"{schema}.{table}";
        if (cache.TryGetValue(name, out var cached))
        {
            return cached;
        }

        await using var command = new NpgsqlCommand("""
            SELECT a.attname,
                   EXISTS (SELECT 1 FROM pg_index i WHERE i.indrelid = c.oid AND i.indisprimary AND a.attnum = ANY (i.indkey::int2[]))
              FROM pg_class c
              JOIN pg_namespace ns ON ns.oid = c.relnamespace
              JOIN pg_attribute a ON a.attrelid = c.oid
             WHERE ns.nspname = @schema AND c.relname = @table AND a.attnum > 0 AND NOT a.attisdropped AND a.attgenerated = ''
             ORDER BY a.attnum
            """, connection, tx);
        command.Parameters.AddWithValue("schema", schema);
        command.Parameters.AddWithValue("table", table);
        var columns = new List<(string Name, bool Key)>();
        await using (var reader = await command.ExecuteReaderAsync(ct))
        {
            while (await reader.ReadAsync(ct))
            {
                columns.Add((Quote(reader.GetString(0)), reader.GetBoolean(1)));
            }
        }

        // Tabelle gibt es auf dieser Seite (noch) nicht, z. B. bei unterschiedlichem Migrationsstand: überspringen.
        if (columns.Count == 0 || !columns.Any(c => c.Key))
        {
            return null;
        }

        var info = new TableInfo($"{Quote(schema)}.{Quote(table)}", [.. columns.Where(c => c.Key).Select(c => c.Name)],
            [.. columns.Select(c => c.Name)], [.. columns.Where(c => !c.Key).Select(c => c.Name)]);
        cache[name] = info;
        return info;
    }

    private static string Quote(string identifier) => "\"" + identifier.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";

    private static async Task Execute(NpgsqlConnection connection, string sql, CancellationToken ct,
        params (string Name, object Value, NpgsqlDbType Type)[] parameters)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value, type) in parameters)
        {
            command.Parameters.Add(new NpgsqlParameter(name, type) { Value = value });
        }

        await command.ExecuteNonQueryAsync(ct);
    }
}
