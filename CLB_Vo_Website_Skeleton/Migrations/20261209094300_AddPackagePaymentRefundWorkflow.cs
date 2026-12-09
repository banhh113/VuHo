using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CLBVo.Migrations
{
    /// <inheritdoc />
    public partial class AddPackagePaymentRefundWorkflow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "RefundReason",
                table: "PackagePayments",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "RefundRequestedAt",
                table: "PackagePayments",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "RefundReviewedAt",
                table: "PackagePayments",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RefundReviewedByName",
                table: "PackagePayments",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RefundReviewedByUserId",
                table: "PackagePayments",
                type: "nvarchar(450)",
                maxLength: 450,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RefundReason",
                table: "PackagePayments");

            migrationBuilder.DropColumn(
                name: "RefundRequestedAt",
                table: "PackagePayments");

            migrationBuilder.DropColumn(
                name: "RefundReviewedAt",
                table: "PackagePayments");

            migrationBuilder.DropColumn(
                name: "RefundReviewedByName",
                table: "PackagePayments");

            migrationBuilder.DropColumn(
                name: "RefundReviewedByUserId",
                table: "PackagePayments");
        }
    }
}
