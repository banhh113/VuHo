using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CLBVo.Migrations
{
    /// <inheritdoc />
    public partial class LinkPackagePaymentToOrder : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "LinkedOrderId",
                table: "PackagePayments",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_PackagePayments_LinkedOrderId",
                table: "PackagePayments",
                column: "LinkedOrderId",
                unique: true,
                filter: "[LinkedOrderId] IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_PackagePayments_Orders_LinkedOrderId",
                table: "PackagePayments",
                column: "LinkedOrderId",
                principalTable: "Orders",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PackagePayments_Orders_LinkedOrderId",
                table: "PackagePayments");

            migrationBuilder.DropIndex(
                name: "IX_PackagePayments_LinkedOrderId",
                table: "PackagePayments");

            migrationBuilder.DropColumn(
                name: "LinkedOrderId",
                table: "PackagePayments");
        }
    }
}
