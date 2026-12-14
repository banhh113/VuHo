using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CLBVo.Migrations
{
    /// <inheritdoc />
    public partial class SubscriptionLifecycleFixes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "SessionsPerWeekCount",
                table: "TrainingPackages",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ClassId",
                table: "ProgressNotes",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "MemberSubscriptions",
                type: "rowversion",
                rowVersion: true,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SourcePaymentId",
                table: "MemberSubscriptions",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "ClassEnrollments",
                type: "rowversion",
                rowVersion: true,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProgressNotes_ClassId",
                table: "ProgressNotes",
                column: "ClassId");

            migrationBuilder.CreateIndex(
                name: "IX_MemberSubscriptions_SourcePaymentId",
                table: "MemberSubscriptions",
                column: "SourcePaymentId",
                unique: true,
                filter: "[SourcePaymentId] IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_MemberSubscriptions_PackagePayments_SourcePaymentId",
                table: "MemberSubscriptions",
                column: "SourcePaymentId",
                principalTable: "PackagePayments",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_ProgressNotes_ClassSchedules_ClassId",
                table: "ProgressNotes",
                column: "ClassId",
                principalTable: "ClassSchedules",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_MemberSubscriptions_PackagePayments_SourcePaymentId",
                table: "MemberSubscriptions");

            migrationBuilder.DropForeignKey(
                name: "FK_ProgressNotes_ClassSchedules_ClassId",
                table: "ProgressNotes");

            migrationBuilder.DropIndex(
                name: "IX_ProgressNotes_ClassId",
                table: "ProgressNotes");

            migrationBuilder.DropIndex(
                name: "IX_MemberSubscriptions_SourcePaymentId",
                table: "MemberSubscriptions");

            migrationBuilder.DropColumn(
                name: "SessionsPerWeekCount",
                table: "TrainingPackages");

            migrationBuilder.DropColumn(
                name: "ClassId",
                table: "ProgressNotes");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "MemberSubscriptions");

            migrationBuilder.DropColumn(
                name: "SourcePaymentId",
                table: "MemberSubscriptions");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "ClassEnrollments");
        }
    }
}
