using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CLBVo.Migrations
{
    /// <inheritdoc />
    public partial class UpgradeRegistrationWorkflow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_MemberSubscriptions_TrainingPackages_PackageId",
                table: "MemberSubscriptions");

            migrationBuilder.AddColumn<int>(
                name: "ConvertedMemberId",
                table: "Registrations",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "HandledBy",
                table: "Registrations",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddForeignKey(
                name: "FK_MemberSubscriptions_TrainingPackages_PackageId",
                table: "MemberSubscriptions",
                column: "PackageId",
                principalTable: "TrainingPackages",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_MemberSubscriptions_TrainingPackages_PackageId",
                table: "MemberSubscriptions");

            migrationBuilder.DropColumn(
                name: "ConvertedMemberId",
                table: "Registrations");

            migrationBuilder.DropColumn(
                name: "HandledBy",
                table: "Registrations");

            migrationBuilder.AddForeignKey(
                name: "FK_MemberSubscriptions_TrainingPackages_PackageId",
                table: "MemberSubscriptions",
                column: "PackageId",
                principalTable: "TrainingPackages",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
