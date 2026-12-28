using System.Text.Json;
using Npgsql;
using NpgsqlTypes;

namespace AispaStudio.Api.Sync;

/// <summary>
/// Nachholen abgelehnter Zeilen aus <c>sync.conflicts</c>. Jeder Lauf versucht die offenen erneut in ihrer Richtung, mit dem heutigen
/// Stand der Quellseite und zusammen mit den übrigen Änderungen. Überschrieben wird dabei nur, was auf der Gegenseite noch so ist wie
/// bei der Ablehnung: Hat sie die Zeile seither geändert, ist ihr Stand neuer, er geht den gewöhnlichen Weg zur Quelle, und der alte
/// Konflikt fasst sie nicht an. In einen Termin, den die Gegenseite schon hat, wird keine abgelehnte Belegung nachgetragen. Von Hand Erledigtes und
/// die letzte Inhaberin werden nicht nachgeholt.
/// </summary>
public sealed partial class SyncRunner
{
    private const string Push = "push";
    private const string Pull = "pull";
    private const string PushRefused = "Zentral abgelehnt";
    private const string PullRefused = "Hier abgelehnt";

    /// <summary>So viele abgelehnte Zeilen versucht ein Lauf je Richtung; die am längsten nicht versuchten zuerst.</summary>
    private const int RetryLimit = 50;

    private sealed record OpenConflict(long Id, bool Retry, bool Deleted, string? Seen, DateTime? Tried);

    private sealed class OpenConflicts : Dictionary<(string Direction, (string Schema, string Table, string Key) Row), OpenConflict>;

    /// <summary>
    /// Ergebnis eines Einspielens: Abgelehntes, alles Versuchte, erledigte Einträge und Belegungen, die nicht geschrieben werden, weil es ihren Termin schon gibt.
    /// </summary>
    private sealed record Applied(List<Conflict> Refused, List<Change> Tried, List<long> Done, List<Change> Waiting);

    private sealed record RowState(string Version, bool Same);

    private const string Bookings = "aispa.ResourceBookings";
    private const string MissingParent = "Ein Eintrag, zu dem die Zeile gehört, fehlt oder wurde abgelehnt.";

    /// <summary>Welche Spalte auf die Zeile zeigt, zu der eine andere gehört.</summary>
    private static readonly (string Name, string Column, string Parent)[] Parents =
    [
        (Bookings, "AppointmentId", "Appointments"), (Bookings, "AreaVisitId", "AreaVisits"),
        ("aispa.RosterDayEntries", "RosterDayId", "RosterDays"),
    ];

    /// <summary>Ob ein Termin oder Bereichsbesuch abgesagt ist.</summary>
    private static readonly Dictionary<string, string> Cancelled = new()
    {
        ["aispa.Appointments"] = """(t."Status" = 'Cancelled')::text""",
        ["aispa.AreaVisits"] = """t."IsCancelled"::text""",
    };

    private static (string Schema, string Table, string Key) KeyOf(Change change) => (change.Schema, change.Table, change.Key);

    /// <summary>Der Termin oder Bereichsbesuch einer Belegung, der Diensttag eines Eintrags.</summary>
    private static (string Schema, string Table, string Key)? ParentOf(Change change)
    {
        if (change.Row is null)
        {
            return null;
        }

        foreach (var (_, column, table) in Parents.Where(p => p.Name == change.Name))
        {
            using var row = JsonDocument.Parse(change.Row);
            if (row.RootElement.TryGetProperty(column, out var id) && id.ValueKind == JsonValueKind.String)
            {
                return ("aispa", table, $$"""{"Id": "{{id.GetString()}}"}""");
            }
        }

        return null;
    }

    /// <summary>Was zusammen ausgewählt wird: eine Zeile und alle, die zu ihr gehören.</summary>
    private static (string Schema, string Table, string Key) GroupOf(Change change) => ParentOf(change) ?? KeyOf(change);

    /// <summary>
    /// Was die Rezeption bei einer abgelehnten Belegung, einer doppelten Kasse oder einem doppelten Konto tun kann. Fehlt drüben der ganze
    /// Termin, kommt er von selbst nach.
    /// </summary>
    private static string Advice(Conflict conflict, string direction) => conflict.Duplicate ? DuplicateAdvice(conflict.Change.Name, direction)
        : conflict.Change.Name != Bookings || conflict.Reason == MissingParent || ParentOf(conflict.Change) is not { } parent ? string.Empty
        : (parent.Table, direction) switch
        {
            ("Appointments", Push) => " Den Termin klären und mit „Zeiten dieses Termins ändern …“ neu speichern.",
            ("Appointments", _) => " Den Termin klären. Wo er gebucht wurde, mit „Zeiten dieses Termins ändern …“ neu speichern.",
            (_, Push) => " Den Eintritt klären: stornieren und neu buchen.",
            _ => " Den Eintritt klären. Wo er gebucht wurde, stornieren und neu buchen.",
        };

    /// <summary>Abgelehnt ist je Richtung eine andere Zeile: beim Senden die eigene, beim Holen die gültige der anderen Stelle.</summary>
    private static string DuplicateAdvice(string table, string direction) => (table, direction) switch
    {
        ("aispa.CashRegisters", Push) => " Belege der Kassa von hier bleiben nur auf diesem PC. "
            + "Hier eine neue Kassa anlegen und mit ihr weiter kassieren.",
        ("aispa.CashRegisters", _) => " Die Kassa der anderen Stelle und ihre Belege fehlen deshalb auf diesem PC.",
        ("aispa.RevenueAccounts", Push) => " Belege mit dem Konto von hier bleiben nur auf diesem PC. Hier ein Konto mit eigener Nummer anlegen, "
            + "Behandlungen darauf umstellen und Artikel mit dem neuen Konto neu anlegen.",
        ("aispa.RevenueAccounts", _) => " Das Konto der anderen Stelle und Belege damit fehlen deshalb auf diesem PC.",
        _ => string.Empty,
    };

    private static string AlreadyThere(Change change, string direction)
    {
        var (side, where) = direction == Push ? (PushRefused, "dort") : (PullRefused, "hier");
        var owner = ParentOf(change)!.Value.Table == "Appointments" ? "Der Termin" : "Der Eintritt";
        return $"{side}: {owner} steht {where} schon.{Advice(new Conflict(change, string.Empty), direction)}";
    }

    private static List<Change> KeysOf(OpenConflicts open, string direction) =>
        [.. open.Where(o => o.Value.Retry && o.Key.Direction == direction)
            .Select(o => new Change(o.Key.Row.Schema, o.Key.Row.Table, o.Key.Row.Key, null))];

    private static async Task<OpenConflicts> OpenConflictsAsync(NpgsqlConnection local, Guid tenant, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("""
            SELECT id, direction, table_schema, table_name, row_key::text, retry, deleted, seen, tried_at FROM sync.conflicts
             WHERE direction IS NOT NULL AND resolved_at IS NULL AND tenant_id = @tenant
            """, local);
        command.Parameters.AddWithValue("tenant", tenant);
        await using var reader = await command.ExecuteReaderAsync(ct);
        var open = new OpenConflicts();
        while (await reader.ReadAsync(ct))
        {
            open[(reader.GetString(1), (reader.GetString(2), reader.GetString(3), reader.GetString(4)))] =
                new OpenConflict(reader.GetInt64(0), reader.GetBoolean(5), reader.GetBoolean(6), reader.IsDBNull(7) ? null : reader.GetString(7),
                    reader.IsDBNull(8) ? null : reader.GetDateTime(8));
        }

        return open;
    }

    /// <summary>Zeilen, die der ganze Bestand nicht noch einmal bringen darf, jeweils in genau diesem Stand der zentralen Seite.</summary>
    private static async Task<HashSet<((string, string, string), string)>> KeptAsync(NpgsqlConnection local, Guid tenant, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("""
            SELECT table_schema, table_name, row_key::text, CASE direction WHEN 'push' THEN seen ELSE source END FROM sync.conflicts
             WHERE tenant_id = @tenant AND (direction = 'push' AND resolved_at IS NULL OR direction = 'pull' AND resolved_at IS NOT NULL)
            """, local);
        command.Parameters.AddWithValue("tenant", tenant);
        await using var reader = await command.ExecuteReaderAsync(ct);
        var kept = new HashSet<((string, string, string), string)>();
        while (await reader.ReadAsync(ct))
        {
            if (!reader.IsDBNull(3))
            {
                kept.Add(((reader.GetString(0), reader.GetString(1), reader.GetString(2)), reader.GetString(3)));
            }
        }

        return kept;
    }

    /// <summary>
    /// Was von den früher abgelehnten Zeilen jetzt eingespielt wird. Die Zeilen bleiben dabei bis zum Ende der Transaktion gesperrt,
    /// damit niemand zwischen Vergleich und Schreiben etwas ändert. <c>Done</c> sind Konflikte, für die nichts mehr zu tun ist: Die Quelle
    /// hat die Zeile nicht mehr, oder die Gegenseite hat schon denselben Stand (bei Nur-Einfügen-Tabellen: hat die Zeile).
    /// </summary>
    private static async Task<(List<Change> Retries, List<long> Done)> SelectRetriesAsync(NpgsqlConnection target,
        NpgsqlTransaction tx, Dictionary<string, TableInfo> tables, List<Change> changes, List<Change> again, OpenConflicts open,
        string direction, CancellationToken ct)
    {
        // Hat sich die Quelle ohnehin geändert, gilt für die Zeile der gewöhnliche Weg.
        var fresh = changes.Select(KeyOf).ToHashSet();
        var candidates = again.DistinctBy(KeyOf)
            .Where(row => !fresh.Contains(KeyOf(row)) && open.TryGetValue((direction, KeyOf(row)), out var entry) && entry.Retry)
            .Select(row => (Row: row, Entry: open[(direction, KeyOf(row))]))
            .ToList();
        var rows = await StatesAsync(target, tx, tables, candidates.Select(c => c.Row), "FOR UPDATE OF t", ct);

        var done = new List<long>();
        var due = new List<(Change Row, OpenConflict Entry)>();
        foreach (var (row, entry) in candidates)
        {
            var there = rows.GetValueOrDefault(KeyOf(row));
            if ((row.Row is null && (!entry.Deleted || there is null))
                || (row.Row is not null && there is not null && (there.Same || InsertOnly.Contains(row.Name))))
            {
                done.Add(entry.Id);
            }
            else if (there?.Version == entry.Seen)
            {
                due.Add((row, entry));
            }
        }

        var ordered = due.OrderBy(d => d.Entry.Tried ?? DateTime.MinValue).ThenBy(d => d.Entry.Id).Select(d => d.Row).ToList();
        var retries = ordered.Take(RetryLimit).ToList();
        var groups = changes.Concat(retries).Select(GroupOf).ToHashSet();
        retries.AddRange(ordered.Skip(RetryLimit).Where(row => groups.Contains(GroupOf(row))));
        return (retries, done);
    }

    /// <summary>Entfernt Belegungen, deren Termin auch auf dieser Seite abgesagt ist, und gibt sie zurück.</summary>
    private static async Task<List<Change>> RemoveCancelledAsync(NpgsqlConnection source, List<Change> bookings, string origin,
        CancellationToken ct)
    {
        var removed = new List<Change>();
        if (bookings.Count == 0)
        {
            return removed;
        }

        await using var tx = await source.BeginTransactionAsync(ct);
        await Execute(source, $"SELECT set_config('{ChangeLog.OriginSetting}', @origin, true)", ct,
            ("origin", origin, NpgsqlDbType.Text));
        await using (var command = new NpgsqlCommand("""
            DELETE FROM aispa."ResourceBookings" b
             WHERE b."Id" IN (SELECT (k::jsonb ->> 'Id')::uuid FROM unnest(@keys) k)
               AND (EXISTS (SELECT 1 FROM aispa."Appointments" a WHERE a."Id" = b."AppointmentId" AND a."Status" = 'Cancelled')
                 OR EXISTS (SELECT 1 FROM aispa."AreaVisits" v WHERE v."Id" = b."AreaVisitId" AND v."IsCancelled"))
            RETURNING jsonb_build_object('Id', b."Id")::text
            """, source, tx))
        {
            command.Parameters.AddWithValue("keys", bookings.Select(c => c.Key).ToArray());
            await using var reader = await command.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                var key = reader.GetString(0);
                removed.Add(bookings.First(c => c.Key == key));
            }
        }

        await tx.CommitAsync(ct);
        return removed;
    }

    /// <summary>
    /// Version jeder vorhandenen Zeile (als Termin einer Belegung: ob abgesagt, <see cref="Cancelled"/>) und ob sie der mitgegebenen gleicht,
    /// je Tabelle in einer Abfrage.
    /// </summary>
    private static async Task<Dictionary<(string, string, string), RowState>> StatesAsync(NpgsqlConnection connection, NpgsqlTransaction tx,
        Dictionary<string, TableInfo> tables, IEnumerable<Change> changes, string locking, CancellationToken ct, bool asOwner = false)
    {
        var states = new Dictionary<(string, string, string), RowState>();
        foreach (var group in changes.GroupBy(c => (c.Schema, c.Table)))
        {
            var (schema, table) = group.Key;
            var info = await TableAsync(connection, tx, tables, schema, table, ct);
            if (info is null)
            {
                continue;
            }

            var version = asOwner ? Cancelled[$"{schema}.{table}"] : "t.xmin::text";
            await using var command = new NpgsqlCommand($"""
                SELECT q.key, {version}, q.data IS NOT NULL AND to_jsonb(t) = to_jsonb(jsonb_populate_record(NULL::{info.Name}, q.data::jsonb))
                  FROM unnest(@keys, @rows) AS q(key, data)
                 CROSS JOIN LATERAL jsonb_populate_record(NULL::{info.Name}, q.key::jsonb) k
                  JOIN {info.Name} t ON {info.KeyMatch}
                 ORDER BY q.key
                 {locking}
                """, connection, tx);
            command.Parameters.AddWithValue("keys", group.Select(c => c.Key).ToArray());
            command.Parameters.Add(new NpgsqlParameter("rows", NpgsqlDbType.Array | NpgsqlDbType.Text) { Value = group.Select(c => c.Row).ToArray() });
            await using var reader = await command.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                states[(schema, table, reader.GetString(0))] = new RowState(reader.GetString(1), reader.GetBoolean(2));
            }
        }

        return states;
    }

    /// <summary>Wie die Zeile auf der Gegenseite jetzt steht; daran erkennt das Nachholen später einen neueren Stand.</summary>
    private static async Task<List<Conflict>> WithStatesAsync(NpgsqlConnection target, NpgsqlTransaction tx,
        Dictionary<string, TableInfo> tables, List<Conflict> refused, CancellationToken ct)
    {
        var rows = await StatesAsync(target, tx, tables, refused.Select(c => c.Change), "", ct);
        return [.. refused.Select(c => c with { Seen = rows.GetValueOrDefault(KeyOf(c.Change))?.Version })];
    }

    /// <summary>
    /// Schließt, was angekommen oder hinfällig ist, und vermerkt jede Ablehnung an genau einem offenen Eintrag. Mit
    /// <paramref name="pushed"/> rückt in derselben Transaktion der Sendestand weiter. Gibt die Zahl der neuen Einträge zurück.
    /// </summary>
    private static async Task<int> RecordAsync(NpgsqlConnection local, Guid tenant, string direction, Applied applied, OpenConflicts open,
        CancellationToken ct, string? pushed = null)
    {
        var done = applied.Done.ToList();
        var rejected = applied.Refused.Select(c => KeyOf(c.Change)).ToHashSet();
        foreach (var key in applied.Tried.Select(KeyOf).Where(k => !rejected.Contains(k)))
        {
            if (open.TryGetValue((direction, key), out var arrived))
            {
                done.Add(arrived.Id);
            }
        }

        var added = 0;
        await using var write = await local.BeginTransactionAsync(ct);
        foreach (var id in done)
        {
            await Execute(local, "UPDATE sync.conflicts SET resolved_at = now() WHERE id = @id AND resolved_at IS NULL", ct,
                ("id", id, NpgsqlDbType.Bigint));
        }

        // Auch was nicht geschrieben wird, war an der Reihe; sonst nähme es den anderen jedes Mal den Platz. Nennt sein Grund noch den
        // fehlenden Termin (der kam nach, der Lauf brach vor dem Vermerk ab), stimmt das nicht mehr.
        foreach (var change in applied.Waiting)
        {
            await Execute(local, """
                UPDATE sync.conflicts SET tried_at = now(), reason = CASE WHEN reason LIKE '%' || @missing THEN @there ELSE reason END
                 WHERE id = @id
                """, ct, ("id", open[(direction, KeyOf(change))].Id, NpgsqlDbType.Bigint), ("missing", MissingParent, NpgsqlDbType.Text),
                ("there", AlreadyThere(change, direction), NpgsqlDbType.Text));
        }

        foreach (var conflict in applied.Refused)
        {
            var change = conflict.Change;
            (string, object, NpgsqlDbType)[] values =
            [
                ("reason", conflict.Reason, NpgsqlDbType.Text),
                // Den Dienst je Person und Tag gibt es nur einmal: Lehnt die zentrale Seite den von hier ab, gilt ihrer; der alte käme
                // sonst wieder, sobald dort jemand den Tag zurücksetzt.
                ("retry", !conflict.LastOwner && !(conflict.Duplicate && direction == Push && change.Name == "aispa.RosterDays"), NpgsqlDbType.Boolean),
                ("deleted", change.Row is null, NpgsqlDbType.Boolean), ("seen", (object?)conflict.Seen ?? DBNull.Value, NpgsqlDbType.Text),
                ("source", (object?)change.Version ?? DBNull.Value, NpgsqlDbType.Text),
            ];
            if (open.TryGetValue((direction, KeyOf(change)), out var known))
            {
                await Execute(local, """
                    UPDATE sync.conflicts
                       SET reason = @reason, retry = @retry, deleted = @deleted, seen = @seen, source = @source, tried_at = now()
                     WHERE id = @id AND resolved_at IS NULL
                    """, ct, [.. values, ("id", known.Id, NpgsqlDbType.Bigint)]);
                continue;
            }

            added++;
            await Execute(local, """
                INSERT INTO sync.conflicts (table_schema, table_name, row_key, tenant_id, direction, reason, retry, deleted, seen, source, tried_at)
                VALUES (@schema, @table, @key, @tenant, @direction, @reason, @retry, @deleted, @seen, @source, now())
                """, ct, [.. values, ("schema", change.Schema, NpgsqlDbType.Text), ("table", change.Table, NpgsqlDbType.Text),
                    ("key", change.Key, NpgsqlDbType.Jsonb), ("tenant", tenant, NpgsqlDbType.Uuid), ("direction", direction, NpgsqlDbType.Text)]);
        }

        if (pushed is not null)
        {
            await Execute(local, "UPDATE sync.peers SET pushed_below = @upper WHERE peer = @peer", ct,
                ("upper", pushed, NpgsqlDbType.Unknown), ("peer", Peer, NpgsqlDbType.Text));
        }

        await write.CommitAsync(ct);
        return added;
    }
}
