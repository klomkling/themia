using Npgsql;
using Themia.ETax.Data;
using Xunit;

namespace Themia.ETax.Withholding.Data.IntegrationTests;

[Collection(PostgresCollection.Name)]
public sealed class WithholdingRetentionPurgeTests(PostgresFixture postgres)
{
    private const int Years = 7;
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.UtcNow);

    [Fact]
    public async Task Purge_ShouldDeleteAnOldIssuedCertificate_AndAuditIt()
    {
        var db = new TaxDocumentDb(await postgres.CreateDatabaseAsync());
        await db.ExecuteAsync("""
            CREATE TABLE withholding_certificates (id uuid PRIMARY KEY, source_event_id text NOT NULL, revision int NOT NULL,
                payer_id text NOT NULL, issue_date date NOT NULL, snapshot_json text NULL, state int NOT NULL,
                replaced_by_certificate_id uuid NULL)
            """);
        var map = WithholdingCertificateDb.Map();
        await db.RunAsync(PostgresTaxDocumentGuardSql.RetentionPurge(map.ToTaxDocumentTableMap(), Years));
        await db.ExecuteAsync(
            "INSERT INTO withholding_certificates VALUES (gen_random_uuid(), 'a', 1, 'payer-1', DATE '2000-01-01', 'x', 1, NULL)");
        var request = new RetentionPurgeRequest { SellerId = "payer-1", SourceEventIds = ["a"], RetentionYears = Years, AsOf = Today };

        await using var connection = new NpgsqlConnection(db.ConnectionString);
        await connection.OpenAsync();
        await using var tx = await connection.BeginTransactionAsync();
        var plan = await WithholdingCertificateRetentionPurge.CountAsync(tx, map, request);
        var deleted = await WithholdingCertificateRetentionPurge.PurgeAsync(tx, map, request, plan.RowIds);
        await tx.CommitAsync();

        Assert.Equal(1, deleted);
        Assert.Equal(1L, await db.ScalarAsync<long>("SELECT count(*) FROM themia_etax_retention_purges"));
    }

    [Fact]
    public void DefaultImmutableColumns_ShouldFollowTheConfiguredIssueDateColumn()
    {
        var map = (WithholdingCertificateDb.Map() with { IssueDateColumn = "certified_on" }).ToTaxDocumentTableMap();

        Assert.Contains("certified_on", map.ImmutableColumns);
        Assert.DoesNotContain("issue_date", map.ImmutableColumns);
    }
}
