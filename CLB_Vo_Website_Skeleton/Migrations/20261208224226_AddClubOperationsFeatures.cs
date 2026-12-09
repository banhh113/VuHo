using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CLBVo.Migrations
{
    /// <inheritdoc />
    public partial class AddClubOperationsFeatures : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "DiscountAmount",
                table: "Orders",
                type: "decimal(18,0)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<int>(
                name: "DiscountCodeId",
                table: "Orders",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DiscountCodeSnapshot",
                table: "Orders",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "SubtotalAmount",
                table: "Orders",
                type: "decimal(18,0)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateTable(
                name: "DiscountCodes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Type = table.Column<int>(type: "int", nullable: false),
                    Value = table.Column<decimal>(type: "decimal(18,0)", nullable: false),
                    MinimumOrderAmount = table.Column<decimal>(type: "decimal(18,0)", nullable: true),
                    MaximumDiscountAmount = table.Column<decimal>(type: "decimal(18,0)", nullable: true),
                    StartsAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EndsAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    TotalRedemptionLimit = table.Column<int>(type: "int", nullable: true),
                    PerMemberRedemptionLimit = table.Column<int>(type: "int", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DiscountCodes", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "FinancialEntries",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Type = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    Category = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    Amount = table.Column<decimal>(type: "decimal(18,0)", nullable: false),
                    OccurredAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ReceiptUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedByName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ReviewedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ReviewedByName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    ReviewedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ReviewNote = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FinancialEntries", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "InventoryMovements",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ProductId = table.Column<int>(type: "int", nullable: true),
                    ProductName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Type = table.Column<int>(type: "int", nullable: false),
                    QuantityDelta = table.Column<int>(type: "int", nullable: false),
                    QuantityBefore = table.Column<int>(type: "int", nullable: false),
                    QuantityAfter = table.Column<int>(type: "int", nullable: false),
                    UnitCost = table.Column<decimal>(type: "decimal(18,0)", nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    ReferenceKey = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    CreatedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    CreatedByName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InventoryMovements", x => x.Id);
                    table.ForeignKey(
                        name: "FK_InventoryMovements_Products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "SubscriptionTransferRequests",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SubscriptionId = table.Column<int>(type: "int", nullable: false),
                    FromMemberId = table.Column<int>(type: "int", nullable: true),
                    ToMemberId = table.Column<int>(type: "int", nullable: true),
                    FromMemberName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    ToMemberName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    ToMemberPhone = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ReviewedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ReviewedByName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    ReviewedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    AdminNote = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SubscriptionTransferRequests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SubscriptionTransferRequests_MemberSubscriptions_SubscriptionId",
                        column: x => x.SubscriptionId,
                        principalTable: "MemberSubscriptions",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_SubscriptionTransferRequests_Members_FromMemberId",
                        column: x => x.FromMemberId,
                        principalTable: "Members",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_SubscriptionTransferRequests_Members_ToMemberId",
                        column: x => x.ToMemberId,
                        principalTable: "Members",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "DiscountRedemptions",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    DiscountCodeId = table.Column<int>(type: "int", nullable: false),
                    OrderId = table.Column<int>(type: "int", nullable: false),
                    MemberId = table.Column<int>(type: "int", nullable: true),
                    RedeemedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CodeSnapshot = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    DiscountAmount = table.Column<decimal>(type: "decimal(18,0)", nullable: false),
                    RedeemedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ReversedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DiscountRedemptions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DiscountRedemptions_DiscountCodes_DiscountCodeId",
                        column: x => x.DiscountCodeId,
                        principalTable: "DiscountCodes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DiscountRedemptions_Members_MemberId",
                        column: x => x.MemberId,
                        principalTable: "Members",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_DiscountRedemptions_Orders_OrderId",
                        column: x => x.OrderId,
                        principalTable: "Orders",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_Orders_DiscountCodeId",
                table: "Orders",
                column: "DiscountCodeId");

            migrationBuilder.CreateIndex(
                name: "IX_DiscountCodes_Code",
                table: "DiscountCodes",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DiscountCodes_IsActive_StartsAt_EndsAt",
                table: "DiscountCodes",
                columns: new[] { "IsActive", "StartsAt", "EndsAt" });

            migrationBuilder.CreateIndex(
                name: "IX_DiscountRedemptions_DiscountCodeId_MemberId_ReversedAt",
                table: "DiscountRedemptions",
                columns: new[] { "DiscountCodeId", "MemberId", "ReversedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_DiscountRedemptions_MemberId",
                table: "DiscountRedemptions",
                column: "MemberId");

            migrationBuilder.CreateIndex(
                name: "IX_DiscountRedemptions_OrderId",
                table: "DiscountRedemptions",
                column: "OrderId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FinancialEntries_CreatedByUserId_CreatedAt",
                table: "FinancialEntries",
                columns: new[] { "CreatedByUserId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_FinancialEntries_Status_Type_OccurredAt",
                table: "FinancialEntries",
                columns: new[] { "Status", "Type", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_InventoryMovements_ProductId_CreatedAt",
                table: "InventoryMovements",
                columns: new[] { "ProductId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_InventoryMovements_ReferenceKey",
                table: "InventoryMovements",
                column: "ReferenceKey",
                unique: true,
                filter: "[ReferenceKey] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionTransferRequests_FromMemberId_Status",
                table: "SubscriptionTransferRequests",
                columns: new[] { "FromMemberId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionTransferRequests_SubscriptionId_Status",
                table: "SubscriptionTransferRequests",
                columns: new[] { "SubscriptionId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionTransferRequests_ToMemberId",
                table: "SubscriptionTransferRequests",
                column: "ToMemberId");

            migrationBuilder.AddForeignKey(
                name: "FK_Orders_DiscountCodes_DiscountCodeId",
                table: "Orders",
                column: "DiscountCodeId",
                principalTable: "DiscountCodes",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            // Preserve existing order totals while populating the new subtotal column.
            migrationBuilder.Sql("UPDATE [Orders] SET [SubtotalAmount] = [TotalAmount] WHERE [SubtotalAmount] = 0;");

            // Start the inventory history at the stock already on hand; no product quantity is changed.
            migrationBuilder.Sql("""
                INSERT INTO [InventoryMovements]
                    ([ProductId], [ProductName], [Type], [QuantityDelta], [QuantityBefore], [QuantityAfter], [Reason], [ReferenceKey], [CreatedAt])
                SELECT p.[Id], p.[Name], 0, p.[Stock], 0, p.[Stock],
                       N'Số tồn hiện tại trước khi bật sổ kho.',
                       CONCAT('migration:opening:', p.[Id]), DATEADD(hour, 7, SYSUTCDATETIME())
                FROM [Products] p;
                """);

            // Retire the old Identity role without deleting users or their profiles.
            migrationBuilder.Sql("""
                DECLARE @StaffRoleId nvarchar(450) = (SELECT TOP (1) [Id] FROM [AspNetRoles] WHERE [NormalizedName] = N'STAFF');
                IF @StaffRoleId IS NULL
                BEGIN
                    SET @StaffRoleId = CONVERT(nvarchar(450), NEWID());
                    INSERT INTO [AspNetRoles] ([Id], [Name], [NormalizedName], [ConcurrencyStamp])
                    VALUES (@StaffRoleId, N'Staff', N'STAFF', CONVERT(nvarchar(36), NEWID()));
                END;

                DECLARE @HlvRoleId nvarchar(450) = (SELECT TOP (1) [Id] FROM [AspNetRoles] WHERE [NormalizedName] = N'HLV');
                DECLARE @ConvertedUsers TABLE ([UserId] nvarchar(450) PRIMARY KEY);
                IF @HlvRoleId IS NOT NULL
                BEGIN
                    INSERT INTO @ConvertedUsers ([UserId])
                    SELECT [UserId] FROM [AspNetUserRoles] WHERE [RoleId] = @HlvRoleId;

                    DELETE hlv FROM [AspNetUserRoles] hlv
                    INNER JOIN [AspNetUserRoles] staff ON staff.[UserId] = hlv.[UserId] AND staff.[RoleId] = @StaffRoleId
                    WHERE hlv.[RoleId] = @HlvRoleId;

                    UPDATE [AspNetUserRoles] SET [RoleId] = @StaffRoleId WHERE [RoleId] = @HlvRoleId;
                    DELETE staffRole FROM [AspNetUserRoles] staffRole
                    INNER JOIN [AspNetUserRoles] adminRole ON adminRole.[UserId] = staffRole.[UserId]
                    WHERE staffRole.[RoleId] = @StaffRoleId AND adminRole.[RoleId] IN
                        (SELECT [Id] FROM [AspNetRoles] WHERE [NormalizedName] = N'ADMIN');
                    DELETE memberRole FROM [AspNetUserRoles] memberRole
                    INNER JOIN @ConvertedUsers converted ON converted.[UserId] = memberRole.[UserId]
                    WHERE memberRole.[RoleId] IN
                        (SELECT [Id] FROM [AspNetRoles] WHERE [NormalizedName] = N'MEMBER');
                    UPDATE [AspNetUserClaims] SET [ClaimValue] = N'Staff'
                    WHERE [ClaimType] = N'role' AND [ClaimValue] = N'HLV'
                      AND [UserId] IN (SELECT [UserId] FROM @ConvertedUsers);
                    UPDATE [AspNetRoleClaims] SET [RoleId] = @StaffRoleId WHERE [RoleId] = @HlvRoleId;
                    DELETE FROM [AspNetRoles] WHERE [Id] = @HlvRoleId;
                END;

                UPDATE staffPermission SET [IsEnabled] = 1
                FROM [RolePermissions] staffPermission
                INNER JOIN [RolePermissions] hlvPermission ON hlvPermission.[PermissionKey] = staffPermission.[PermissionKey]
                WHERE staffPermission.[RoleName] = N'Staff' AND hlvPermission.[RoleName] = N'HLV'
                  AND hlvPermission.[IsEnabled] = 1;
                INSERT INTO [RolePermissions] ([RoleName], [PermissionKey], [IsEnabled])
                SELECT N'Staff', hlvPermission.[PermissionKey], hlvPermission.[IsEnabled]
                FROM [RolePermissions] hlvPermission
                WHERE hlvPermission.[RoleName] = N'HLV'
                  AND NOT EXISTS (SELECT 1 FROM [RolePermissions] staffPermission
                    WHERE staffPermission.[RoleName] = N'Staff'
                      AND staffPermission.[PermissionKey] = hlvPermission.[PermissionKey]);
                DELETE FROM [RolePermissions] WHERE [RoleName] = N'HLV';
                UPDATE [AspNetUsers] SET [SecurityStamp] = CONVERT(nvarchar(36), NEWID())
                WHERE [Id] IN (SELECT [UserId] FROM @ConvertedUsers);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Orders_DiscountCodes_DiscountCodeId",
                table: "Orders");

            migrationBuilder.DropTable(
                name: "DiscountRedemptions");

            migrationBuilder.DropTable(
                name: "FinancialEntries");

            migrationBuilder.DropTable(
                name: "InventoryMovements");

            migrationBuilder.DropTable(
                name: "SubscriptionTransferRequests");

            migrationBuilder.DropTable(
                name: "DiscountCodes");

            migrationBuilder.DropIndex(
                name: "IX_Orders_DiscountCodeId",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "DiscountAmount",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "DiscountCodeId",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "DiscountCodeSnapshot",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "SubtotalAmount",
                table: "Orders");
        }
    }
}
