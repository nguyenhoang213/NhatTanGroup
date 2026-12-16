using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NhatTanHRM.Migrations
{
    /// <inheritdoc />
    public partial class AddWorkTaskCancellationRequests : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_WorkOperational_Kind",
                table: "WorkTaskOperationalRequests");

            migrationBuilder.DropCheckConstraint(
                name: "CK_WorkOperational_Payload",
                table: "WorkTaskOperationalRequests");

            migrationBuilder.AddCheckConstraint(
                name: "CK_WorkOperational_Kind",
                table: "WorkTaskOperationalRequests",
                sql: "[Kind] IN (1,2,3,4)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_WorkOperational_Payload",
                table: "WorkTaskOperationalRequests",
                sql: "([Kind]=1 AND [ProposedDueAt] IS NOT NULL AND [ProposedAssigneeEmployeeId] IS NULL) OR ([Kind]=2 AND [ProposedDueAt] IS NULL AND [ProposedAssigneeEmployeeId] IS NOT NULL) OR ([Kind] IN (3,4) AND [ProposedDueAt] IS NULL AND [ProposedAssigneeEmployeeId] IS NULL)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_WorkOperational_Kind",
                table: "WorkTaskOperationalRequests");

            migrationBuilder.DropCheckConstraint(
                name: "CK_WorkOperational_Payload",
                table: "WorkTaskOperationalRequests");

            migrationBuilder.AddCheckConstraint(
                name: "CK_WorkOperational_Kind",
                table: "WorkTaskOperationalRequests",
                sql: "[Kind] IN (1,2,3)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_WorkOperational_Payload",
                table: "WorkTaskOperationalRequests",
                sql: "([Kind]=1 AND [ProposedDueAt] IS NOT NULL AND [ProposedAssigneeEmployeeId] IS NULL) OR ([Kind]=2 AND [ProposedDueAt] IS NULL AND [ProposedAssigneeEmployeeId] IS NOT NULL) OR ([Kind]=3 AND [ProposedDueAt] IS NULL AND [ProposedAssigneeEmployeeId] IS NULL)");
        }
    }
}
