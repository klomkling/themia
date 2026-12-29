using FluentMigrator;

namespace Themia.Modules.Scheduling.Migrations;

/// <summary>
/// Upgrades the <c>quartz.qrtz_*</c> AdoJobStore schema from Quartz.NET 3.18.1 (created by
/// <see cref="QuartzAdoJobStoreMigration"/>) to Quartz.NET 4.10.1.
/// </summary>
/// <remarks>
/// Faithful, schema-qualified, idempotent port of the 10 mandatory PostgreSQL upgrade scripts from
/// Quartz.NET 4.x in order:
/// <list type="number">
///   <item><c>4.0/schema_30_to_40_upgrade_postgres.sql</c></item>
///   <item><c>4.2/add_continuations_postgres.sql</c></item>
///   <item><c>4.3/add_fire_progress_postgres.sql</c></item>
///   <item><c>4.3/add_overlap_policy_postgres.sql</c></item>
///   <item><c>4.3/add_pause_reason_postgres.sql</c></item>
///   <item><c>4.6/add_scheduler_version_postgres.sql</c></item>
///   <item><c>4.6/add_fired_trigger_interrupt_postgres.sql</c></item>
///   <item><c>4.6/add_trigger_misfire_threshold_postgres.sql</c></item>
///   <item><c>4.7/add_trigger_fixed_delay_postgres.sql</c></item>
///   <item><c>4.9/add_fired_trigger_occurrence_postgres.sql</c></item>
/// </list>
/// All column additions are nullable (except <c>preferred_node_auto BOOL NOT NULL DEFAULT false</c>,
/// which is metadata-only in PostgreSQL 11+), so the migration is safe to run online and while
/// Quartz 3.x nodes are still draining. Every guard filters by <c>table_schema = 'quartz'</c> to avoid
/// colliding with any identically named tables in other schemas.
/// </remarks>
[Migration(202612290001, "Themia.Scheduling: upgrade Quartz AdoJobStore schema from 3.18.1 to 4.10.1")]
public sealed class Quartz4SchemaUpgradeMigration : Migration
{
    private const string SchemaName = "quartz";

    /// <inheritdoc />
    public override void Up()
    {
        // LOCKSTEP: matches QuartzAdoJobStoreMigration — PostgreSQL only.
        IfDatabase("postgresql").Delegate(() => Execute.Sql(PostgresUpgradeSql));

        IfDatabase(p => !p.StartsWith("Postgres", System.StringComparison.OrdinalIgnoreCase))
            .Delegate(() => throw new System.NotSupportedException(
                "Themia.Scheduling persistent Quartz supports only PostgreSQL. The active " +
                "database provider is not supported; add a migration branch for it."));
    }

    /// <inheritdoc />
    public override void Down()
    {
        // Deliberate no-op: all additions are additive and backward-compatible with Quartz 3.x nodes,
        // and dropping them would discard paused job-group state, retry policies, and continuations.
    }

    private const string PostgresUpgradeSql = $"""
-- 4.0: schema_30_to_40_upgrade_postgres.sql
DO $$
BEGIN
  IF NOT EXISTS (SELECT 1 FROM information_schema.columns
                 WHERE table_schema = '{SchemaName}' AND table_name = 'qrtz_triggers' AND column_name = 'misfire_orig_fire_time') THEN
    ALTER TABLE {SchemaName}.qrtz_triggers ADD COLUMN misfire_orig_fire_time bigint null;
  END IF;
END $$;

DO $$
BEGIN
  IF NOT EXISTS (SELECT 1 FROM information_schema.columns
                 WHERE table_schema = '{SchemaName}' AND table_name = 'qrtz_triggers' AND column_name = 'execution_group') THEN
    ALTER TABLE {SchemaName}.qrtz_triggers ADD COLUMN execution_group varchar(200) null;
  END IF;
END $$;

DO $$
BEGIN
  IF NOT EXISTS (SELECT 1 FROM information_schema.columns
                 WHERE table_schema = '{SchemaName}' AND table_name = 'qrtz_fired_triggers' AND column_name = 'execution_group') THEN
    ALTER TABLE {SchemaName}.qrtz_fired_triggers ADD COLUMN execution_group varchar(200) null;
  END IF;
END $$;

DO $$
BEGIN
  IF NOT EXISTS (SELECT 1 FROM information_schema.columns
                 WHERE table_schema = '{SchemaName}' AND table_name = 'qrtz_triggers' AND column_name = 'preferred_node') THEN
    ALTER TABLE {SchemaName}.qrtz_triggers ADD COLUMN preferred_node varchar(200) null;
  END IF;
END $$;

DO $$
BEGIN
  IF NOT EXISTS (SELECT 1 FROM information_schema.columns
                 WHERE table_schema = '{SchemaName}' AND table_name = 'qrtz_triggers' AND column_name = 'preferred_node_auto') THEN
    ALTER TABLE {SchemaName}.qrtz_triggers ADD COLUMN preferred_node_auto bool not null default false;
  END IF;
END $$;

DO $$
BEGIN
  IF NOT EXISTS (SELECT 1 FROM information_schema.columns
                 WHERE table_schema = '{SchemaName}' AND table_name = 'qrtz_triggers' AND column_name = 'retry_policy') THEN
    ALTER TABLE {SchemaName}.qrtz_triggers ADD COLUMN retry_policy varchar(250) null;
  END IF;
END $$;

DO $$
BEGIN
  IF NOT EXISTS (SELECT 1 FROM information_schema.columns
                 WHERE table_schema = '{SchemaName}' AND table_name = 'qrtz_triggers' AND column_name = 'retry_attempt') THEN
    ALTER TABLE {SchemaName}.qrtz_triggers ADD COLUMN retry_attempt integer null;
  END IF;
END $$;

CREATE TABLE IF NOT EXISTS {SchemaName}.qrtz_paused_job_grps (
  sched_name TEXT NOT NULL,
  job_group TEXT NOT NULL,
  PRIMARY KEY (sched_name, job_group)
);

-- 4.2: add_continuations_postgres.sql
DO $$
BEGIN
  IF NOT EXISTS (SELECT 1 FROM information_schema.columns
                 WHERE table_schema = '{SchemaName}' AND table_name = 'qrtz_triggers' AND column_name = 'continues_trigger_name') THEN
    ALTER TABLE {SchemaName}.qrtz_triggers ADD COLUMN continues_trigger_name text null;
  END IF;
END $$;

DO $$
BEGIN
  IF NOT EXISTS (SELECT 1 FROM information_schema.columns
                 WHERE table_schema = '{SchemaName}' AND table_name = 'qrtz_triggers' AND column_name = 'continues_trigger_group') THEN
    ALTER TABLE {SchemaName}.qrtz_triggers ADD COLUMN continues_trigger_group text null;
  END IF;
END $$;

DO $$
BEGIN
  IF NOT EXISTS (SELECT 1 FROM information_schema.columns
                 WHERE table_schema = '{SchemaName}' AND table_name = 'qrtz_triggers' AND column_name = 'continuation_condition') THEN
    ALTER TABLE {SchemaName}.qrtz_triggers ADD COLUMN continuation_condition integer null;
  END IF;
END $$;

-- 4.3: add_fire_progress_postgres.sql
DO $$
BEGIN
  IF NOT EXISTS (SELECT 1 FROM information_schema.columns
                 WHERE table_schema = '{SchemaName}' AND table_name = 'qrtz_fired_triggers' AND column_name = 'progress') THEN
    ALTER TABLE {SchemaName}.qrtz_fired_triggers ADD COLUMN progress integer null;
  END IF;
END $$;

DO $$
BEGIN
  IF NOT EXISTS (SELECT 1 FROM information_schema.columns
                 WHERE table_schema = '{SchemaName}' AND table_name = 'qrtz_fired_triggers' AND column_name = 'progress_message') THEN
    ALTER TABLE {SchemaName}.qrtz_fired_triggers ADD COLUMN progress_message varchar(250) null;
  END IF;
END $$;

-- 4.3: add_overlap_policy_postgres.sql
DO $$
BEGIN
  IF NOT EXISTS (SELECT 1 FROM information_schema.columns
                 WHERE table_schema = '{SchemaName}' AND table_name = 'qrtz_triggers' AND column_name = 'overlap_policy') THEN
    ALTER TABLE {SchemaName}.qrtz_triggers ADD COLUMN overlap_policy integer null;
  END IF;
END $$;

-- 4.3: add_pause_reason_postgres.sql
DO $$
BEGIN
  IF NOT EXISTS (SELECT 1 FROM information_schema.columns
                 WHERE table_schema = '{SchemaName}' AND table_name = 'qrtz_triggers' AND column_name = 'pause_reason') THEN
    ALTER TABLE {SchemaName}.qrtz_triggers ADD COLUMN pause_reason varchar(250) null;
  END IF;
END $$;

DO $$
BEGIN
  IF NOT EXISTS (SELECT 1 FROM information_schema.columns
                 WHERE table_schema = '{SchemaName}' AND table_name = 'qrtz_triggers' AND column_name = 'paused_by') THEN
    ALTER TABLE {SchemaName}.qrtz_triggers ADD COLUMN paused_by varchar(200) null;
  END IF;
END $$;

DO $$
BEGIN
  IF NOT EXISTS (SELECT 1 FROM information_schema.columns
                 WHERE table_schema = '{SchemaName}' AND table_name = 'qrtz_triggers' AND column_name = 'paused_at') THEN
    ALTER TABLE {SchemaName}.qrtz_triggers ADD COLUMN paused_at bigint null;
  END IF;
END $$;

DO $$
BEGIN
  IF NOT EXISTS (SELECT 1 FROM information_schema.columns
                 WHERE table_schema = '{SchemaName}' AND table_name = 'qrtz_paused_trigger_grps' AND column_name = 'pause_reason') THEN
    ALTER TABLE {SchemaName}.qrtz_paused_trigger_grps ADD COLUMN pause_reason varchar(250) null;
  END IF;
END $$;

DO $$
BEGIN
  IF NOT EXISTS (SELECT 1 FROM information_schema.columns
                 WHERE table_schema = '{SchemaName}' AND table_name = 'qrtz_paused_trigger_grps' AND column_name = 'paused_by') THEN
    ALTER TABLE {SchemaName}.qrtz_paused_trigger_grps ADD COLUMN paused_by varchar(200) null;
  END IF;
END $$;

DO $$
BEGIN
  IF NOT EXISTS (SELECT 1 FROM information_schema.columns
                 WHERE table_schema = '{SchemaName}' AND table_name = 'qrtz_paused_trigger_grps' AND column_name = 'paused_at') THEN
    ALTER TABLE {SchemaName}.qrtz_paused_trigger_grps ADD COLUMN paused_at bigint null;
  END IF;
END $$;

DO $$
BEGIN
  IF NOT EXISTS (SELECT 1 FROM information_schema.columns
                 WHERE table_schema = '{SchemaName}' AND table_name = 'qrtz_paused_job_grps' AND column_name = 'pause_reason') THEN
    ALTER TABLE {SchemaName}.qrtz_paused_job_grps ADD COLUMN pause_reason varchar(250) null;
  END IF;
END $$;

DO $$
BEGIN
  IF NOT EXISTS (SELECT 1 FROM information_schema.columns
                 WHERE table_schema = '{SchemaName}' AND table_name = 'qrtz_paused_job_grps' AND column_name = 'paused_by') THEN
    ALTER TABLE {SchemaName}.qrtz_paused_job_grps ADD COLUMN paused_by varchar(200) null;
  END IF;
END $$;

DO $$
BEGIN
  IF NOT EXISTS (SELECT 1 FROM information_schema.columns
                 WHERE table_schema = '{SchemaName}' AND table_name = 'qrtz_paused_job_grps' AND column_name = 'paused_at') THEN
    ALTER TABLE {SchemaName}.qrtz_paused_job_grps ADD COLUMN paused_at bigint null;
  END IF;
END $$;

-- 4.6: add_scheduler_version_postgres.sql
DO $$
BEGIN
  IF NOT EXISTS (SELECT 1 FROM information_schema.columns
                 WHERE table_schema = '{SchemaName}' AND table_name = 'qrtz_scheduler_state' AND column_name = 'quartz_version') THEN
    ALTER TABLE {SchemaName}.qrtz_scheduler_state ADD COLUMN quartz_version varchar(20) null;
  END IF;
END $$;

-- 4.6: add_fired_trigger_interrupt_postgres.sql
DO $$
BEGIN
  IF NOT EXISTS (SELECT 1 FROM information_schema.columns
                 WHERE table_schema = '{SchemaName}' AND table_name = 'qrtz_fired_triggers' AND column_name = 'interrupt_requested_time') THEN
    ALTER TABLE {SchemaName}.qrtz_fired_triggers ADD COLUMN interrupt_requested_time bigint null;
  END IF;
END $$;

-- 4.6: add_trigger_misfire_threshold_postgres.sql
DO $$
BEGIN
  IF NOT EXISTS (SELECT 1 FROM information_schema.columns
                 WHERE table_schema = '{SchemaName}' AND table_name = 'qrtz_triggers' AND column_name = 'misfire_threshold') THEN
    ALTER TABLE {SchemaName}.qrtz_triggers ADD COLUMN misfire_threshold bigint null;
  END IF;
END $$;

-- 4.7: add_trigger_fixed_delay_postgres.sql
DO $$
BEGIN
  IF NOT EXISTS (SELECT 1 FROM information_schema.columns
                 WHERE table_schema = '{SchemaName}' AND table_name = 'qrtz_triggers' AND column_name = 'fixed_delay') THEN
    ALTER TABLE {SchemaName}.qrtz_triggers ADD COLUMN fixed_delay bool null;
  END IF;
END $$;

-- 4.9: add_fired_trigger_occurrence_postgres.sql
DO $$
BEGIN
  IF NOT EXISTS (SELECT 1 FROM information_schema.columns
                 WHERE table_schema = '{SchemaName}' AND table_name = 'qrtz_fired_triggers' AND column_name = 'occurrence_time') THEN
    ALTER TABLE {SchemaName}.qrtz_fired_triggers ADD COLUMN occurrence_time bigint null;
  END IF;
END $$;

DO $$
BEGIN
  IF NOT EXISTS (SELECT 1 FROM information_schema.columns
                 WHERE table_schema = '{SchemaName}' AND table_name = 'qrtz_fired_triggers' AND column_name = 'retry_attempt') THEN
    ALTER TABLE {SchemaName}.qrtz_fired_triggers ADD COLUMN retry_attempt integer null;
  END IF;
END $$;
""";
}
