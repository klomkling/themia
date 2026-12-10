# Themia.ETax.Data

Database helpers for `Themia.ETax`. Apps own their tax document table and its migration; this package supplies the parts every app must get
right, so all of them get them the same way. PostgreSQL today. net10.0 (it needs the framework's transactional sequence allocator).

## The required guards (`TaxDocumentGuards`)

Call both from your own FluentMigrator migration, after the table exists:

```csharp
var map = new TaxDocumentTableMap { Table = "tax_documents", SentStateValue = 3, CancelledStateValue = 5 };
TaxDocumentGuards.ApplyImmutability(this, map);
TaxDocumentGuards.ApplySameSellerReplacementKey(this, map);
```

- **`ApplyImmutability`** creates a row trigger and a truncate trigger. Once a row has a snapshot, its key, seller, number, kind, issue date and
  the four snapshot columns can never change, *including by setting the snapshot to NULL* (the guard reads the OLD row). Nothing is deleted (outside the opt-in retention purge below)
  or truncated, legacy rows without a snapshot included. A Sent document can only become Cancelled together with a replacement id, a Cancelled document never changes state again, and
  once a replacement id is set it cannot be changed or cleared. Legacy rows
  (no snapshot) may still be updated, so an app can backfill them; they are guarded from the moment they gain a snapshot.
- **`ApplySameSellerReplacementKey`** adds a unique index on (id, seller) and a composite foreign key (replaced-by, seller) to (id, seller), so a
  document can only be replaced by one of the same seller. It is `DEFERRABLE INITIALLY DEFERRED` because `TaxDocumentService` cancels the old
  document, naming its replacement, before it inserts the replacement.
- **Names:** `TaxDocumentTableMap` takes your table and column names (PascalCase works); identifiers are validated, then quoted. The table name may be
  at most 39 characters, so every name derived from it (function, triggers, index, `fk_<table>_replaced_same_seller`) stays within PostgreSQL's 63;
  a longer one would be silently truncated and the replay check would never find it.
- **State values:** integers, enums (stored as their NUMBER, so the column must be an integer type) or plain strings of letters, digits and
  underscores (a text, character or native enum column). The migration checks the column's type and **fails at migration time** if it does not fit,
  rather than at the first UPDATE. Strings are limited to that alphabet because they are written into a function body.
- **Adoptable and repeatable:** functions are created-or-replaced, triggers dropped and recreated, the index and constraint are created only if
  missing, so a migration may adopt a database that already has some of it or run twice. An existing constraint of the same name is left as it is.
- **search_path:** objects are created unqualified (in the first schema of the connection's `search_path`) unless you set `Schema`. Nothing is
  hardcoded to `public`.
- **Other engines:** the migration throws `NotSupportedException` instead of silently leaving issued tax documents editable.
- **Run the application as a role that does NOT own the table.** The trigger stops application bugs, not someone with DDL rights: the table's
  owner (or a superuser) can `ALTER TABLE ... DISABLE TRIGGER` or drop it. Let the migration role own the table and the guards, and give the
  application role only row access, so disabling the trigger needs the migration credentials:

  ```sql
  -- run by the migration role (the owner of tax_documents):
  GRANT SELECT, INSERT, UPDATE ON tax_documents TO app_role;     -- no DELETE (see "Retention purge"), TRUNCATE, TRIGGER or REFERENCES
  ```

  Row guards still apply to the application role; `ALTER TABLE` and `DROP` are refused to it because it is not the owner. Roles with
  `session_replication_role = replica` (superuser) also bypass triggers, so never connect the application as a superuser.

## Retention purge

A table keeps its rows forever unless a migration opts in:

```csharp
TaxDocumentGuards.ApplyImmutability(this, map);
TaxDocumentGuards.ApplyRetentionPurge(this, map, minimumRetentionYears: 7);
```

The minimum is baked into the database trigger and cannot be below 5 years. A later migration that calls only `ApplyImmutability` turns the
purge off again, so repeat both calls. `ImmutableColumns` must contain the issue date and source event columns, and opting in also stops a
legacy row's issue date from being changed (filling an empty one stays allowed). Then, in one transaction:

1. Lock your own legal-hold rows and leave held source events out of the request (the purge never selects by age alone).
2. `CountAsync` locks the named events' rows and returns the ids that can be deleted, plus the events it keeps and why.
3. Delete your rows that reference those ids (render evidence and the like).
4. `PurgeAsync` with the same ids, then commit. It throws if the eligible set changed; roll back.

```csharp
var request = new RetentionPurgeRequest { SellerId = seller, SourceEventIds = events, RetentionYears = 7, AsOf = today };
var plan = await TaxDocumentRetentionPurge.CountAsync(transaction, map, request, ct);
// delete your own rows for plan.RowIds
await TaxDocumentRetentionPurge.PurgeAsync(transaction, map, request, plan.RowIds, ct);
```

One source event is purged whole, with all its revisions, or not at all: every revision must be older than `AsOf` minus the period and,
for tax documents, Sent or Cancelled (legacy rows without a snapshot follow the date only). Rows without an issue date or source event are
never deleted. Each deleted row leaves one row (table, row id, seller, issue date, cutoff, time; no names or numbers) in the append-only
`themia_etax_retention_purges` table, which is not itself purged. The transaction setting the guard reads is a safety against stray
statements, not access control: restrict who can run SQL on the table with database privileges.

The role that purges needs `DELETE` on the table and `INSERT` on `themia_etax_retention_purges`. Nothing in the package remembers a purged
source event, and the audit row does not name it: issuing that event again creates a new document. Record purged events yourself and keep
them out of any job that issues missing documents.

## Document numbers (`SequenceTaxDocumentNumberSource`)

`services.AddThemiaETaxSequenceNumbers()` (after `AddThemiaSequences`) registers an `ITaxDocumentNumberSource` over
`ITransactionalSequenceAllocator`: the number is drawn inside the issue transaction, so commit keeps it and rollback returns it. One run per seller,
kind and (by default) year, formatted `TAX-2026-000001`. Prefixes, period, padding, year style and tenant-or-host counters are options; set
`Period = Monthly` and `YearStyle = BuddhistEraTwoDigit` with your own prefix (`Prefixes[TaxDocumentKind.TaxInvoiceReceipt] = "RTX"`) for
`RTX-6910-000001`, a run per month and a Buddhist-era two-digit year (the run key stays Gregorian, so changing the style never restarts a run). Anything else is your own
`ITaxDocumentNumberSource`. Seller ids must be short enough for the allocator's 100-character key. The caller's transaction must be READ COMMITTED.
