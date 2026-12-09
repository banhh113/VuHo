using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CLBVo.Migrations
{
    /// <inheritdoc />
    public partial class AddOperationalReportingFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "MinimumStock",
                table: "Products",
                type: "int",
                nullable: false,
                defaultValue: 5);

            migrationBuilder.AddColumn<string>(
                name: "UnitName",
                table: "Products",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "cái");

            migrationBuilder.AddColumn<DateTime>(
                name: "ReviewedAt",
                table: "PauseRequests",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReviewedByName",
                table: "PauseRequests",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReviewedByUserId",
                table: "PauseRequests",
                type: "nvarchar(450)",
                maxLength: 450,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SupplierName",
                table: "InventoryMovements",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AlterColumn<DateTime>(
                name: "RedeemedAt",
                table: "DiscountRedemptions",
                type: "datetime2",
                nullable: true,
                oldClrType: typeof(DateTime),
                oldType: "datetime2");

            migrationBuilder.AddColumn<DateTime>(
                name: "ReservedAt",
                table: "DiscountRedemptions",
                type: "datetime2",
                nullable: false,
                defaultValueSql: "DATEADD(hour, 7, SYSUTCDATETIME())");

            migrationBuilder.AddColumn<int>(
                name: "Status",
                table: "DiscountRedemptions",
                type: "int",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "MinimumStock",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "UnitName",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "ReviewedAt",
                table: "PauseRequests");

            migrationBuilder.DropColumn(
                name: "ReviewedByName",
                table: "PauseRequests");

            migrationBuilder.DropColumn(
                name: "ReviewedByUserId",
                table: "PauseRequests");

            migrationBuilder.DropColumn(
                name: "SupplierName",
                table: "InventoryMovements");

            migrationBuilder.DropColumn(
                name: "ReservedAt",
                table: "DiscountRedemptions");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "DiscountRedemptions");

            migrationBuilder.AlterColumn<DateTime>(
                name: "RedeemedAt",
                table: "DiscountRedemptions",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified),
                oldClrType: typeof(DateTime),
                oldType: "datetime2",
                oldNullable: true);
        }
    }
}
