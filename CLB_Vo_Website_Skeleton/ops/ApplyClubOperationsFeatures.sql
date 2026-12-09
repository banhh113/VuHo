BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208224226_AddClubOperationsFeatures'
)
BEGIN
    ALTER TABLE [Orders] ADD [DiscountAmount] decimal(18,0) NOT NULL DEFAULT 0.0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208224226_AddClubOperationsFeatures'
)
BEGIN
    ALTER TABLE [Orders] ADD [DiscountCodeId] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208224226_AddClubOperationsFeatures'
)
BEGIN
    ALTER TABLE [Orders] ADD [DiscountCodeSnapshot] nvarchar(40) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208224226_AddClubOperationsFeatures'
)
BEGIN
    ALTER TABLE [Orders] ADD [SubtotalAmount] decimal(18,0) NOT NULL DEFAULT 0.0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208224226_AddClubOperationsFeatures'
)
BEGIN
    CREATE TABLE [DiscountCodes] (
        [Id] int NOT NULL IDENTITY,
        [Code] nvarchar(40) NOT NULL,
        [Name] nvarchar(200) NOT NULL,
        [Type] int NOT NULL,
        [Value] decimal(18,0) NOT NULL,
        [MinimumOrderAmount] decimal(18,0) NULL,
        [MaximumDiscountAmount] decimal(18,0) NULL,
        [StartsAt] datetime2 NOT NULL,
        [EndsAt] datetime2 NOT NULL,
        [TotalRedemptionLimit] int NULL,
        [PerMemberRedemptionLimit] int NULL,
        [IsActive] bit NOT NULL,
        [CreatedByUserId] nvarchar(450) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_DiscountCodes] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208224226_AddClubOperationsFeatures'
)
BEGIN
    CREATE TABLE [FinancialEntries] (
        [Id] bigint NOT NULL IDENTITY,
        [Type] int NOT NULL,
        [Status] int NOT NULL,
        [Category] nvarchar(80) NOT NULL,
        [Title] nvarchar(500) NOT NULL,
        [Description] nvarchar(2000) NULL,
        [Amount] decimal(18,0) NOT NULL,
        [OccurredAt] datetime2 NOT NULL,
        [ReceiptUrl] nvarchar(500) NULL,
        [CreatedByUserId] nvarchar(450) NOT NULL,
        [CreatedByName] nvarchar(150) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [ReviewedByUserId] nvarchar(450) NULL,
        [ReviewedByName] nvarchar(150) NULL,
        [ReviewedAt] datetime2 NULL,
        [ReviewNote] nvarchar(1000) NULL,
        [RowVersion] rowversion NULL,
        CONSTRAINT [PK_FinancialEntries] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208224226_AddClubOperationsFeatures'
)
BEGIN
    CREATE TABLE [InventoryMovements] (
        [Id] bigint NOT NULL IDENTITY,
        [ProductId] int NULL,
        [ProductName] nvarchar(200) NOT NULL,
        [Type] int NOT NULL,
        [QuantityDelta] int NOT NULL,
        [QuantityBefore] int NOT NULL,
        [QuantityAfter] int NOT NULL,
        [UnitCost] decimal(18,0) NULL,
        [Reason] nvarchar(300) NOT NULL,
        [ReferenceKey] nvarchar(120) NULL,
        [CreatedByUserId] nvarchar(450) NULL,
        [CreatedByName] nvarchar(150) NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_InventoryMovements] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_InventoryMovements_Products_ProductId] FOREIGN KEY ([ProductId]) REFERENCES [Products] ([Id]) ON DELETE SET NULL
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208224226_AddClubOperationsFeatures'
)
BEGIN
    CREATE TABLE [SubscriptionTransferRequests] (
        [Id] bigint NOT NULL IDENTITY,
        [SubscriptionId] int NOT NULL,
        [FromMemberId] int NULL,
        [ToMemberId] int NULL,
        [FromMemberName] nvarchar(150) NOT NULL,
        [ToMemberName] nvarchar(150) NOT NULL,
        [ToMemberPhone] nvarchar(20) NOT NULL,
        [Reason] nvarchar(500) NOT NULL,
        [Status] int NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [ReviewedByUserId] nvarchar(450) NULL,
        [ReviewedByName] nvarchar(150) NULL,
        [ReviewedAt] datetime2 NULL,
        [AdminNote] nvarchar(1000) NULL,
        CONSTRAINT [PK_SubscriptionTransferRequests] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_SubscriptionTransferRequests_MemberSubscriptions_SubscriptionId] FOREIGN KEY ([SubscriptionId]) REFERENCES [MemberSubscriptions] ([Id]),
        CONSTRAINT [FK_SubscriptionTransferRequests_Members_FromMemberId] FOREIGN KEY ([FromMemberId]) REFERENCES [Members] ([Id]),
        CONSTRAINT [FK_SubscriptionTransferRequests_Members_ToMemberId] FOREIGN KEY ([ToMemberId]) REFERENCES [Members] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208224226_AddClubOperationsFeatures'
)
BEGIN
    CREATE TABLE [DiscountRedemptions] (
        [Id] bigint NOT NULL IDENTITY,
        [DiscountCodeId] int NOT NULL,
        [OrderId] int NOT NULL,
        [MemberId] int NULL,
        [RedeemedByUserId] nvarchar(450) NOT NULL,
        [CodeSnapshot] nvarchar(40) NOT NULL,
        [DiscountAmount] decimal(18,0) NOT NULL,
        [RedeemedAt] datetime2 NOT NULL,
        [ReversedAt] datetime2 NULL,
        CONSTRAINT [PK_DiscountRedemptions] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_DiscountRedemptions_DiscountCodes_DiscountCodeId] FOREIGN KEY ([DiscountCodeId]) REFERENCES [DiscountCodes] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_DiscountRedemptions_Members_MemberId] FOREIGN KEY ([MemberId]) REFERENCES [Members] ([Id]) ON DELETE SET NULL,
        CONSTRAINT [FK_DiscountRedemptions_Orders_OrderId] FOREIGN KEY ([OrderId]) REFERENCES [Orders] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208224226_AddClubOperationsFeatures'
)
BEGIN
    CREATE INDEX [IX_Orders_DiscountCodeId] ON [Orders] ([DiscountCodeId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208224226_AddClubOperationsFeatures'
)
BEGIN
    CREATE UNIQUE INDEX [IX_DiscountCodes_Code] ON [DiscountCodes] ([Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208224226_AddClubOperationsFeatures'
)
BEGIN
    CREATE INDEX [IX_DiscountCodes_IsActive_StartsAt_EndsAt] ON [DiscountCodes] ([IsActive], [StartsAt], [EndsAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208224226_AddClubOperationsFeatures'
)
BEGIN
    CREATE INDEX [IX_DiscountRedemptions_DiscountCodeId_MemberId_ReversedAt] ON [DiscountRedemptions] ([DiscountCodeId], [MemberId], [ReversedAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208224226_AddClubOperationsFeatures'
)
BEGIN
    CREATE INDEX [IX_DiscountRedemptions_MemberId] ON [DiscountRedemptions] ([MemberId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208224226_AddClubOperationsFeatures'
)
BEGIN
    CREATE UNIQUE INDEX [IX_DiscountRedemptions_OrderId] ON [DiscountRedemptions] ([OrderId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208224226_AddClubOperationsFeatures'
)
BEGIN
    CREATE INDEX [IX_FinancialEntries_CreatedByUserId_CreatedAt] ON [FinancialEntries] ([CreatedByUserId], [CreatedAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208224226_AddClubOperationsFeatures'
)
BEGIN
    CREATE INDEX [IX_FinancialEntries_Status_Type_OccurredAt] ON [FinancialEntries] ([Status], [Type], [OccurredAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208224226_AddClubOperationsFeatures'
)
BEGIN
    CREATE INDEX [IX_InventoryMovements_ProductId_CreatedAt] ON [InventoryMovements] ([ProductId], [CreatedAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208224226_AddClubOperationsFeatures'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_InventoryMovements_ReferenceKey] ON [InventoryMovements] ([ReferenceKey]) WHERE [ReferenceKey] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208224226_AddClubOperationsFeatures'
)
BEGIN
    CREATE INDEX [IX_SubscriptionTransferRequests_FromMemberId_Status] ON [SubscriptionTransferRequests] ([FromMemberId], [Status]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208224226_AddClubOperationsFeatures'
)
BEGIN
    CREATE INDEX [IX_SubscriptionTransferRequests_SubscriptionId_Status] ON [SubscriptionTransferRequests] ([SubscriptionId], [Status]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208224226_AddClubOperationsFeatures'
)
BEGIN
    CREATE INDEX [IX_SubscriptionTransferRequests_ToMemberId] ON [SubscriptionTransferRequests] ([ToMemberId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208224226_AddClubOperationsFeatures'
)
BEGIN
    ALTER TABLE [Orders] ADD CONSTRAINT [FK_Orders_DiscountCodes_DiscountCodeId] FOREIGN KEY ([DiscountCodeId]) REFERENCES [DiscountCodes] ([Id]) ON DELETE SET NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208224226_AddClubOperationsFeatures'
)
BEGIN
    UPDATE [Orders] SET [SubtotalAmount] = [TotalAmount] WHERE [SubtotalAmount] = 0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208224226_AddClubOperationsFeatures'
)
BEGIN
    INSERT INTO [InventoryMovements]
        ([ProductId], [ProductName], [Type], [QuantityDelta], [QuantityBefore], [QuantityAfter], [Reason], [ReferenceKey], [CreatedAt])
    SELECT p.[Id], p.[Name], 0, p.[Stock], 0, p.[Stock],
           N'Số tồn hiện tại trước khi bật sổ kho.',
           CONCAT('migration:opening:', p.[Id]), DATEADD(hour, 7, SYSUTCDATETIME())
    FROM [Products] p;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208224226_AddClubOperationsFeatures'
)
BEGIN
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
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208224226_AddClubOperationsFeatures'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261208224226_AddClubOperationsFeatures', N'10.0.12');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208230307_AddOperationalReportingFields'
)
BEGIN
    ALTER TABLE [Products] ADD [MinimumStock] int NOT NULL DEFAULT 5;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208230307_AddOperationalReportingFields'
)
BEGIN
    ALTER TABLE [Products] ADD [UnitName] nvarchar(30) NOT NULL DEFAULT N'cái';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208230307_AddOperationalReportingFields'
)
BEGIN
    ALTER TABLE [PauseRequests] ADD [ReviewedAt] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208230307_AddOperationalReportingFields'
)
BEGIN
    ALTER TABLE [PauseRequests] ADD [ReviewedByName] nvarchar(150) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208230307_AddOperationalReportingFields'
)
BEGIN
    ALTER TABLE [PauseRequests] ADD [ReviewedByUserId] nvarchar(450) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208230307_AddOperationalReportingFields'
)
BEGIN
    ALTER TABLE [InventoryMovements] ADD [SupplierName] nvarchar(150) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208230307_AddOperationalReportingFields'
)
BEGIN
    DECLARE @var nvarchar(max);
    SELECT @var = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[DiscountRedemptions]') AND [c].[name] = N'RedeemedAt');
    IF @var IS NOT NULL EXEC(N'ALTER TABLE [DiscountRedemptions] DROP CONSTRAINT ' + @var + ';');
    ALTER TABLE [DiscountRedemptions] ALTER COLUMN [RedeemedAt] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208230307_AddOperationalReportingFields'
)
BEGIN
    ALTER TABLE [DiscountRedemptions] ADD [ReservedAt] datetime2 NOT NULL DEFAULT (DATEADD(hour, 7, SYSUTCDATETIME()));
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208230307_AddOperationalReportingFields'
)
BEGIN
    ALTER TABLE [DiscountRedemptions] ADD [Status] int NOT NULL DEFAULT 0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208230307_AddOperationalReportingFields'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261208230307_AddOperationalReportingFields', N'10.0.12');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208231500_AddOrderPaidTimestamp'
)
BEGIN
    ALTER TABLE [Orders] ADD [PaidAt] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208231500_AddOrderPaidTimestamp'
)
BEGIN
    UPDATE [Orders] SET [PaidAt] = [CreatedAt] WHERE [Status] IN (1, 2) AND [PaidAt] IS NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208231500_AddOrderPaidTimestamp'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261208231500_AddOrderPaidTimestamp', N'10.0.12');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209094300_AddPackagePaymentRefundWorkflow'
)
BEGIN
    ALTER TABLE [PackagePayments] ADD [RefundReason] nvarchar(500) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209094300_AddPackagePaymentRefundWorkflow'
)
BEGIN
    ALTER TABLE [PackagePayments] ADD [RefundRequestedAt] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209094300_AddPackagePaymentRefundWorkflow'
)
BEGIN
    ALTER TABLE [PackagePayments] ADD [RefundReviewedAt] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209094300_AddPackagePaymentRefundWorkflow'
)
BEGIN
    ALTER TABLE [PackagePayments] ADD [RefundReviewedByName] nvarchar(150) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209094300_AddPackagePaymentRefundWorkflow'
)
BEGIN
    ALTER TABLE [PackagePayments] ADD [RefundReviewedByUserId] nvarchar(450) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209094300_AddPackagePaymentRefundWorkflow'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261209094300_AddPackagePaymentRefundWorkflow', N'10.0.12');
END;

COMMIT;
GO

