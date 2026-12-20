# Open tasks

## Flaky tests

| Test (net10.0) | Symptom |
|---|---|
| `MigrationsPackTests.Pack_ResolvesToTheEngineNeutralDependencySet_WithNoAdoDriver` | Fails intermittently in a full-solution run; passes when its assembly runs alone. |
| `MigrationsPackTests.Pack_CarriesNoAdoDriver` (`Themia.Scheduling`, `Themia.Exceptional` cases) | Same. |
| `DispatchEndToEndTests.Dispatch_email_drains_and_marks_the_outbox_row_sent` | Failed once in a full-solution run; passed alone and on the next full run. |
