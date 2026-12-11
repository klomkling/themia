using Xunit;

namespace Themia.ETax.Data.IntegrationTests;

[Collection(PostgresCollection.Name)]
public sealed class GuardSearchPathTests(PostgresFixture postgres)
{
    private const string IntegrityViolation = "23000";

    private async Task<TaxDocumentDb> GuardedDbAsync(TaxDocumentTableMap? map = null, string? beforeGuard = null)
    {
        var db = new TaxDocumentDb(await postgres.CreateDatabaseAsync());
        await db.CreateTableAsync();
        if (beforeGuard is not null)
            await db.ExecuteAsync(beforeGuard);
        await db.RunAsync(PostgresTaxDocumentGuardSql.Immutability(map ?? TaxDocumentDb.Map()));
        return db;
    }

    [Fact]
    public async Task Immutability_ShouldPinTheSearchPath_OfEveryGuardFunction()
    {
        var db = await GuardedDbAsync();

        var pinned = await db.ScalarAsync<long>("""
            SELECT count(*) FROM pg_proc p JOIN pg_trigger t ON t.tgfoid = p.oid
             WHERE NOT t.tgisinternal AND p.proconfig = ARRAY['search_path=pg_catalog, pg_temp']
            """);

        Assert.Equal(2L, pinned);
    }

    [Fact]
    public async Task Immutability_ShouldRefuseAChange_WhenTheCallersSearchPathShadowsEquality()
    {
        var db = await GuardedDbAsync();
        await db.InsertIssuedAsync();
        await db.ExecuteAsync("""
            CREATE FUNCTION public.always_equal(integer, integer) RETURNS boolean LANGUAGE sql AS $$ SELECT true $$;
            CREATE OPERATOR public.= (LEFTARG = integer, RIGHTARG = integer, FUNCTION = public.always_equal)
            """);

        var ex = await db.RefusedAsync(
            "BEGIN; SET LOCAL search_path = public, pg_catalog; UPDATE tax_documents SET kind = 2; COMMIT");

        Assert.Equal(IntegrityViolation, ex.SqlState);
    }

    // ltree has no cast to a built-in type, so its own equality operator is out of reach once the search path is pinned.
    [Fact]
    public async Task Immutability_ShouldGuardAnExtensionTypedColumn()
    {
        var map = TaxDocumentDb.Map();
        var db = await GuardedDbAsync(
            new TaxDocumentTableMap
            {
                Table = map.Table,
                SentStateValue = map.SentStateValue,
                CancelledStateValue = map.CancelledStateValue,
                ImmutableColumns = [.. map.ImmutableColumns, "category"],
            },
            beforeGuard: "CREATE EXTENSION ltree; ALTER TABLE tax_documents ADD category ltree NULL");
        await db.InsertIssuedAsync();

        await db.ExecuteAsync("UPDATE tax_documents SET attempts = 1");
        var ex = await db.RefusedAsync("UPDATE tax_documents SET category = 'a'");

        Assert.Equal(IntegrityViolation, ex.SqlState);
    }

    [Fact]
    public async Task Immutability_ShouldGuardAnExtensionTypedReplacementId()
    {
        var db = await GuardedDbAsync(
            beforeGuard: "CREATE EXTENSION ltree; ALTER TABLE tax_documents ALTER replaced_by_document_id TYPE ltree USING NULL");
        await db.InsertIssuedAsync();

        await db.ExecuteAsync("UPDATE tax_documents SET attempts = 1");
        await db.ExecuteAsync("UPDATE tax_documents SET replaced_by_document_id = 'a'");
        var ex = await db.RefusedAsync("UPDATE tax_documents SET replaced_by_document_id = 'b'");

        Assert.Equal(IntegrityViolation, ex.SqlState);
    }
}
