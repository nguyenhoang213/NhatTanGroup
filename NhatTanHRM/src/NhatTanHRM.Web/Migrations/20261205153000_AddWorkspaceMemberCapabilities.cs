using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NhatTanHRM.Migrations
{
    public partial class AddWorkspaceMemberCapabilities : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "MembersCanViewAllTasks",
                table: "WorkWorkspaceSettings",
                type: "bit",
                nullable: false,
                defaultValue: true);
            migrationBuilder.AddColumn<bool>(
                name: "MembersCanInviteMembers",
                table: "WorkWorkspaceSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "MembersCanViewAllTasks", table: "WorkWorkspaceSettings");
            migrationBuilder.DropColumn(name: "MembersCanInviteMembers", table: "WorkWorkspaceSettings");
        }
    }
}
