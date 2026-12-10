using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CLBVo.Migrations
{
    /// <inheritdoc />
    public partial class AiHumanHandoffAndFaq : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AssignedToName",
                table: "AiConversations",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AssignedToUserId",
                table: "AiConversations",
                type: "nvarchar(450)",
                maxLength: 450,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "HumanAssignedAt",
                table: "AiConversations",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "HumanRequestedAt",
                table: "AiConversations",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Mode",
                table: "AiConversations",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "ai");

            migrationBuilder.AddColumn<DateTime>(
                name: "OwnerLastReadAt",
                table: "AiConversations",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "StaffLastReadAt",
                table: "AiConversations",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SenderName",
                table: "AiChatMessages",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AiFaqs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Topic = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Keywords = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Answer = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Priority = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    AppliesToPublic = table.Column<bool>(type: "bit", nullable: false),
                    AppliesToMember = table.Column<bool>(type: "bit", nullable: false),
                    CreatedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    UpdatedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AiFaqs", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AiConversations_Mode_UpdatedAt",
                table: "AiConversations",
                columns: new[] { "Mode", "UpdatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_AiFaqs_IsActive_Priority",
                table: "AiFaqs",
                columns: new[] { "IsActive", "Priority" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AiFaqs");

            migrationBuilder.DropIndex(
                name: "IX_AiConversations_Mode_UpdatedAt",
                table: "AiConversations");

            migrationBuilder.DropColumn(
                name: "AssignedToName",
                table: "AiConversations");

            migrationBuilder.DropColumn(
                name: "AssignedToUserId",
                table: "AiConversations");

            migrationBuilder.DropColumn(
                name: "HumanAssignedAt",
                table: "AiConversations");

            migrationBuilder.DropColumn(
                name: "HumanRequestedAt",
                table: "AiConversations");

            migrationBuilder.DropColumn(
                name: "Mode",
                table: "AiConversations");

            migrationBuilder.DropColumn(
                name: "OwnerLastReadAt",
                table: "AiConversations");

            migrationBuilder.DropColumn(
                name: "StaffLastReadAt",
                table: "AiConversations");

            migrationBuilder.DropColumn(
                name: "SenderName",
                table: "AiChatMessages");
        }
    }
}
