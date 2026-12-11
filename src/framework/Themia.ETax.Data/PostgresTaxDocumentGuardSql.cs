using System.Globalization;
using System.Text;

namespace Themia.ETax.Data;

/// <summary>
/// The PostgreSQL statements behind <see cref="TaxDocumentGuards"/>. Every statement is safe to run again on a database that already has the
/// objects (create-or-replace, drop-if-exists-then-create, create-if-not-exists, existence-checked constraint), so a migration that adopts an
/// existing schema, or runs twice, ends in the same state.
/// </summary>
internal static class PostgresTaxDocumentGuardSql
{
    private const string Delimiter = "$themia$";
    private const string ErrorCode = "integrity_constraint_violation";

    internal const string PurgeSetting = "themia.etax.retention_purge_before";
    internal const string AuditTable = "themia_etax_retention_purges";

    // Without it the caller's search_path decides what an unqualified name such as make_interval means, and the floor with it.
    private const string PinnedSearchPath = " SET search_path = pg_catalog, pg_temp";

    /// <summary>The trigger functions and triggers: immutable columns, no delete, no truncate, Cancelled is final, the replacement is write-once, Sent only leaves for a replacement.</summary>
    public static IReadOnlyList<string> Immutability(TaxDocumentTableMap map) => Guard(map, purgeFloorYears: null);

    /// <summary>The audit table and its append-only triggers, then the guard that lets the retention purge delete what is old enough.</summary>
    public static IReadOnlyList<string> RetentionPurge(TaxDocumentTableMap map, int minimumRetentionYears)
    {
        // A purge key an UPDATE can rewrite would let a young row be re-dated past the floor, or regrouped, and then deleted.
        foreach (var column in new[] { map.IssueDateColumn, map.SourceEventIdColumn })
        {
            if (!map.ImmutableColumns.Contains(column, StringComparer.Ordinal))
                throw new ArgumentException($"The retention purge needs '{column}' in ImmutableColumns.", nameof(map));
        }

        return [RetentionPurgeAudit(map), .. Guard(map, minimumRetentionYears)];
    }

    private static IReadOnlyList<string> Guard(TaxDocumentTableMap map, int? purgeFloorYears)
    {
        var table = map.QualifiedTable;
        var guardFn = map.QualifiedName(map.GuardFunctionName);
        var truncateFn = map.QualifiedName(map.TruncateFunctionName);
        var guardTrigger = TaxDocumentTableMap.Quote(map.GuardTriggerName);
        var truncateTrigger = TaxDocumentTableMap.Quote(map.TruncateTriggerName);
        var sent = TaxDocumentTableMap.Literal(map.SentStateValue, nameof(map.SentStateValue));
        var cancelled = TaxDocumentTableMap.Literal(map.CancelledStateValue, nameof(map.CancelledStateValue));
        var state = TaxDocumentTableMap.Quote(map.StateColumn);
        var replacedBy = TaxDocumentTableMap.Quote(map.ReplacedByColumn);
        var snapshot = TaxDocumentTableMap.Quote(map.SnapshotJsonColumn);
        // The stored values are compared, not the column types' own equality: with the search path pinned, an extension type's "=" (ltree's, say)
        // cannot be found, and every UPDATE would fail.
        static string Differs(IEnumerable<string> columns)
        {
            string Row(string record) => $"ROW({string.Join(", ", columns.Select(c => $"{record}.{c}"))})::record";
            return $"{Row("NEW")} OPERATOR(pg_catalog.*<>) {Row("OLD")}";
        }

        // The messages carry no row data: they can reach logs and users.
        var guardBody = new StringBuilder()
            .AppendLine($"CREATE OR REPLACE FUNCTION {guardFn}() RETURNS trigger LANGUAGE plpgsql{PinnedSearchPath} AS {Delimiter}")
            .AppendLine("BEGIN")
            .AppendLine("  IF TG_OP = 'DELETE' THEN")
            .Append(purgeFloorYears is { } floor ? PurgeClause(map, floor, sent, cancelled) : string.Empty)
            .AppendLine($"    RAISE EXCEPTION 'Themia.ETax: issued tax documents cannot be deleted' USING ERRCODE = '{ErrorCode}';")
            .AppendLine("  END IF;")
            .Append(purgeFloorYears is null ? string.Empty : LegacyIssueDateClause(map))
            .AppendLine("  -- Guard on the OLD row: a row that had a snapshot stays guarded even if this UPDATE sets the snapshot to NULL.")
            .AppendLine($"  IF OLD.{snapshot} IS NULL THEN")
            .AppendLine("    RETURN NEW;   -- legacy row without a snapshot: untouched by Themia, may be updated")
            .AppendLine("  END IF;")
            .AppendLine($"  IF {Differs(map.ImmutableColumns.Select(TaxDocumentTableMap.Quote))} THEN")
            .AppendLine($"    RAISE EXCEPTION 'Themia.ETax: an issued tax document is immutable' USING ERRCODE = '{ErrorCode}';")
            .AppendLine("  END IF;")
            .AppendLine($"  IF OLD.{state} = {cancelled} AND NEW.{state} IS DISTINCT FROM OLD.{state} THEN")
            .AppendLine($"    RAISE EXCEPTION 'Themia.ETax: a cancelled tax document is final' USING ERRCODE = '{ErrorCode}';")
            .AppendLine("  END IF;")
            .AppendLine($"  IF OLD.{replacedBy} IS NOT NULL AND {Differs([replacedBy])} THEN")
            .AppendLine($"    RAISE EXCEPTION 'Themia.ETax: the replacement of a tax document cannot be changed' USING ERRCODE = '{ErrorCode}';")
            .AppendLine("  END IF;")
            .AppendLine($"  IF OLD.{state} = {sent} AND NEW.{state} IS DISTINCT FROM OLD.{state}")
            .AppendLine($"     AND NOT (NEW.{state} = {cancelled} AND NEW.{replacedBy} IS NOT NULL) THEN")
            .AppendLine($"    RAISE EXCEPTION 'Themia.ETax: a sent tax document can only be cancelled by a replacement' USING ERRCODE = '{ErrorCode}';")
            .AppendLine("  END IF;")
            .AppendLine("  RETURN NEW;")
            .AppendLine("END;")
            .Append(Delimiter)
            .ToString();

        var truncateBody = new StringBuilder()
            .AppendLine($"CREATE OR REPLACE FUNCTION {truncateFn}() RETURNS trigger LANGUAGE plpgsql{PinnedSearchPath} AS {Delimiter}")
            .AppendLine("BEGIN")
            .AppendLine($"  RAISE EXCEPTION 'Themia.ETax: issued tax documents cannot be truncated' USING ERRCODE = '{ErrorCode}';")
            .AppendLine("END;")
            .Append(Delimiter)
            .ToString();

        return
        [
            StateColumnCheck(map),
            guardBody,
            $"DROP TRIGGER IF EXISTS {guardTrigger} ON {table}",
            $"CREATE TRIGGER {guardTrigger} BEFORE UPDATE OR DELETE ON {table} FOR EACH ROW EXECUTE FUNCTION {guardFn}()",
            truncateBody,
            $"DROP TRIGGER IF EXISTS {truncateTrigger} ON {table}",
            $"CREATE TRIGGER {truncateTrigger} BEFORE TRUNCATE ON {table} FOR EACH STATEMENT EXECUTE FUNCTION {truncateFn}()",
        ];
    }

    // A legacy row is otherwise free to update, but once it can be purged its date is what the floor is measured on.
    private static string LegacyIssueDateClause(TaxDocumentTableMap map)
    {
        var issueDate = TaxDocumentTableMap.Quote(map.IssueDateColumn);
        return new StringBuilder()
            .AppendLine($"  IF OLD.{TaxDocumentTableMap.Quote(map.SnapshotJsonColumn)} IS NULL AND OLD.{issueDate} IS NOT NULL")
            .AppendLine($"     AND NEW.{issueDate} IS DISTINCT FROM OLD.{issueDate} THEN")
            .AppendLine($"    RAISE EXCEPTION 'Themia.ETax: the issue date of a tax document cannot be changed' USING ERRCODE = '{ErrorCode}';")
            .AppendLine("  END IF;")
            .ToString();
    }

    // Every condition is NULL-safe by refusing: a NULL cutoff, date, source event or state leaves the IF untaken and the row is not deleted.
    // The floor allows one day because the app's "today" (Bangkok) runs ahead of the database's UTC current_date for seven hours.
    private static string PurgeClause(TaxDocumentTableMap map, int floor, string sent, string cancelled)
    {
        var issueDate = TaxDocumentTableMap.Quote(map.IssueDateColumn);
        return new StringBuilder()
            .AppendLine("    DECLARE cutoff date;")
            .AppendLine("    BEGIN")
            .AppendLine("      BEGIN")
            .AppendLine($"        cutoff := NULLIF(current_setting('{PurgeSetting}', true), '')::date;")
            .AppendLine("      EXCEPTION WHEN data_exception THEN cutoff := NULL;")
            .AppendLine("      END;")
            .AppendLine("      IF cutoff < current_date")
            .AppendLine(CultureInfo.InvariantCulture, $"         AND cutoff <= ((current_date + 1) - make_interval(years => {floor}))::date")
            .AppendLine($"         AND OLD.{issueDate} < cutoff")
            .AppendLine($"         AND OLD.{TaxDocumentTableMap.Quote(map.SourceEventIdColumn)} IS NOT NULL")
            .AppendLine($"         AND (OLD.{TaxDocumentTableMap.Quote(map.SnapshotJsonColumn)} IS NULL OR OLD.{TaxDocumentTableMap.Quote(map.StateColumn)} IN ({sent}, {cancelled})) THEN")
            .AppendLine($"        EXECUTE format('INSERT INTO %I.{AuditTable} (table_name, row_id, seller_id, issue_date, cutoff) VALUES ($1, $2, $3, $4, $5)', TG_TABLE_SCHEMA)")
            .AppendLine($"          USING TG_TABLE_NAME::text, OLD.{TaxDocumentTableMap.Quote(map.IdColumn)}::text, OLD.{TaxDocumentTableMap.Quote(map.SellerIdColumn)}::text, OLD.{issueDate}::date, cutoff;")
            .AppendLine("        RETURN OLD;")
            .AppendLine("      END IF;")
            .AppendLine("    END;")
            .ToString();
    }

    // Created in the schema the guarded table really lives in (which, without a configured schema, only the catalog knows), so the trigger
    // can name it by TG_TABLE_SCHEMA whatever the caller's search_path is. Shared by every guarded table of that schema.
    private static string RetentionPurgeAudit(TaxDocumentTableMap map)
    {
        var table = TaxDocumentTableMap.Quote(map.Table);
        var regclass = (map.Schema is null ? table : TaxDocumentTableMap.Quote(map.Schema) + "." + table).Replace("'", "''", StringComparison.Ordinal);
        const string appendOnly = AuditTable + "_append_only";
        return $"""
            DO {Delimiter}
            DECLARE s name;
            BEGIN
              SELECT n.nspname INTO s FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace WHERE c.oid = to_regclass('{regclass}');
              EXECUTE format('CREATE TABLE IF NOT EXISTS %I.{AuditTable} (
                id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY, table_name text NOT NULL, row_id text NOT NULL, seller_id text NOT NULL,
                issue_date date NOT NULL, cutoff date NOT NULL, purged_at timestamptz NOT NULL DEFAULT now())', s);
              EXECUTE format('CREATE OR REPLACE FUNCTION %I.{appendOnly}() RETURNS trigger LANGUAGE plpgsql{PinnedSearchPath} AS $audit$
                BEGIN RAISE EXCEPTION ''Themia.ETax: the retention purge audit is append-only'' USING ERRCODE = ''{ErrorCode}''; END $audit$', s);
              EXECUTE format('DROP TRIGGER IF EXISTS trg_{appendOnly} ON %I.{AuditTable}', s);
              EXECUTE format('CREATE TRIGGER trg_{appendOnly} BEFORE UPDATE OR DELETE ON %I.{AuditTable} FOR EACH ROW EXECUTE FUNCTION %I.{appendOnly}()', s, s);
              EXECUTE format('DROP TRIGGER IF EXISTS trg_{appendOnly}_truncate ON %I.{AuditTable}', s);
              EXECUTE format('CREATE TRIGGER trg_{appendOnly}_truncate BEFORE TRUNCATE ON %I.{AuditTable} FOR EACH STATEMENT EXECUTE FUNCTION %I.{appendOnly}()', s, s);
            END
            {Delimiter}
            """;
    }

    /// <summary>
    /// Fails the migration, not the first UPDATE, when the state column cannot hold the configured state values: numbers need an integer column,
    /// strings need a text, character or native enum column. Without this a mismatch only shows up as a cast error on the first row that is updated.
    /// </summary>
    private static string StateColumnCheck(TaxDocumentTableMap map)
    {
        var table = TaxDocumentTableMap.Quote(map.Table);
        var regclass = (map.Schema is null ? table : TaxDocumentTableMap.Quote(map.Schema) + "." + table).Replace("'", "''", StringComparison.Ordinal);
        var fits = map.StateValuesAreNumeric
            ? "actual IN ('smallint', 'integer', 'bigint')"
            : "actual = 'text' OR actual LIKE 'character%' OR kind = 'e'";
        var expected = map.StateValuesAreNumeric ? "an integer column" : "a text, character or enum column";
        return new StringBuilder()
            .AppendLine($"DO {Delimiter}")
            .AppendLine("DECLARE actual text; kind \"char\";")
            .AppendLine("BEGIN")
            .AppendLine("  SELECT format_type(a.atttypid, a.atttypmod), t.typtype INTO actual, kind")
            .AppendLine("    FROM pg_attribute a JOIN pg_type t ON t.oid = a.atttypid")
            .AppendLine($"   WHERE a.attrelid = to_regclass('{regclass}') AND a.attname = '{map.StateColumn}' AND NOT a.attisdropped;")
            .AppendLine("  IF actual IS NULL THEN")
            .AppendLine($"    RAISE EXCEPTION 'Themia.ETax: state column {map.StateColumn} not found on {map.Table}';")
            .AppendLine("  END IF;")
            .AppendLine($"  IF NOT ({fits}) THEN")
            .AppendLine($"    RAISE EXCEPTION 'Themia.ETax: state column {map.StateColumn} is %, but the configured state values need {expected}', actual;")
            .AppendLine("  END IF;")
            .AppendLine("END")
            .Append(Delimiter)
            .ToString();
    }

    /// <summary>
    /// A composite foreign key (replaced-by, seller) to (id, seller) on the same table, so a replacement must belong to the replaced document's seller.
    /// DEFERRABLE INITIALLY DEFERRED because the replaced document is cancelled, pointing at its replacement, before the replacement is inserted.
    /// </summary>
    public static IReadOnlyList<string> SameSellerKey(TaxDocumentTableMap map)
    {
        var table = map.QualifiedTable;
        var id = TaxDocumentTableMap.Quote(map.IdColumn);
        var seller = TaxDocumentTableMap.Quote(map.SellerIdColumn);
        var replacedBy = TaxDocumentTableMap.Quote(map.ReplacedByColumn);
        var uniqueIndex = TaxDocumentTableMap.Quote(map.UniqueIndexName);
        var constraintName = map.ForeignKeyName;
        var tableRegclass = (map.Schema is null ? TaxDocumentTableMap.Quote(map.Table) : TaxDocumentTableMap.Quote(map.Schema) + "." + TaxDocumentTableMap.Quote(map.Table))
            .Replace("'", "''", StringComparison.Ordinal);

        var addForeignKey = new StringBuilder()
            .AppendLine($"DO {Delimiter}")
            .AppendLine("BEGIN")
            .AppendLine($"  IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = '{constraintName}' AND conrelid = to_regclass('{tableRegclass}')) THEN")
            .AppendLine($"    ALTER TABLE {table} ADD CONSTRAINT {TaxDocumentTableMap.Quote(constraintName)}")
            .AppendLine($"      FOREIGN KEY ({replacedBy}, {seller}) REFERENCES {table} ({id}, {seller}) DEFERRABLE INITIALLY DEFERRED;")
            .AppendLine("  END IF;")
            .AppendLine("END")
            .Append(Delimiter)
            .ToString();

        return
        [
            // The referenced columns must be unique together; the primary key on id alone does not satisfy a composite foreign key.
            $"CREATE UNIQUE INDEX IF NOT EXISTS {uniqueIndex} ON {table} ({id}, {seller})",
            addForeignKey,
        ];
    }
}
