using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CLBVo.Migrations
{
    /// <inheritdoc />
    public partial class AddClassEnrollmentManagement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ClassCode",
                table: "ClassSchedules",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ClubLocationId",
                table: "ClassSchedules",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CoachUserId",
                table: "ClassSchedules",
                type: "nvarchar(450)",
                maxLength: 450,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Discipline",
                table: "ClassSchedules",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Status",
                table: "ClassSchedules",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "ClassId",
                table: "AttendanceRecords",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ClassEnrollmentHistories",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MemberId = table.Column<int>(type: "int", nullable: false),
                    FromClassId = table.Column<int>(type: "int", nullable: true),
                    ToClassId = table.Column<int>(type: "int", nullable: true),
                    Action = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Note = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    PerformedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ClassEnrollmentHistories", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ClassEnrollmentHistories_ClassSchedules_FromClassId",
                        column: x => x.FromClassId,
                        principalTable: "ClassSchedules",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ClassEnrollmentHistories_ClassSchedules_ToClassId",
                        column: x => x.ToClassId,
                        principalTable: "ClassSchedules",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ClassEnrollmentHistories_Members_MemberId",
                        column: x => x.MemberId,
                        principalTable: "Members",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ClassEnrollments",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ClassId = table.Column<int>(type: "int", nullable: false),
                    MemberId = table.Column<int>(type: "int", nullable: false),
                    EnrolledAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    EnrolledBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    EndedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ClassEnrollments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ClassEnrollments_ClassSchedules_ClassId",
                        column: x => x.ClassId,
                        principalTable: "ClassSchedules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ClassEnrollments_Members_MemberId",
                        column: x => x.MemberId,
                        principalTable: "Members",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ClassSchedules_ClassCode",
                table: "ClassSchedules",
                column: "ClassCode",
                unique: true,
                filter: "[ClassCode] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ClassSchedules_ClubLocationId",
                table: "ClassSchedules",
                column: "ClubLocationId");

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceRecords_ClassId",
                table: "AttendanceRecords",
                column: "ClassId");

            migrationBuilder.CreateIndex(
                name: "IX_ClassEnrollmentHistories_CreatedAt",
                table: "ClassEnrollmentHistories",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_ClassEnrollmentHistories_FromClassId",
                table: "ClassEnrollmentHistories",
                column: "FromClassId");

            migrationBuilder.CreateIndex(
                name: "IX_ClassEnrollmentHistories_MemberId",
                table: "ClassEnrollmentHistories",
                column: "MemberId");

            migrationBuilder.CreateIndex(
                name: "IX_ClassEnrollmentHistories_ToClassId",
                table: "ClassEnrollmentHistories",
                column: "ToClassId");

            migrationBuilder.CreateIndex(
                name: "IX_ClassEnrollments_ClassId",
                table: "ClassEnrollments",
                column: "ClassId");

            migrationBuilder.CreateIndex(
                name: "IX_ClassEnrollments_ClassId_MemberId",
                table: "ClassEnrollments",
                columns: new[] { "ClassId", "MemberId" },
                unique: true,
                filter: "[Status] = 'Active'");

            migrationBuilder.CreateIndex(
                name: "IX_ClassEnrollments_MemberId",
                table: "ClassEnrollments",
                column: "MemberId",
                unique: true,
                filter: "[Status] = 'Active'");

            migrationBuilder.AddForeignKey(
                name: "FK_AttendanceRecords_ClassSchedules_ClassId",
                table: "AttendanceRecords",
                column: "ClassId",
                principalTable: "ClassSchedules",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_ClassSchedules_ClubLocations_ClubLocationId",
                table: "ClassSchedules",
                column: "ClubLocationId",
                principalTable: "ClubLocations",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AttendanceRecords_ClassSchedules_ClassId",
                table: "AttendanceRecords");

            migrationBuilder.DropForeignKey(
                name: "FK_ClassSchedules_ClubLocations_ClubLocationId",
                table: "ClassSchedules");

            migrationBuilder.DropTable(
                name: "ClassEnrollmentHistories");

            migrationBuilder.DropTable(
                name: "ClassEnrollments");

            migrationBuilder.DropIndex(
                name: "IX_ClassSchedules_ClassCode",
                table: "ClassSchedules");

            migrationBuilder.DropIndex(
                name: "IX_ClassSchedules_ClubLocationId",
                table: "ClassSchedules");

            migrationBuilder.DropIndex(
                name: "IX_AttendanceRecords_ClassId",
                table: "AttendanceRecords");

            migrationBuilder.DropColumn(
                name: "ClassCode",
                table: "ClassSchedules");

            migrationBuilder.DropColumn(
                name: "ClubLocationId",
                table: "ClassSchedules");

            migrationBuilder.DropColumn(
                name: "CoachUserId",
                table: "ClassSchedules");

            migrationBuilder.DropColumn(
                name: "Discipline",
                table: "ClassSchedules");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "ClassSchedules");

            migrationBuilder.DropColumn(
                name: "ClassId",
                table: "AttendanceRecords");
        }
    }
}
