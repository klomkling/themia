# Open tasks

## Flaky tests

| Test (net10.0) | Symptom |
|---|---|
| `MigrationsPackTests.Pack_ResolvesToTheEngineNeutralDependencySet_WithNoAdoDriver` | Fails intermittently in a full-solution run; passes when its assembly runs alone. |
| `MigrationsPackTests.Pack_CarriesNoAdoDriver` (`Themia.Scheduling`, `Themia.Exceptional` cases) | Same. |
| `DispatchEndToEndTests.Dispatch_email_drains_and_marks_the_outbox_row_sent` | Failed once in a full-solution run; passed alone and on the next full run. |
| `PostgresSchedulingModuleTests.PersistentScheduler_SurvivesRestart_ViaAdoJobStore`, `SqlServerExceptionalEntryPointTests.AddThemiaExceptionalSqlServer_migrates_a_fresh_database`, `ThemiaMigrationsPostgresTests.Run_AppliesEachMigrationOnce_WhenInstancesBootSimultaneously` | One different test per full-solution run fails with `MigrationLockException: could not open the connection used to take the migration lock`; inner error is `Received unknown response H for SSLRequest` (Npgsql) or a pre-login handshake error (SqlClient). Each passes alone. Cause not proven. |
