namespace Themia.Framework.Data.Sequences;

/// <summary>The database engine a <see cref="ISequenceProvider"/> allocates against.</summary>
/// <remarks>
/// An enum rather than a per-engine package: the allocator binds to no ORM, so there is nothing to split
/// along. This mirrors <c>Themia.Data.Migrations</c>' <c>MigrationEngine</c>, which every Themia app
/// already references.
/// </remarks>
public enum SequenceEngine
{
    /// <summary>
    /// Not configured. Exists so that leaving <see cref="SequenceOptions.Engine"/> unset is REJECTED at
    /// registration rather than silently meaning PostgreSQL.
    /// </summary>
    /// <remarks>
    /// <c>Enum.IsDefined</c> returns true for the default of any enum whose first member is 0, so an
    /// engine at 0 makes "unset" indistinguishable from "explicitly chosen".
    /// </remarks>
    Unspecified = 0,

    /// <summary>PostgreSQL.</summary>
    Postgres = 1,
}
