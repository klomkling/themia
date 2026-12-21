using FluentMigrator;

namespace Themia.Exceptional.Migrations;

/// <summary>
/// Adds <c>ExceptionAlertState (ApplicationName, Status, ClaimedAt)</c> so the fail-exhausted statement range-scans
/// the rows it may change instead of reading (and, under MySQL's default isolation, locking) the whole table on
/// every alert run. Additive and replay-safe.
/// </summary>
[Migration(202612220001, "Themia.Exceptional: add ExceptionAlertState maintenance index")]
public sealed class AddExceptionAlertStateMaintenanceIndex : Migration
{
    private const string StateTable = "ExceptionAlertState";
    private const string MaintenanceIndex = "IX_ExceptionAlertState_App_Status_Claimed";

    /// <inheritdoc />
    public override void Up()
    {
        if (Schema.Table(StateTable).Index(MaintenanceIndex).Exists())
            return;

        Create.Index(MaintenanceIndex).OnTable(StateTable)
            .OnColumn("ApplicationName").Ascending()
            .OnColumn("Status").Ascending()
            .OnColumn("ClaimedAt").Ascending();
    }

    /// <inheritdoc />
    public override void Down() => Delete.Index(MaintenanceIndex).OnTable(StateTable);
}
