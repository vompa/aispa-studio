using Microsoft.EntityFrameworkCore.Migrations;

namespace AispaStudio.Api.Data;

/// <summary>
/// Regeln der Datenbank, die Entity Framework nicht aus dem Modell erzeugt. Sie stehen neben der Migration <c>InitialCreate</c>, damit ein Neuerzeugen der Migration sie nicht
/// verliert; <c>DatabaseRulesTests</c> prüft, dass sie in einer neuen Datenbank da sind.
/// </summary>
internal static class DatabaseRules
{
    /// <summary>Zuletzt in <c>Up</c> aufrufen: Die Regeln hängen an Tabellen.</summary>
    public static void Create(MigrationBuilder migrationBuilder)
    {
        // Keine Doppelbuchung: Überschneiden dürfen sich Belegungen derselben Ressource nur auf verschiedenen Plätzen (Gruppen).
        migrationBuilder.Sql("""
            ALTER TABLE aispa."ResourceBookings"
            ADD CONSTRAINT "EX_ResourceBookings_NoOverlap"
            EXCLUDE USING gist ("ResourceId" WITH =, "Slot" WITH =, tstzrange("From", "Until") WITH &&)
            DEFERRABLE INITIALLY DEFERRED;
            """);

        // Prüfstand der Kassa (YearlyReceipts): bis zu welchem Beleg die Signaturkette geprüft ist. Er liegt außerhalb von „aispa“, damit der Abgleich ihn nicht überträgt.
        migrationBuilder.Sql("""
        CREATE SCHEMA IF NOT EXISTS aispa_maintenance;
        CREATE TABLE aispa_maintenance.fiscal_history_checkpoint (
            tenant_id uuid NOT NULL, register_id uuid NOT NULL REFERENCES aispa."CashRegisters"("Id") ON DELETE CASCADE,
            register_code text, through_nr bigint NOT NULL DEFAULT 0, fiscal_date date, turnover bigint NOT NULL DEFAULT 0,
            pending numeric[] NOT NULL DEFAULT ARRAY[]::numeric[], scheduled_year integer, scheduled_nr bigint, scheduled_counter bigint,
            PRIMARY KEY (tenant_id, register_id)
        );
        CREATE FUNCTION aispa_maintenance.invalidate_fiscal_prefix() RETURNS trigger LANGUAGE plpgsql AS $body$
        BEGIN
            -- Auch der erste Aufbau (noch ohne Prüfzeile) und rückwirkende Sync-Schreibvorgänge
            -- verwenden die Kassensperre. Bei Registerwechseln gilt dieselbe sortierte Reihenfolge.
            PERFORM 1 FROM aispa."CashRegisters" WHERE "Id" IN (OLD."RegisterId", NEW."RegisterId")
                ORDER BY "Id" FOR UPDATE;
            IF TG_OP <> 'INSERT' THEN
                UPDATE aispa_maintenance.fiscal_history_checkpoint SET through_nr = 0, scheduled_nr = NULL
                WHERE tenant_id = OLD."TenantId" AND register_id = OLD."RegisterId"
                  AND (through_nr >= OLD."Number" OR scheduled_nr >= OLD."Number");
            END IF;
            IF TG_OP <> 'DELETE' THEN
                UPDATE aispa_maintenance.fiscal_history_checkpoint SET through_nr = 0, scheduled_nr = NULL
                WHERE tenant_id = NEW."TenantId" AND register_id = NEW."RegisterId" AND through_nr >= NEW."Number";
            END IF;
            RETURN NULL;
        END $body$;
        CREATE TRIGGER fiscal_prefix_changed AFTER INSERT OR UPDATE OR DELETE ON aispa."Receipts"
            FOR EACH ROW EXECUTE FUNCTION aispa_maintenance.invalidate_fiscal_prefix();
        """);
    }

    /// <summary>Zuerst in <c>Down</c> aufrufen: Der Prüfstand verweist auf die Kassen.</summary>
    public static void Drop(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        DROP TRIGGER fiscal_prefix_changed ON aispa."Receipts";
        DROP SCHEMA aispa_maintenance CASCADE;
        ALTER TABLE aispa."ResourceBookings" DROP CONSTRAINT "EX_ResourceBookings_NoOverlap";
        """);
}
