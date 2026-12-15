using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CLBVo.Migrations
{
    /// <inheritdoc />
    public partial class AddMonthlyClassDays : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "MonthDayPattern",
                table: "ClassSchedules",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ClassScheduleMonthOverrides",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ClassScheduleId = table.Column<int>(type: "int", nullable: false),
                    MonthStart = table.Column<DateTime>(type: "datetime2", nullable: false),
                    DayPattern = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ClassScheduleMonthOverrides", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ClassScheduleMonthOverrides_ClassSchedules_ClassScheduleId",
                        column: x => x.ClassScheduleId,
                        principalTable: "ClassSchedules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ClassScheduleMonthOverrides_ClassScheduleId_MonthStart",
                table: "ClassScheduleMonthOverrides",
                columns: new[] { "ClassScheduleId", "MonthStart" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ClassScheduleMonthOverrides");

            migrationBuilder.DropColumn(
                name: "MonthDayPattern",
                table: "ClassSchedules");
        }
    }
}
