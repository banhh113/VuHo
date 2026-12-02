using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CLBVo.Migrations
{
    /// <inheritdoc />
    public partial class UpdateAttendanceRecordWithSubscription : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "MemberSubscriptionId",
                table: "AttendanceRecords",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceRecords_MemberSubscriptionId",
                table: "AttendanceRecords",
                column: "MemberSubscriptionId");

            migrationBuilder.AddForeignKey(
                name: "FK_AttendanceRecords_MemberSubscriptions_MemberSubscriptionId",
                table: "AttendanceRecords",
                column: "MemberSubscriptionId",
                principalTable: "MemberSubscriptions",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AttendanceRecords_MemberSubscriptions_MemberSubscriptionId",
                table: "AttendanceRecords");

            migrationBuilder.DropIndex(
                name: "IX_AttendanceRecords_MemberSubscriptionId",
                table: "AttendanceRecords");

            migrationBuilder.DropColumn(
                name: "MemberSubscriptionId",
                table: "AttendanceRecords");
        }
    }
}
