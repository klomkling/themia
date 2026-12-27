using FluentMigrator;

namespace Themia.Modules.Scheduling.Migrations;

/// <summary>
/// Creates the Quartz AdoJobStore schema (the 11 <c>qrtz_*</c> tables) in a dedicated <c>quartz</c> schema,
/// for PostgreSQL. A faithful, schema-qualified port of Quartz.NET 3.18.1's canonical
/// <c>tables_postgres.sql</c> applied via <c>Execute.Sql</c>
/// so the cross-engine BLOB/bool/bigint types and composite PK/FK constraints match Quartz exactly.
/// Themia owns the <c>quartz</c> schema exclusively. FluentMigrator's VersionInfo normally provides
/// idempotency, but the EF→FM cutover path can present a database whose objects already exist with no
/// VersionInfo row (a pre-0.4.7 deployment), forcing a replay; the schema/table existence guards below
/// keep that replay safe instead of failing on a duplicate <c>CREATE SCHEMA</c>/<c>CREATE TABLE</c>.
/// </summary>
[Migration(202606130001, "Themia.Scheduling: create Quartz AdoJobStore (qrtz_*) schema")]
public sealed class QuartzAdoJobStoreMigration : Migration
{
    // Used by the fluent schema guards/creation in CreateSchemaAndTables. The verbatim Quartz DDL constant
    // carries this name literally (for byte-for-byte fidelity with Quartz's canonical SQL),
    // so changing it here must be mirrored in that SQL string — it is not a standalone knob.
    private const string SchemaName = "quartz";

    /// <inheritdoc />
    public override void Up()
    {
        // LOCKSTEP: this engine whitelist and the unsupported-provider guard below MUST cover the same set.
        // PostgreSQL only. Edit BOTH when adding an engine.
        IfDatabase("postgresql").Delegate(() => CreateSchemaAndTables(PostgresDdl, "qrtz_job_details"));

        IfDatabase(p => !p.StartsWith("Postgres", System.StringComparison.OrdinalIgnoreCase))
            .Delegate(() => throw new System.NotSupportedException(
                "Themia.Scheduling persistent Quartz supports only PostgreSQL. The active " +
                "database provider is not supported; add a migration branch for it."));
    }

    // Creates the quartz schema and its qrtz_* tables, each guarded so a VersionInfo-less replay (the EF→FM
    // cutover path) adopts existing objects instead of failing on a duplicate CREATE. <paramref name="rootTable"/>
    // is the root table of the qrtz_* graph (qrtz_job_details); if it exists the whole canonical DDL block has
    // already been applied. This guard is intentionally all-or-nothing (one root-table check gates the entire
    // block), unlike the sibling SchedulingSchemaMigration's per-object guards: the qrtz_* DDL is one atomic
    // Execute.Sql block, so a partial schema cannot arise from a failed replay (only from manual intervention)
    // and need not be repaired object-by-object.
    private void CreateSchemaAndTables(string ddl, string rootTable)
    {
        if (!Schema.Schema(SchemaName).Exists())
        {
            Create.Schema(SchemaName);
        }

        if (!Schema.Schema(SchemaName).Table(rootTable).Exists())
        {
            Execute.Sql(ddl);
        }
    }

    /// <inheritdoc />
    public override void Down()
    {
        // Tables carry FKs; dropping the schema with CASCADE (PG) is simplest.
        // Down() runs only on explicit rollback, never in the MigrateUp startup path.
        IfDatabase("postgresql").Delegate(() => Execute.Sql($"DROP SCHEMA IF EXISTS {SchemaName} CASCADE;"));
    }

    // --- Canonical Quartz 3.18.1 DDL, schema-qualified to `quartz`. Lowercase identifiers on PG ---
    private const string PostgresDdl = """
CREATE TABLE quartz.qrtz_job_details (
    sched_name TEXT NOT NULL,
    job_name TEXT NOT NULL,
    job_group TEXT NOT NULL,
    description TEXT NULL,
    job_class_name TEXT NOT NULL,
    is_durable BOOL NOT NULL,
    is_nonconcurrent BOOL NOT NULL,
    is_update_data BOOL NOT NULL,
    requests_recovery BOOL NOT NULL,
    job_data BYTEA NULL,
    PRIMARY KEY (sched_name, job_name, job_group)
);
CREATE TABLE quartz.qrtz_triggers (
    sched_name TEXT NOT NULL,
    trigger_name TEXT NOT NULL,
    trigger_group TEXT NOT NULL,
    job_name TEXT NOT NULL,
    job_group TEXT NOT NULL,
    description TEXT NULL,
    next_fire_time BIGINT NULL,
    prev_fire_time BIGINT NULL,
    priority INTEGER NULL,
    trigger_state TEXT NOT NULL,
    trigger_type TEXT NOT NULL,
    start_time BIGINT NOT NULL,
    end_time BIGINT NULL,
    calendar_name TEXT NULL,
    misfire_instr SMALLINT NULL,
    misfire_orig_fire_time BIGINT NULL,
    execution_group VARCHAR(200) NULL,
    job_data BYTEA NULL,
    PRIMARY KEY (sched_name, trigger_name, trigger_group),
    FOREIGN KEY (sched_name, job_name, job_group)
      REFERENCES quartz.qrtz_job_details (sched_name, job_name, job_group)
);
CREATE TABLE quartz.qrtz_simple_triggers (
    sched_name TEXT NOT NULL,
    trigger_name TEXT NOT NULL,
    trigger_group TEXT NOT NULL,
    repeat_count BIGINT NOT NULL,
    repeat_interval BIGINT NOT NULL,
    times_triggered BIGINT NOT NULL,
    PRIMARY KEY (sched_name, trigger_name, trigger_group),
    FOREIGN KEY (sched_name, trigger_name, trigger_group)
      REFERENCES quartz.qrtz_triggers (sched_name, trigger_name, trigger_group) ON DELETE CASCADE
);
CREATE TABLE quartz.qrtz_simprop_triggers (
    sched_name TEXT NOT NULL,
    trigger_name TEXT NOT NULL,
    trigger_group TEXT NOT NULL,
    str_prop_1 TEXT NULL,
    str_prop_2 TEXT NULL,
    str_prop_3 TEXT NULL,
    int_prop_1 INTEGER NULL,
    int_prop_2 INTEGER NULL,
    long_prop_1 BIGINT NULL,
    long_prop_2 BIGINT NULL,
    dec_prop_1 NUMERIC NULL,
    dec_prop_2 NUMERIC NULL,
    bool_prop_1 BOOL NULL,
    bool_prop_2 BOOL NULL,
    time_zone_id TEXT NULL,
    PRIMARY KEY (sched_name, trigger_name, trigger_group),
    FOREIGN KEY (sched_name, trigger_name, trigger_group)
      REFERENCES quartz.qrtz_triggers (sched_name, trigger_name, trigger_group) ON DELETE CASCADE
);
CREATE TABLE quartz.qrtz_cron_triggers (
    sched_name TEXT NOT NULL,
    trigger_name TEXT NOT NULL,
    trigger_group TEXT NOT NULL,
    cron_expression TEXT NOT NULL,
    time_zone_id TEXT,
    PRIMARY KEY (sched_name, trigger_name, trigger_group),
    FOREIGN KEY (sched_name, trigger_name, trigger_group)
      REFERENCES quartz.qrtz_triggers (sched_name, trigger_name, trigger_group) ON DELETE CASCADE
);
CREATE TABLE quartz.qrtz_blob_triggers (
    sched_name TEXT NOT NULL,
    trigger_name TEXT NOT NULL,
    trigger_group TEXT NOT NULL,
    blob_data BYTEA NULL,
    PRIMARY KEY (sched_name, trigger_name, trigger_group),
    FOREIGN KEY (sched_name, trigger_name, trigger_group)
      REFERENCES quartz.qrtz_triggers (sched_name, trigger_name, trigger_group) ON DELETE CASCADE
);
CREATE TABLE quartz.qrtz_calendars (
    sched_name TEXT NOT NULL,
    calendar_name TEXT NOT NULL,
    calendar BYTEA NOT NULL,
    PRIMARY KEY (sched_name, calendar_name)
);
CREATE TABLE quartz.qrtz_paused_trigger_grps (
    sched_name TEXT NOT NULL,
    trigger_group TEXT NOT NULL,
    PRIMARY KEY (sched_name, trigger_group)
);
CREATE TABLE quartz.qrtz_fired_triggers (
    sched_name TEXT NOT NULL,
    entry_id TEXT NOT NULL,
    trigger_name TEXT NOT NULL,
    trigger_group TEXT NOT NULL,
    instance_name TEXT NOT NULL,
    fired_time BIGINT NOT NULL,
    sched_time BIGINT NOT NULL,
    priority INTEGER NOT NULL,
    state TEXT NOT NULL,
    job_name TEXT NULL,
    job_group TEXT NULL,
    is_nonconcurrent BOOL NOT NULL,
    requests_recovery BOOL NULL,
    execution_group VARCHAR(200) NULL,
    PRIMARY KEY (sched_name, entry_id)
);
CREATE TABLE quartz.qrtz_scheduler_state (
    sched_name TEXT NOT NULL,
    instance_name TEXT NOT NULL,
    last_checkin_time BIGINT NOT NULL,
    checkin_interval BIGINT NOT NULL,
    PRIMARY KEY (sched_name, instance_name)
);
CREATE TABLE quartz.qrtz_locks (
    sched_name TEXT NOT NULL,
    lock_name TEXT NOT NULL,
    PRIMARY KEY (sched_name, lock_name)
);
CREATE INDEX idx_qrtz_j_req_recovery ON quartz.qrtz_job_details (requests_recovery);
CREATE INDEX idx_qrtz_t_next_fire_time ON quartz.qrtz_triggers (next_fire_time);
CREATE INDEX idx_qrtz_t_state ON quartz.qrtz_triggers (trigger_state);
CREATE INDEX idx_qrtz_t_nft_st ON quartz.qrtz_triggers (next_fire_time, trigger_state);
CREATE INDEX idx_qrtz_ft_trig_name ON quartz.qrtz_fired_triggers (trigger_name);
CREATE INDEX idx_qrtz_ft_trig_group ON quartz.qrtz_fired_triggers (trigger_group);
CREATE INDEX idx_qrtz_ft_trig_nm_gp ON quartz.qrtz_fired_triggers (sched_name, trigger_name, trigger_group);
CREATE INDEX idx_qrtz_ft_trig_inst_name ON quartz.qrtz_fired_triggers (instance_name);
CREATE INDEX idx_qrtz_ft_job_name ON quartz.qrtz_fired_triggers (job_name);
CREATE INDEX idx_qrtz_ft_job_group ON quartz.qrtz_fired_triggers (job_group);
CREATE INDEX idx_qrtz_ft_job_req_recovery ON quartz.qrtz_fired_triggers (requests_recovery);
""";
}
