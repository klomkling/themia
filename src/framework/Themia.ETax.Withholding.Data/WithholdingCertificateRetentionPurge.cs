using System.Data.Common;
using Themia.ETax.Data;

namespace Themia.ETax.Withholding.Data;

/// <summary>
/// Deletes withholding certificates whose legal retention period has passed. The table must have opted in with
/// <see cref="WithholdingCertificateGuards.ApplyRetentionPurge"/>. The rules and the call order are those of
/// <see cref="TaxDocumentRetentionPurge"/>; the request's seller is the certificate's payer.
/// </summary>
public static class WithholdingCertificateRetentionPurge
{
    /// <summary>Locks the named events' certificates and reports what can be deleted. Writes nothing.</summary>
    /// <param name="transaction">The caller's transaction.</param>
    /// <param name="map">The table.</param>
    /// <param name="request">What to purge.</param>
    /// <param name="ct">Cancellation token.</param>
    public static Task<RetentionPurgePlan> CountAsync(
        DbTransaction transaction, WithholdingCertificateTableMap map, RetentionPurgeRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(map);
        return TaxDocumentRetentionPurge.CountAsync(transaction, map.ToTaxDocumentTableMap(), request, ct);
    }

    /// <summary>Deletes the certificates <see cref="CountAsync"/> returned; see <see cref="TaxDocumentRetentionPurge.PurgeAsync"/>.</summary>
    /// <param name="transaction">The caller's transaction.</param>
    /// <param name="map">The table.</param>
    /// <param name="request">The request <see cref="CountAsync"/> was given.</param>
    /// <param name="expectedRowIds">The ids <see cref="CountAsync"/> returned.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The number of rows deleted.</returns>
    public static Task<int> PurgeAsync(
        DbTransaction transaction, WithholdingCertificateTableMap map, RetentionPurgeRequest request, IReadOnlyCollection<Guid> expectedRowIds,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(map);
        return TaxDocumentRetentionPurge.PurgeAsync(transaction, map.ToTaxDocumentTableMap(), request, expectedRowIds, ct);
    }
}
