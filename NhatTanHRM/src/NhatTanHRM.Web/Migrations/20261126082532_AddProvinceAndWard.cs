using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NhatTanHRM.Migrations
{
    /// <inheritdoc />
    public partial class AddProvinceAndWard : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "TemporaryAddress",
                table: "EmployeeProfiles",
                newName: "TemporaryAddressDetail");

            migrationBuilder.RenameColumn(
                name: "PermanentAddress",
                table: "EmployeeProfiles",
                newName: "PermanentAddressDetail");

            migrationBuilder.AddColumn<string>(
                name: "PermanentProvinceCode",
                table: "EmployeeProfiles",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PermanentWardCode",
                table: "EmployeeProfiles",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TemporaryProvinceCode",
                table: "EmployeeProfiles",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TemporaryWardCode",
                table: "EmployeeProfiles",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Provinces",
                columns: table => new
                {
                    ProvinceCode = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    ProvinceName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Provinces", x => x.ProvinceCode);
                });

            migrationBuilder.CreateTable(
                name: "Wards",
                columns: table => new
                {
                    WardCode = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    WardName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ProvinceCode = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Wards", x => x.WardCode);
                    table.ForeignKey(
                        name: "FK_Wards_Provinces_ProvinceCode",
                        column: x => x.ProvinceCode,
                        principalTable: "Provinces",
                        principalColumn: "ProvinceCode",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeProfiles_PermanentProvinceCode",
                table: "EmployeeProfiles",
                column: "PermanentProvinceCode");

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeProfiles_PermanentWardCode",
                table: "EmployeeProfiles",
                column: "PermanentWardCode");

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeProfiles_TemporaryProvinceCode",
                table: "EmployeeProfiles",
                column: "TemporaryProvinceCode");

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeProfiles_TemporaryWardCode",
                table: "EmployeeProfiles",
                column: "TemporaryWardCode");

            migrationBuilder.CreateIndex(
                name: "IX_Wards_ProvinceCode",
                table: "Wards",
                column: "ProvinceCode");

            migrationBuilder.AddForeignKey(
                name: "FK_EmployeeProfiles_Provinces_PermanentProvinceCode",
                table: "EmployeeProfiles",
                column: "PermanentProvinceCode",
                principalTable: "Provinces",
                principalColumn: "ProvinceCode",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_EmployeeProfiles_Provinces_TemporaryProvinceCode",
                table: "EmployeeProfiles",
                column: "TemporaryProvinceCode",
                principalTable: "Provinces",
                principalColumn: "ProvinceCode",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_EmployeeProfiles_Wards_PermanentWardCode",
                table: "EmployeeProfiles",
                column: "PermanentWardCode",
                principalTable: "Wards",
                principalColumn: "WardCode",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_EmployeeProfiles_Wards_TemporaryWardCode",
                table: "EmployeeProfiles",
                column: "TemporaryWardCode",
                principalTable: "Wards",
                principalColumn: "WardCode",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_EmployeeProfiles_Provinces_PermanentProvinceCode",
                table: "EmployeeProfiles");

            migrationBuilder.DropForeignKey(
                name: "FK_EmployeeProfiles_Provinces_TemporaryProvinceCode",
                table: "EmployeeProfiles");

            migrationBuilder.DropForeignKey(
                name: "FK_EmployeeProfiles_Wards_PermanentWardCode",
                table: "EmployeeProfiles");

            migrationBuilder.DropForeignKey(
                name: "FK_EmployeeProfiles_Wards_TemporaryWardCode",
                table: "EmployeeProfiles");

            migrationBuilder.DropTable(
                name: "Wards");

            migrationBuilder.DropTable(
                name: "Provinces");

            migrationBuilder.DropIndex(
                name: "IX_EmployeeProfiles_PermanentProvinceCode",
                table: "EmployeeProfiles");

            migrationBuilder.DropIndex(
                name: "IX_EmployeeProfiles_PermanentWardCode",
                table: "EmployeeProfiles");

            migrationBuilder.DropIndex(
                name: "IX_EmployeeProfiles_TemporaryProvinceCode",
                table: "EmployeeProfiles");

            migrationBuilder.DropIndex(
                name: "IX_EmployeeProfiles_TemporaryWardCode",
                table: "EmployeeProfiles");

            migrationBuilder.DropColumn(
                name: "PermanentProvinceCode",
                table: "EmployeeProfiles");

            migrationBuilder.DropColumn(
                name: "PermanentWardCode",
                table: "EmployeeProfiles");

            migrationBuilder.DropColumn(
                name: "TemporaryProvinceCode",
                table: "EmployeeProfiles");

            migrationBuilder.DropColumn(
                name: "TemporaryWardCode",
                table: "EmployeeProfiles");

            migrationBuilder.RenameColumn(
                name: "TemporaryAddressDetail",
                table: "EmployeeProfiles",
                newName: "TemporaryAddress");

            migrationBuilder.RenameColumn(
                name: "PermanentAddressDetail",
                table: "EmployeeProfiles",
                newName: "PermanentAddress");
        }
    }
}
