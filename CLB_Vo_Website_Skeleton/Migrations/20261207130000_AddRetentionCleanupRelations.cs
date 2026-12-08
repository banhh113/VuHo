using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CLBVo.Migrations
{
    /// <inheritdoc />
    public partial class AddRetentionCleanupRelations : Migration
    {
        private const string RetentionAwareConsentTrigger = """
            CREATE TRIGGER [TR_ConsentRecords_AppendOnly]
            ON [ConsentRecords]
            AFTER UPDATE, DELETE
            AS
            BEGIN
                SET NOCOUNT ON;

                IF EXISTS (
                    SELECT 1
                    FROM deleted AS d
                    LEFT JOIN inserted AS i ON i.Id = d.Id
                    WHERE i.Id IS NULL)
                BEGIN
                    ;THROW 51000, N'Consent records are append-only and cannot be deleted.', 1;
                END;

                IF SESSION_CONTEXT(N'CLBVo.RetentionConsentAnonymization') = 1
                   AND UPDATE(MemberId)
                   AND NOT EXISTS (
                       SELECT 1
                       FROM deleted AS d
                       INNER JOIN inserted AS i ON i.Id = d.Id
                       WHERE d.MemberId IS NULL
                          OR i.MemberId IS NOT NULL
                          OR EXISTS (
                              SELECT i.ConsentType, i.PolicyVersion, i.AcceptedAt, i.AcceptedByName,
                                     i.Ip, i.UserId, i.RegistrationId, i.TransferredFromConsentRecordId
                              EXCEPT
                              SELECT d.ConsentType, d.PolicyVersion, d.AcceptedAt, d.AcceptedByName,
                                     d.Ip, d.UserId, d.RegistrationId, d.TransferredFromConsentRecordId))
                    RETURN;

                ;THROW 51000, N'Consent records are append-only; only retention anonymization may unlink a member.', 1;
            END;
            """;

        private const string OriginalConsentTrigger = """
            CREATE TRIGGER [TR_ConsentRecords_AppendOnly]
            ON [ConsentRecords]
            INSTEAD OF UPDATE, DELETE
            AS
            BEGIN
                SET NOCOUNT ON;
                ;THROW 51000, N'Consent records are append-only and cannot be changed or deleted.', 1;
            END;
            """;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_OrderItems_Products_ProductId",
                table: "OrderItems");

            migrationBuilder.DropForeignKey(
                name: "FK_Orders_Members_MemberId",
                table: "Orders");

            migrationBuilder.DropForeignKey(
                name: "FK_PauseRequests_Members_MemberId",
                table: "PauseRequests");

            migrationBuilder.AlterColumn<int>(
                name: "MemberId",
                table: "PauseRequests",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AlterColumn<int>(
                name: "ProductId",
                table: "OrderItems",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddForeignKey(
                name: "FK_OrderItems_Products_ProductId",
                table: "OrderItems",
                column: "ProductId",
                principalTable: "Products",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_Orders_Members_MemberId",
                table: "Orders",
                column: "MemberId",
                principalTable: "Members",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_PauseRequests_Members_MemberId",
                table: "PauseRequests",
                column: "MemberId",
                principalTable: "Members",
                principalColumn: "Id");

            migrationBuilder.Sql("DROP TRIGGER [TR_ConsentRecords_AppendOnly];");
            migrationBuilder.Sql($"EXEC(N'{RetentionAwareConsentTrigger.Replace("'", "''")}');");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_OrderItems_Products_ProductId",
                table: "OrderItems");

            migrationBuilder.DropForeignKey(
                name: "FK_Orders_Members_MemberId",
                table: "Orders");

            migrationBuilder.DropForeignKey(
                name: "FK_PauseRequests_Members_MemberId",
                table: "PauseRequests");

            migrationBuilder.AlterColumn<int>(
                name: "MemberId",
                table: "PauseRequests",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "ProductId",
                table: "OrderItems",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AddForeignKey(
                name: "FK_OrderItems_Products_ProductId",
                table: "OrderItems",
                column: "ProductId",
                principalTable: "Products",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Orders_Members_MemberId",
                table: "Orders",
                column: "MemberId",
                principalTable: "Members",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PauseRequests_Members_MemberId",
                table: "PauseRequests",
                column: "MemberId",
                principalTable: "Members",
                principalColumn: "Id");

            migrationBuilder.Sql("DROP TRIGGER [TR_ConsentRecords_AppendOnly];");
            migrationBuilder.Sql($"EXEC(N'{OriginalConsentTrigger.Replace("'", "''")}');");
        }
    }
}
