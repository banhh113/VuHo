IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002202626_InitialCreate'
)
BEGIN
    CREATE TABLE [Achievements] (
        [Id] int NOT NULL IDENTITY,
        [Title] nvarchar(max) NOT NULL,
        [Competition] nvarchar(max) NOT NULL,
        [Medal] nvarchar(max) NOT NULL,
        [Year] int NOT NULL,
        CONSTRAINT [PK_Achievements] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002202626_InitialCreate'
)
BEGIN
    CREATE TABLE [ClubInfos] (
        [Id] int NOT NULL IDENTITY,
        [Name] nvarchar(max) NOT NULL,
        [Description] nvarchar(max) NOT NULL,
        [Address] nvarchar(max) NOT NULL,
        [Phone] nvarchar(max) NOT NULL,
        [Email] nvarchar(max) NOT NULL,
        CONSTRAINT [PK_ClubInfos] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002202626_InitialCreate'
)
BEGIN
    CREATE TABLE [Events] (
        [Id] int NOT NULL IDENTITY,
        [Title] nvarchar(max) NOT NULL,
        [EventDate] datetime2 NOT NULL,
        [Location] nvarchar(max) NOT NULL,
        [Description] nvarchar(max) NOT NULL,
        [ImageUrl] nvarchar(max) NULL,
        CONSTRAINT [PK_Events] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002202626_InitialCreate'
)
BEGIN
    CREATE TABLE [GalleryImages] (
        [Id] int NOT NULL IDENTITY,
        [Title] nvarchar(max) NOT NULL,
        [ImageUrl] nvarchar(max) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_GalleryImages] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002202626_InitialCreate'
)
BEGIN
    CREATE TABLE [Members] (
        [Id] int NOT NULL IDENTITY,
        [FullName] nvarchar(max) NOT NULL,
        [Role] nvarchar(max) NOT NULL,
        [AvatarUrl] nvarchar(max) NULL,
        [Description] nvarchar(max) NOT NULL,
        CONSTRAINT [PK_Members] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002202626_InitialCreate'
)
BEGIN
    CREATE TABLE [Posts] (
        [Id] int NOT NULL IDENTITY,
        [Title] nvarchar(max) NOT NULL,
        [Content] nvarchar(max) NOT NULL,
        [ImageUrl] nvarchar(max) NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_Posts] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002202626_InitialCreate'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261002202626_InitialCreate', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002212429_AddIdentity'
)
BEGIN
    CREATE TABLE [AspNetRoles] (
        [Id] nvarchar(450) NOT NULL,
        [Name] nvarchar(256) NULL,
        [NormalizedName] nvarchar(256) NULL,
        [ConcurrencyStamp] nvarchar(max) NULL,
        CONSTRAINT [PK_AspNetRoles] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002212429_AddIdentity'
)
BEGIN
    CREATE TABLE [AspNetUsers] (
        [Id] nvarchar(450) NOT NULL,
        [UserName] nvarchar(256) NULL,
        [NormalizedUserName] nvarchar(256) NULL,
        [Email] nvarchar(256) NULL,
        [NormalizedEmail] nvarchar(256) NULL,
        [EmailConfirmed] bit NOT NULL,
        [PasswordHash] nvarchar(max) NULL,
        [SecurityStamp] nvarchar(max) NULL,
        [ConcurrencyStamp] nvarchar(max) NULL,
        [PhoneNumber] nvarchar(max) NULL,
        [PhoneNumberConfirmed] bit NOT NULL,
        [TwoFactorEnabled] bit NOT NULL,
        [LockoutEnd] datetimeoffset NULL,
        [LockoutEnabled] bit NOT NULL,
        [AccessFailedCount] int NOT NULL,
        CONSTRAINT [PK_AspNetUsers] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002212429_AddIdentity'
)
BEGIN
    CREATE TABLE [AspNetRoleClaims] (
        [Id] int NOT NULL IDENTITY,
        [RoleId] nvarchar(450) NOT NULL,
        [ClaimType] nvarchar(max) NULL,
        [ClaimValue] nvarchar(max) NULL,
        CONSTRAINT [PK_AspNetRoleClaims] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AspNetRoleClaims_AspNetRoles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [AspNetRoles] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002212429_AddIdentity'
)
BEGIN
    CREATE TABLE [AspNetUserClaims] (
        [Id] int NOT NULL IDENTITY,
        [UserId] nvarchar(450) NOT NULL,
        [ClaimType] nvarchar(max) NULL,
        [ClaimValue] nvarchar(max) NULL,
        CONSTRAINT [PK_AspNetUserClaims] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AspNetUserClaims_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002212429_AddIdentity'
)
BEGIN
    CREATE TABLE [AspNetUserLogins] (
        [LoginProvider] nvarchar(450) NOT NULL,
        [ProviderKey] nvarchar(450) NOT NULL,
        [ProviderDisplayName] nvarchar(max) NULL,
        [UserId] nvarchar(450) NOT NULL,
        CONSTRAINT [PK_AspNetUserLogins] PRIMARY KEY ([LoginProvider], [ProviderKey]),
        CONSTRAINT [FK_AspNetUserLogins_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002212429_AddIdentity'
)
BEGIN
    CREATE TABLE [AspNetUserRoles] (
        [UserId] nvarchar(450) NOT NULL,
        [RoleId] nvarchar(450) NOT NULL,
        CONSTRAINT [PK_AspNetUserRoles] PRIMARY KEY ([UserId], [RoleId]),
        CONSTRAINT [FK_AspNetUserRoles_AspNetRoles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [AspNetRoles] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_AspNetUserRoles_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002212429_AddIdentity'
)
BEGIN
    CREATE TABLE [AspNetUserTokens] (
        [UserId] nvarchar(450) NOT NULL,
        [LoginProvider] nvarchar(450) NOT NULL,
        [Name] nvarchar(450) NOT NULL,
        [Value] nvarchar(max) NULL,
        CONSTRAINT [PK_AspNetUserTokens] PRIMARY KEY ([UserId], [LoginProvider], [Name]),
        CONSTRAINT [FK_AspNetUserTokens_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002212429_AddIdentity'
)
BEGIN
    CREATE INDEX [IX_AspNetRoleClaims_RoleId] ON [AspNetRoleClaims] ([RoleId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002212429_AddIdentity'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [RoleNameIndex] ON [AspNetRoles] ([NormalizedName]) WHERE [NormalizedName] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002212429_AddIdentity'
)
BEGIN
    CREATE INDEX [IX_AspNetUserClaims_UserId] ON [AspNetUserClaims] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002212429_AddIdentity'
)
BEGIN
    CREATE INDEX [IX_AspNetUserLogins_UserId] ON [AspNetUserLogins] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002212429_AddIdentity'
)
BEGIN
    CREATE INDEX [IX_AspNetUserRoles_RoleId] ON [AspNetUserRoles] ([RoleId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002212429_AddIdentity'
)
BEGIN
    CREATE INDEX [EmailIndex] ON [AspNetUsers] ([NormalizedEmail]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002212429_AddIdentity'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UserNameIndex] ON [AspNetUsers] ([NormalizedUserName]) WHERE [NormalizedUserName] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002212429_AddIdentity'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261002212429_AddIdentity', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261004211923_AddClubInfoImageUrl'
)
BEGIN
    DECLARE @var nvarchar(max);
    SELECT @var = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[ClubInfos]') AND [c].[name] = N'Phone');
    IF @var IS NOT NULL EXEC(N'ALTER TABLE [ClubInfos] DROP CONSTRAINT ' + @var + ';');
    ALTER TABLE [ClubInfos] ALTER COLUMN [Phone] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261004211923_AddClubInfoImageUrl'
)
BEGIN
    DECLARE @var1 nvarchar(max);
    SELECT @var1 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[ClubInfos]') AND [c].[name] = N'Name');
    IF @var1 IS NOT NULL EXEC(N'ALTER TABLE [ClubInfos] DROP CONSTRAINT ' + @var1 + ';');
    ALTER TABLE [ClubInfos] ALTER COLUMN [Name] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261004211923_AddClubInfoImageUrl'
)
BEGIN
    DECLARE @var2 nvarchar(max);
    SELECT @var2 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[ClubInfos]') AND [c].[name] = N'Email');
    IF @var2 IS NOT NULL EXEC(N'ALTER TABLE [ClubInfos] DROP CONSTRAINT ' + @var2 + ';');
    ALTER TABLE [ClubInfos] ALTER COLUMN [Email] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261004211923_AddClubInfoImageUrl'
)
BEGIN
    DECLARE @var3 nvarchar(max);
    SELECT @var3 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[ClubInfos]') AND [c].[name] = N'Description');
    IF @var3 IS NOT NULL EXEC(N'ALTER TABLE [ClubInfos] DROP CONSTRAINT ' + @var3 + ';');
    ALTER TABLE [ClubInfos] ALTER COLUMN [Description] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261004211923_AddClubInfoImageUrl'
)
BEGIN
    DECLARE @var4 nvarchar(max);
    SELECT @var4 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[ClubInfos]') AND [c].[name] = N'Address');
    IF @var4 IS NOT NULL EXEC(N'ALTER TABLE [ClubInfos] DROP CONSTRAINT ' + @var4 + ';');
    ALTER TABLE [ClubInfos] ALTER COLUMN [Address] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261004211923_AddClubInfoImageUrl'
)
BEGIN
    ALTER TABLE [ClubInfos] ADD [ImageUrl] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261004211923_AddClubInfoImageUrl'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261004211923_AddClubInfoImageUrl', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261004221108_AddOpeningHours'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261004221108_AddOpeningHours', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261004225612_AddOpeningHoursV2'
)
BEGIN
    ALTER TABLE [ClubInfos] ADD [OpeningHours] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261004225612_AddOpeningHoursV2'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261004225612_AddOpeningHoursV2', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261005112741_ExpandClubInfoFields'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261005112741_ExpandClubInfoFields', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261006033936_AddRegistration'
)
BEGIN
    DECLARE @var5 nvarchar(max);
    SELECT @var5 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Members]') AND [c].[name] = N'Description');
    IF @var5 IS NOT NULL EXEC(N'ALTER TABLE [Members] DROP CONSTRAINT ' + @var5 + ';');
    ALTER TABLE [Members] ALTER COLUMN [Description] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261006033936_AddRegistration'
)
BEGIN
    CREATE TABLE [Registrations] (
        [Id] int NOT NULL IDENTITY,
        [FullName] nvarchar(max) NOT NULL,
        [Phone] nvarchar(max) NOT NULL,
        [Email] nvarchar(max) NULL,
        [Age] int NULL,
        [PreferredTime] nvarchar(max) NULL,
        [Message] nvarchar(max) NULL,
        [CreatedAt] datetime2 NOT NULL,
        [IsContacted] bit NOT NULL,
        [AdminNote] nvarchar(max) NULL,
        CONSTRAINT [PK_Registrations] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261006033936_AddRegistration'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261006033936_AddRegistration', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261006123648_AddMapUrls'
)
BEGIN
    ALTER TABLE [ClubInfos] ADD [MapUrl1] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261006123648_AddMapUrls'
)
BEGIN
    ALTER TABLE [ClubInfos] ADD [MapUrl2] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261006123648_AddMapUrls'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261006123648_AddMapUrls', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261006124428_AddClubLocation'
)
BEGIN
    CREATE TABLE [ClubLocations] (
        [Id] int NOT NULL IDENTITY,
        [Name] nvarchar(max) NOT NULL,
        [Address] nvarchar(max) NOT NULL,
        [MapUrl] nvarchar(max) NULL,
        [SortOrder] int NOT NULL,
        [IsActive] bit NOT NULL,
        CONSTRAINT [PK_ClubLocations] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261006124428_AddClubLocation'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261006124428_AddClubLocation', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261006125715_RemoveMapUrls'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261006125715_RemoveMapUrls', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261006140840_AddTimeSlotsV2'
)
BEGIN
    CREATE TABLE [TimeSlots] (
        [Id] int NOT NULL IDENTITY,
        [Name] nvarchar(max) NOT NULL,
        [SortOrder] int NOT NULL,
        [IsActive] bit NOT NULL,
        CONSTRAINT [PK_TimeSlots] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261006140840_AddTimeSlotsV2'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261006140840_AddTimeSlotsV2', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261006184535_UpgradeRegistrationStatus'
)
BEGIN
    ALTER TABLE [Registrations] ADD [ConfirmedAt] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261006184535_UpgradeRegistrationStatus'
)
BEGIN
    ALTER TABLE [Registrations] ADD [ContactedAt] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261006184535_UpgradeRegistrationStatus'
)
BEGIN
    ALTER TABLE [Registrations] ADD [Experience] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261006184535_UpgradeRegistrationStatus'
)
BEGIN
    ALTER TABLE [Registrations] ADD [Status] int NOT NULL DEFAULT 0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261006184535_UpgradeRegistrationStatus'
)
BEGIN
    ALTER TABLE [Registrations] ADD [TrialDate] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261006184535_UpgradeRegistrationStatus'
)
BEGIN
    ALTER TABLE [Registrations] ADD [UpdatedAt] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261006184535_UpgradeRegistrationStatus'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261006184535_UpgradeRegistrationStatus', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261007013151_AddTournamentTables'
)
BEGIN
    CREATE TABLE [Tournaments] (
        [Id] int NOT NULL IDENTITY,
        [Name] nvarchar(200) NOT NULL,
        [Year] int NOT NULL,
        [Location] nvarchar(200) NULL,
        [StartDate] datetime2 NULL,
        [EndDate] datetime2 NULL,
        [Description] nvarchar(2000) NULL,
        [ImageUrl] nvarchar(500) NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_Tournaments] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261007013151_AddTournamentTables'
)
BEGIN
    CREATE TABLE [TournamentResults] (
        [Id] int NOT NULL IDENTITY,
        [TournamentId] int NOT NULL,
        [MemberId] int NULL,
        [MemberName] nvarchar(150) NOT NULL,
        [Medal] nvarchar(50) NOT NULL,
        [Category] nvarchar(100) NULL,
        [Note] nvarchar(500) NULL,
        CONSTRAINT [PK_TournamentResults] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_TournamentResults_Members_MemberId] FOREIGN KEY ([MemberId]) REFERENCES [Members] ([Id]) ON DELETE SET NULL,
        CONSTRAINT [FK_TournamentResults_Tournaments_TournamentId] FOREIGN KEY ([TournamentId]) REFERENCES [Tournaments] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261007013151_AddTournamentTables'
)
BEGIN
    CREATE INDEX [IX_TournamentResults_MemberId] ON [TournamentResults] ([MemberId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261007013151_AddTournamentTables'
)
BEGIN
    CREATE INDEX [IX_TournamentResults_TournamentId] ON [TournamentResults] ([TournamentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261007013151_AddTournamentTables'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261007013151_AddTournamentTables', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261007020050_TournamentNameNullable'
)
BEGIN
    DECLARE @var6 nvarchar(max);
    SELECT @var6 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[TournamentResults]') AND [c].[name] = N'TournamentId');
    IF @var6 IS NOT NULL EXEC(N'ALTER TABLE [TournamentResults] DROP CONSTRAINT ' + @var6 + ';');
    ALTER TABLE [TournamentResults] ALTER COLUMN [TournamentId] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261007020050_TournamentNameNullable'
)
BEGIN
    ALTER TABLE [TournamentResults] ADD [TournamentNameText] nvarchar(200) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261007020050_TournamentNameNullable'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261007020050_TournamentNameNullable', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261007023617_AddMemberCategory'
)
BEGIN
    DECLARE @var7 nvarchar(max);
    SELECT @var7 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Members]') AND [c].[name] = N'Role');
    IF @var7 IS NOT NULL EXEC(N'ALTER TABLE [Members] DROP CONSTRAINT ' + @var7 + ';');
    ALTER TABLE [Members] ALTER COLUMN [Role] nvarchar(100) NOT NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261007023617_AddMemberCategory'
)
BEGIN
    DECLARE @var8 nvarchar(max);
    SELECT @var8 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Members]') AND [c].[name] = N'FullName');
    IF @var8 IS NOT NULL EXEC(N'ALTER TABLE [Members] DROP CONSTRAINT ' + @var8 + ';');
    ALTER TABLE [Members] ALTER COLUMN [FullName] nvarchar(150) NOT NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261007023617_AddMemberCategory'
)
BEGIN
    ALTER TABLE [Members] ADD [Category] nvarchar(50) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261007023617_AddMemberCategory'
)
BEGIN

                    UPDATE Members SET Category = 
                        CASE
                            WHEN Role LIKE N'%Huấn luyện%' 
                              OR Role LIKE N'%HLV%' 
                              OR Role LIKE N'%Coach%' 
                              OR Role LIKE N'%Trợ giảng%' 
                              OR Role LIKE N'%Giáo viên%'
                                THEN N'HLV'
                            WHEN Description LIKE N'%Kickboxing%' 
                              OR Role LIKE N'%Kickboxing%'
                                THEN N'Kickboxing'
                            WHEN Description LIKE N'%Boxing%' 
                              OR Role LIKE N'%Boxing%'
                                THEN N'Boxing'
                            ELSE N'Boxing'
                        END
                    WHERE Category IS NULL
                
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261007023617_AddMemberCategory'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261007023617_AddMemberCategory', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261008191058_AddSocialLinks'
)
BEGIN
    CREATE TABLE [SocialLinks] (
        [Id] int NOT NULL IDENTITY,
        [Platform] nvarchar(50) NOT NULL,
        [Url] nvarchar(500) NOT NULL,
        [DisplayName] nvarchar(100) NULL,
        [SortOrder] int NOT NULL,
        [IsActive] bit NOT NULL,
        CONSTRAINT [PK_SocialLinks] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261008191058_AddSocialLinks'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261008191058_AddSocialLinks', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113030851_AddRegistrationCode'
)
BEGIN
    ALTER TABLE [Registrations] ADD [RegistrationCode] nvarchar(max) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261113030851_AddRegistrationCode'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261113030851_AddRegistrationCode', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115201236_AddUserIdToMember'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261115201236_AddUserIdToMember', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115202636_SyncDatabaseSchema'
)
BEGIN
    ALTER TABLE [Members] ADD [UserId] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115202636_SyncDatabaseSchema'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261115202636_SyncDatabaseSchema', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128165833_AddShopTables'
)
BEGIN
    CREATE TABLE [Orders] (
        [Id] int NOT NULL IDENTITY,
        [MemberId] int NULL,
        [CreatedByUserId] nvarchar(max) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [Status] int NOT NULL,
        [TotalAmount] decimal(18,0) NOT NULL,
        [PaymentMethod] nvarchar(50) NOT NULL,
        [Note] nvarchar(500) NULL,
        CONSTRAINT [PK_Orders] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Orders_Members_MemberId] FOREIGN KEY ([MemberId]) REFERENCES [Members] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128165833_AddShopTables'
)
BEGIN
    CREATE TABLE [ProductCategories] (
        [Id] int NOT NULL IDENTITY,
        [Name] nvarchar(150) NOT NULL,
        [IsActive] bit NOT NULL,
        [SortOrder] int NOT NULL,
        CONSTRAINT [PK_ProductCategories] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128165833_AddShopTables'
)
BEGIN
    CREATE TABLE [Products] (
        [Id] int NOT NULL IDENTITY,
        [CategoryId] int NOT NULL,
        [Name] nvarchar(200) NOT NULL,
        [Description] nvarchar(1000) NULL,
        [Price] decimal(18,0) NOT NULL,
        [Stock] int NOT NULL,
        [ImageUrl] nvarchar(500) NULL,
        [IsActive] bit NOT NULL,
        [RowVersion] rowversion NULL,
        CONSTRAINT [PK_Products] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Products_ProductCategories_CategoryId] FOREIGN KEY ([CategoryId]) REFERENCES [ProductCategories] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128165833_AddShopTables'
)
BEGIN
    CREATE TABLE [OrderItems] (
        [Id] int NOT NULL IDENTITY,
        [OrderId] int NOT NULL,
        [ProductId] int NOT NULL,
        [ProductName] nvarchar(200) NOT NULL,
        [UnitPrice] decimal(18,0) NOT NULL,
        [Quantity] int NOT NULL,
        CONSTRAINT [PK_OrderItems] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_OrderItems_Orders_OrderId] FOREIGN KEY ([OrderId]) REFERENCES [Orders] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_OrderItems_Products_ProductId] FOREIGN KEY ([ProductId]) REFERENCES [Products] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128165833_AddShopTables'
)
BEGIN
    CREATE INDEX [IX_OrderItems_OrderId] ON [OrderItems] ([OrderId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128165833_AddShopTables'
)
BEGIN
    CREATE INDEX [IX_OrderItems_ProductId] ON [OrderItems] ([ProductId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128165833_AddShopTables'
)
BEGIN
    CREATE INDEX [IX_Orders_MemberId] ON [Orders] ([MemberId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128165833_AddShopTables'
)
BEGIN
    CREATE INDEX [IX_Products_CategoryId] ON [Products] ([CategoryId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128165833_AddShopTables'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261128165833_AddShopTables', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128173443_AddTrainingPackages'
)
BEGIN
    CREATE TABLE [TrainingPackages] (
        [Id] int NOT NULL IDENTITY,
        [Name] nvarchar(200) NOT NULL,
        [SessionsPerWeek] nvarchar(100) NULL,
        [PricePerMonth] decimal(18,0) NOT NULL,
        [Benefits] nvarchar(max) NULL,
        [Bonus3Months] nvarchar(max) NULL,
        [Bonus6Months] nvarchar(max) NULL,
        [Bonus12Months] nvarchar(max) NULL,
        [IsActive] bit NOT NULL,
        [SortOrder] int NOT NULL,
        CONSTRAINT [PK_TrainingPackages] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128173443_AddTrainingPackages'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261128173443_AddTrainingPackages', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128174607_AddNotificationTable'
)
BEGIN
    CREATE TABLE [Notifications] (
        [Id] int NOT NULL IDENTITY,
        [UserId] nvarchar(max) NULL,
        [Title] nvarchar(200) NOT NULL,
        [Body] nvarchar(1000) NOT NULL,
        [Url] nvarchar(500) NULL,
        [IsRead] bit NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_Notifications] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128174607_AddNotificationTable'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261128174607_AddNotificationTable', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128180422_AddBookingAndAttendance'
)
BEGIN
    CREATE TABLE [ClassSchedules] (
        [Id] int NOT NULL IDENTITY,
        [Name] nvarchar(200) NOT NULL,
        [DayOfWeek] int NOT NULL,
        [StartTime] time NOT NULL,
        [EndTime] time NOT NULL,
        [CoachName] nvarchar(150) NOT NULL,
        [Capacity] int NULL,
        [IsActive] bit NOT NULL,
        CONSTRAINT [PK_ClassSchedules] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128180422_AddBookingAndAttendance'
)
BEGIN
    CREATE TABLE [ClassBookings] (
        [Id] int NOT NULL IDENTITY,
        [ScheduleId] int NOT NULL,
        [MemberId] int NOT NULL,
        [BookingDate] datetime2 NOT NULL,
        [Status] int NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_ClassBookings] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ClassBookings_ClassSchedules_ScheduleId] FOREIGN KEY ([ScheduleId]) REFERENCES [ClassSchedules] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_ClassBookings_Members_MemberId] FOREIGN KEY ([MemberId]) REFERENCES [Members] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128180422_AddBookingAndAttendance'
)
BEGIN
    CREATE TABLE [AttendanceRecords] (
        [Id] int NOT NULL IDENTITY,
        [MemberId] int NOT NULL,
        [BookingId] int NULL,
        [CheckInTime] datetime2 NOT NULL,
        [Note] nvarchar(max) NULL,
        CONSTRAINT [PK_AttendanceRecords] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AttendanceRecords_ClassBookings_BookingId] FOREIGN KEY ([BookingId]) REFERENCES [ClassBookings] ([Id]),
        CONSTRAINT [FK_AttendanceRecords_Members_MemberId] FOREIGN KEY ([MemberId]) REFERENCES [Members] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128180422_AddBookingAndAttendance'
)
BEGIN
    CREATE INDEX [IX_AttendanceRecords_BookingId] ON [AttendanceRecords] ([BookingId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128180422_AddBookingAndAttendance'
)
BEGIN
    CREATE INDEX [IX_AttendanceRecords_MemberId] ON [AttendanceRecords] ([MemberId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128180422_AddBookingAndAttendance'
)
BEGIN
    CREATE INDEX [IX_ClassBookings_MemberId] ON [ClassBookings] ([MemberId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128180422_AddBookingAndAttendance'
)
BEGIN
    CREATE INDEX [IX_ClassBookings_ScheduleId] ON [ClassBookings] ([ScheduleId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128180422_AddBookingAndAttendance'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261128180422_AddBookingAndAttendance', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128181701_AddFeedbackAndProgress'
)
BEGIN
    CREATE TABLE [Feedbacks] (
        [Id] int NOT NULL IDENTITY,
        [MemberId] int NOT NULL,
        [ScheduleId] int NULL,
        [CoachName] nvarchar(max) NULL,
        [Rating] int NOT NULL,
        [Comment] nvarchar(1000) NULL,
        [CreatedAt] datetime2 NOT NULL,
        [Reply] nvarchar(1000) NULL,
        [RepliedBy] nvarchar(max) NULL,
        [RepliedAt] datetime2 NULL,
        CONSTRAINT [PK_Feedbacks] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Feedbacks_ClassSchedules_ScheduleId] FOREIGN KEY ([ScheduleId]) REFERENCES [ClassSchedules] ([Id]),
        CONSTRAINT [FK_Feedbacks_Members_MemberId] FOREIGN KEY ([MemberId]) REFERENCES [Members] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128181701_AddFeedbackAndProgress'
)
BEGIN
    CREATE TABLE [ProgressNotes] (
        [Id] int NOT NULL IDENTITY,
        [MemberId] int NOT NULL,
        [CoachId] nvarchar(max) NOT NULL,
        [CoachName] nvarchar(max) NOT NULL,
        [Date] datetime2 NOT NULL,
        [Note] nvarchar(1000) NOT NULL,
        CONSTRAINT [PK_ProgressNotes] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ProgressNotes_Members_MemberId] FOREIGN KEY ([MemberId]) REFERENCES [Members] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128181701_AddFeedbackAndProgress'
)
BEGIN
    CREATE INDEX [IX_Feedbacks_MemberId] ON [Feedbacks] ([MemberId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128181701_AddFeedbackAndProgress'
)
BEGIN
    CREATE INDEX [IX_Feedbacks_ScheduleId] ON [Feedbacks] ([ScheduleId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128181701_AddFeedbackAndProgress'
)
BEGIN
    CREATE INDEX [IX_ProgressNotes_MemberId] ON [ProgressNotes] ([MemberId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128181701_AddFeedbackAndProgress'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261128181701_AddFeedbackAndProgress', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202031509_AddMemberSubscriptionTable'
)
BEGIN
    CREATE TABLE [MemberSubscriptions] (
        [Id] int NOT NULL IDENTITY,
        [MemberId] int NOT NULL,
        [PackageId] int NOT NULL,
        [StartDate] datetime2 NOT NULL,
        [EndDate] datetime2 NOT NULL,
        [TotalSessions] int NOT NULL,
        [RemainingSessions] int NOT NULL,
        [PriceAtPurchase] decimal(18,0) NOT NULL,
        [Status] int NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_MemberSubscriptions] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_MemberSubscriptions_Members_MemberId] FOREIGN KEY ([MemberId]) REFERENCES [Members] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_MemberSubscriptions_TrainingPackages_PackageId] FOREIGN KEY ([PackageId]) REFERENCES [TrainingPackages] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202031509_AddMemberSubscriptionTable'
)
BEGIN
    CREATE INDEX [IX_MemberSubscriptions_MemberId] ON [MemberSubscriptions] ([MemberId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202031509_AddMemberSubscriptionTable'
)
BEGIN
    CREATE INDEX [IX_MemberSubscriptions_PackageId] ON [MemberSubscriptions] ([PackageId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202031509_AddMemberSubscriptionTable'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261202031509_AddMemberSubscriptionTable', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202032303_UpdateAttendanceRecordWithSubscription'
)
BEGIN
    ALTER TABLE [AttendanceRecords] ADD [MemberSubscriptionId] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202032303_UpdateAttendanceRecordWithSubscription'
)
BEGIN
    CREATE INDEX [IX_AttendanceRecords_MemberSubscriptionId] ON [AttendanceRecords] ([MemberSubscriptionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202032303_UpdateAttendanceRecordWithSubscription'
)
BEGIN
    ALTER TABLE [AttendanceRecords] ADD CONSTRAINT [FK_AttendanceRecords_MemberSubscriptions_MemberSubscriptionId] FOREIGN KEY ([MemberSubscriptionId]) REFERENCES [MemberSubscriptions] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202032303_UpdateAttendanceRecordWithSubscription'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261202032303_UpdateAttendanceRecordWithSubscription', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202181926_UpgradeRegistrationWorkflow'
)
BEGIN
    ALTER TABLE [MemberSubscriptions] DROP CONSTRAINT [FK_MemberSubscriptions_TrainingPackages_PackageId];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202181926_UpgradeRegistrationWorkflow'
)
BEGIN
    ALTER TABLE [Registrations] ADD [ConvertedMemberId] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202181926_UpgradeRegistrationWorkflow'
)
BEGIN
    ALTER TABLE [Registrations] ADD [HandledBy] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202181926_UpgradeRegistrationWorkflow'
)
BEGIN
    ALTER TABLE [MemberSubscriptions] ADD CONSTRAINT [FK_MemberSubscriptions_TrainingPackages_PackageId] FOREIGN KEY ([PackageId]) REFERENCES [TrainingPackages] ([Id]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202181926_UpgradeRegistrationWorkflow'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261202181926_UpgradeRegistrationWorkflow', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204023902_AddPauseRequestTable'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261204023902_AddPauseRequestTable', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204034840_AddBankAccountsAndPackagePayments'
)
BEGIN
    CREATE TABLE [BankAccounts] (
        [Id] int NOT NULL IDENTITY,
        [BankCode] nvarchar(20) NOT NULL,
        [BankName] nvarchar(100) NOT NULL,
        [AccountNumber] nvarchar(50) NOT NULL,
        [AccountName] nvarchar(150) NOT NULL,
        [IsActive] bit NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_BankAccounts] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204034840_AddBankAccountsAndPackagePayments'
)
BEGIN
    CREATE TABLE [PackagePayments] (
        [Id] int NOT NULL IDENTITY,
        [MemberId] int NULL,
        [PackageId] int NULL,
        [MemberName] nvarchar(150) NOT NULL,
        [PackageName] nvarchar(200) NOT NULL,
        [Amount] decimal(18,0) NOT NULL,
        [ReferenceCode] nvarchar(20) NOT NULL,
        [BankCode] nvarchar(20) NOT NULL,
        [BankName] nvarchar(100) NOT NULL,
        [AccountNumber] nvarchar(50) NOT NULL,
        [AccountName] nvarchar(150) NOT NULL,
        [Status] int NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [SubmittedAt] datetime2 NULL,
        [ReviewedAt] datetime2 NULL,
        [AdminNote] nvarchar(500) NULL,
        CONSTRAINT [PK_PackagePayments] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_PackagePayments_Members_MemberId] FOREIGN KEY ([MemberId]) REFERENCES [Members] ([Id]) ON DELETE SET NULL,
        CONSTRAINT [FK_PackagePayments_TrainingPackages_PackageId] FOREIGN KEY ([PackageId]) REFERENCES [TrainingPackages] ([Id]) ON DELETE SET NULL
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204034840_AddBankAccountsAndPackagePayments'
)
BEGIN
    CREATE TABLE [PauseRequests] (
        [Id] int NOT NULL IDENTITY,
        [MemberId] int NOT NULL,
        [MemberSubscriptionId] int NOT NULL,
        [StartDate] datetime2 NOT NULL,
        [EndDate] datetime2 NOT NULL,
        [Reason] nvarchar(500) NOT NULL,
        [Status] int NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [AdminNote] nvarchar(max) NULL,
        CONSTRAINT [PK_PauseRequests] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_PauseRequests_MemberSubscriptions_MemberSubscriptionId] FOREIGN KEY ([MemberSubscriptionId]) REFERENCES [MemberSubscriptions] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_PauseRequests_Members_MemberId] FOREIGN KEY ([MemberId]) REFERENCES [Members] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204034840_AddBankAccountsAndPackagePayments'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_BankAccounts_IsActive] ON [BankAccounts] ([IsActive]) WHERE [IsActive] = 1');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204034840_AddBankAccountsAndPackagePayments'
)
BEGIN
    CREATE INDEX [IX_PackagePayments_MemberId] ON [PackagePayments] ([MemberId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204034840_AddBankAccountsAndPackagePayments'
)
BEGIN
    CREATE INDEX [IX_PackagePayments_PackageId] ON [PackagePayments] ([PackageId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204034840_AddBankAccountsAndPackagePayments'
)
BEGIN
    CREATE UNIQUE INDEX [IX_PackagePayments_ReferenceCode] ON [PackagePayments] ([ReferenceCode]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204034840_AddBankAccountsAndPackagePayments'
)
BEGIN
    CREATE INDEX [IX_PauseRequests_MemberId] ON [PauseRequests] ([MemberId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204034840_AddBankAccountsAndPackagePayments'
)
BEGIN
    CREATE INDEX [IX_PauseRequests_MemberSubscriptionId] ON [PauseRequests] ([MemberSubscriptionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204034840_AddBankAccountsAndPackagePayments'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261204034840_AddBankAccountsAndPackagePayments', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204201111_AddRolePermissions'
)
BEGIN
    CREATE TABLE [RolePermissions] (
        [RoleName] nvarchar(256) NOT NULL,
        [PermissionKey] nvarchar(80) NOT NULL,
        [IsEnabled] bit NOT NULL,
        CONSTRAINT [PK_RolePermissions] PRIMARY KEY ([RoleName], [PermissionKey])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204201111_AddRolePermissions'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261204201111_AddRolePermissions', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204202642_AddBankAccountQrImages'
)
BEGIN
    ALTER TABLE [PackagePayments] ADD [QrImageUrl] nvarchar(1000) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204202642_AddBankAccountQrImages'
)
BEGIN
    ALTER TABLE [BankAccounts] ADD [QrImageUrl] nvarchar(1000) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204202642_AddBankAccountQrImages'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261204202642_AddBankAccountQrImages', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204212701_AddAuditLogAndSoftDelete'
)
BEGIN
    ALTER TABLE [Products] ADD [DeletedAt] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204212701_AddAuditLogAndSoftDelete'
)
BEGIN
    ALTER TABLE [Products] ADD [IsDeleted] bit NOT NULL DEFAULT CAST(0 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204212701_AddAuditLogAndSoftDelete'
)
BEGIN
    ALTER TABLE [Members] ADD [DeletedAt] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204212701_AddAuditLogAndSoftDelete'
)
BEGIN
    ALTER TABLE [Members] ADD [IsDeleted] bit NOT NULL DEFAULT CAST(0 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204212701_AddAuditLogAndSoftDelete'
)
BEGIN
    CREATE TABLE [AuditLogs] (
        [Id] bigint NOT NULL IDENTITY,
        [UserId] nvarchar(450) NULL,
        [UserName] nvarchar(256) NULL,
        [Action] nvarchar(100) NOT NULL,
        [EntityType] nvarchar(100) NOT NULL,
        [EntityId] nvarchar(100) NULL,
        [Details] nvarchar(2000) NULL,
        [Ip] nvarchar(45) NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_AuditLogs] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204212701_AddAuditLogAndSoftDelete'
)
BEGIN
    CREATE INDEX [IX_AuditLogs_CreatedAt] ON [AuditLogs] ([CreatedAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204212701_AddAuditLogAndSoftDelete'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261204212701_AddAuditLogAndSoftDelete', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204220000_GrantStaffPaymentManagement'
)
BEGIN
    IF NOT EXISTS (
        SELECT 1
        FROM [RolePermissions]
        WHERE [RoleName] = N'Staff'
          AND [PermissionKey] = N'payment-management'
    )
    BEGIN
        INSERT INTO [RolePermissions] ([RoleName], [PermissionKey], [IsEnabled])
        VALUES (N'Staff', N'payment-management', 1);
    END
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204220000_GrantStaffPaymentManagement'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261204220000_GrantStaffPaymentManagement', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205105219_AddAttendanceQrState'
)
BEGIN
    CREATE TABLE [AttendanceQrStates] (
        [Id] nvarchar(32) NOT NULL,
        [Nonce] nvarchar(64) NOT NULL,
        CONSTRAINT [PK_AttendanceQrStates] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205105219_AddAttendanceQrState'
)
BEGIN
    INSERT INTO [AttendanceQrStates] ([Id], [Nonce])
    VALUES (N'active', LOWER(REPLACE(CONVERT(nvarchar(36), NEWID()), N'-', N'')));
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205105219_AddAttendanceQrState'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261205105219_AddAttendanceQrState', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206210037_AddDataProtectionKeys'
)
BEGIN
    CREATE TABLE [DataProtectionKeys] (
        [Id] int NOT NULL IDENTITY,
        [FriendlyName] nvarchar(max) NULL,
        [Xml] nvarchar(max) NULL,
        CONSTRAINT [PK_DataProtectionKeys] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206210037_AddDataProtectionKeys'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261206210037_AddDataProtectionKeys', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207031612_AddMemberProfileAndConsents'
)
BEGIN
    ALTER TABLE [Members] ADD [Phone] nvarchar(20) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207031612_AddMemberProfileAndConsents'
)
BEGIN
    ALTER TABLE [Members] ADD [ContactEmail] nvarchar(150) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207031612_AddMemberProfileAndConsents'
)
BEGIN
    ALTER TABLE [Members] ADD [DateOfBirth] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207031612_AddMemberProfileAndConsents'
)
BEGIN
    ALTER TABLE [Members] ADD [Gender] nvarchar(30) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207031612_AddMemberProfileAndConsents'
)
BEGIN
    ALTER TABLE [Members] ADD [Address] nvarchar(300) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207031612_AddMemberProfileAndConsents'
)
BEGIN
    ALTER TABLE [Members] ADD [GuardianName] nvarchar(150) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207031612_AddMemberProfileAndConsents'
)
BEGIN
    ALTER TABLE [Members] ADD [GuardianPhone] nvarchar(20) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207031612_AddMemberProfileAndConsents'
)
BEGIN
    ALTER TABLE [Members] ADD [EmergencyContactName] nvarchar(150) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207031612_AddMemberProfileAndConsents'
)
BEGIN
    ALTER TABLE [Members] ADD [EmergencyContactPhone] nvarchar(20) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207031612_AddMemberProfileAndConsents'
)
BEGIN
    ALTER TABLE [Members] ADD [HealthNote] nvarchar(2000) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207031612_AddMemberProfileAndConsents'
)
BEGIN
    ALTER TABLE [Registrations] ADD [DateOfBirth] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207031612_AddMemberProfileAndConsents'
)
BEGIN
    ALTER TABLE [Registrations] ADD [Gender] nvarchar(30) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207031612_AddMemberProfileAndConsents'
)
BEGIN
    ALTER TABLE [Registrations] ADD [Address] nvarchar(300) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207031612_AddMemberProfileAndConsents'
)
BEGIN
    ALTER TABLE [Registrations] ADD [GuardianName] nvarchar(150) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207031612_AddMemberProfileAndConsents'
)
BEGIN
    ALTER TABLE [Registrations] ADD [GuardianPhone] nvarchar(20) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207031612_AddMemberProfileAndConsents'
)
BEGIN
    ALTER TABLE [Registrations] ADD [EmergencyContactName] nvarchar(150) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207031612_AddMemberProfileAndConsents'
)
BEGIN
    ALTER TABLE [Registrations] ADD [EmergencyContactPhone] nvarchar(20) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207031612_AddMemberProfileAndConsents'
)
BEGIN
    ALTER TABLE [Registrations] ADD [HealthNote] nvarchar(2000) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207031612_AddMemberProfileAndConsents'
)
BEGIN
    CREATE TABLE [ConsentRecords] (
        [Id] bigint NOT NULL IDENTITY,
        [ConsentType] nvarchar(40) NOT NULL,
        [PolicyVersion] nvarchar(40) NOT NULL,
        [AcceptedAt] datetime2 NOT NULL,
        [IpAddress] nvarchar(45) NULL,
        [RegistrationId] int NULL,
        [MemberId] int NULL,
        [TransferredFromConsentRecordId] bigint NULL,
        CONSTRAINT [PK_ConsentRecords] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ConsentRecords_Members_MemberId] FOREIGN KEY ([MemberId]) REFERENCES [Members] ([Id]),
        CONSTRAINT [FK_ConsentRecords_Registrations_RegistrationId] FOREIGN KEY ([RegistrationId]) REFERENCES [Registrations] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207031612_AddMemberProfileAndConsents'
)
BEGIN
    CREATE INDEX [IX_ConsentRecords_MemberId_ConsentType_PolicyVersion] ON [ConsentRecords] ([MemberId], [ConsentType], [PolicyVersion]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207031612_AddMemberProfileAndConsents'
)
BEGIN
    CREATE INDEX [IX_ConsentRecords_RegistrationId] ON [ConsentRecords] ([RegistrationId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207031612_AddMemberProfileAndConsents'
)
BEGIN
    CREATE TRIGGER [TR_ConsentRecords_AppendOnly]
    ON [ConsentRecords]
    INSTEAD OF UPDATE, DELETE
    AS
    BEGIN
        SET NOCOUNT ON;
        THROW 51000, N'Consent records are append-only and cannot be changed or deleted.', 1;
    END;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207031612_AddMemberProfileAndConsents'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261207031612_AddMemberProfileAndConsents', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207100000_AlignMemberConsentSchema'
)
BEGIN
    ALTER TABLE [Members] ADD [JoinDate] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207100000_AlignMemberConsentSchema'
)
BEGIN
    ALTER TABLE [ConsentRecords] ADD [AcceptedByName] nvarchar(150) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207100000_AlignMemberConsentSchema'
)
BEGIN
    ALTER TABLE [ConsentRecords] ADD [UserId] nvarchar(450) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207100000_AlignMemberConsentSchema'
)
BEGIN
    EXEC sp_rename N'[ConsentRecords].[IpAddress]', N'Ip', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207100000_AlignMemberConsentSchema'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261207100000_AlignMemberConsentSchema', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207110000_LinkPackagePaymentToOrder'
)
BEGIN
    ALTER TABLE [PackagePayments] ADD [LinkedOrderId] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207110000_LinkPackagePaymentToOrder'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_PackagePayments_LinkedOrderId] ON [PackagePayments] ([LinkedOrderId]) WHERE [LinkedOrderId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207110000_LinkPackagePaymentToOrder'
)
BEGIN
    ALTER TABLE [PackagePayments] ADD CONSTRAINT [FK_PackagePayments_Orders_LinkedOrderId] FOREIGN KEY ([LinkedOrderId]) REFERENCES [Orders] ([Id]) ON DELETE SET NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207110000_LinkPackagePaymentToOrder'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261207110000_LinkPackagePaymentToOrder', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207120000_AddMemberPublicVisibility'
)
BEGIN
    ALTER TABLE [Members] ADD [IsPublic] bit NOT NULL DEFAULT CAST(1 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207120000_AddMemberPublicVisibility'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261207120000_AddMemberPublicVisibility', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207130000_AddRetentionCleanupRelations'
)
BEGIN
    ALTER TABLE [OrderItems] DROP CONSTRAINT [FK_OrderItems_Products_ProductId];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207130000_AddRetentionCleanupRelations'
)
BEGIN
    ALTER TABLE [Orders] DROP CONSTRAINT [FK_Orders_Members_MemberId];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207130000_AddRetentionCleanupRelations'
)
BEGIN
    ALTER TABLE [PauseRequests] DROP CONSTRAINT [FK_PauseRequests_Members_MemberId];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207130000_AddRetentionCleanupRelations'
)
BEGIN
    DECLARE @var9 nvarchar(max);
    SELECT @var9 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[PauseRequests]') AND [c].[name] = N'MemberId');
    IF @var9 IS NOT NULL EXEC(N'ALTER TABLE [PauseRequests] DROP CONSTRAINT ' + @var9 + ';');
    ALTER TABLE [PauseRequests] ALTER COLUMN [MemberId] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207130000_AddRetentionCleanupRelations'
)
BEGIN
    DECLARE @var10 nvarchar(max);
    SELECT @var10 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[OrderItems]') AND [c].[name] = N'ProductId');
    IF @var10 IS NOT NULL EXEC(N'ALTER TABLE [OrderItems] DROP CONSTRAINT ' + @var10 + ';');
    ALTER TABLE [OrderItems] ALTER COLUMN [ProductId] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207130000_AddRetentionCleanupRelations'
)
BEGIN
    ALTER TABLE [OrderItems] ADD CONSTRAINT [FK_OrderItems_Products_ProductId] FOREIGN KEY ([ProductId]) REFERENCES [Products] ([Id]) ON DELETE SET NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207130000_AddRetentionCleanupRelations'
)
BEGIN
    ALTER TABLE [Orders] ADD CONSTRAINT [FK_Orders_Members_MemberId] FOREIGN KEY ([MemberId]) REFERENCES [Members] ([Id]) ON DELETE SET NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207130000_AddRetentionCleanupRelations'
)
BEGIN
    ALTER TABLE [PauseRequests] ADD CONSTRAINT [FK_PauseRequests_Members_MemberId] FOREIGN KEY ([MemberId]) REFERENCES [Members] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207130000_AddRetentionCleanupRelations'
)
BEGIN
    DROP TRIGGER [TR_ConsentRecords_AppendOnly];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207130000_AddRetentionCleanupRelations'
)
BEGIN
    EXEC(N'CREATE TRIGGER [TR_ConsentRecords_AppendOnly]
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
            ;THROW 51000, N''Consent records are append-only and cannot be deleted.'', 1;
        END;

        IF SESSION_CONTEXT(N''CLBVo.RetentionConsentAnonymization'') = 1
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

        ;THROW 51000, N''Consent records are append-only; only retention anonymization may unlink a member.'', 1;
    END;');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207130000_AddRetentionCleanupRelations'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261207130000_AddRetentionCleanupRelations', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207140000_AddUserActivityTracking'
)
BEGIN
    CREATE TABLE [UserActivities] (
        [UserId] nvarchar(450) NOT NULL,
        [LastLoginAt] datetime2 NOT NULL,
        [InactivityAlertSentAt] datetime2 NULL,
        CONSTRAINT [PK_UserActivities] PRIMARY KEY ([UserId])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207140000_AddUserActivityTracking'
)
BEGIN
    INSERT INTO [UserActivities] ([UserId], [LastLoginAt])
    SELECT [Id], DATEADD(hour, 7, SYSUTCDATETIME())
    FROM [AspNetUsers];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207140000_AddUserActivityTracking'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261207140000_AddUserActivityTracking', N'10.0.16');
END;

COMMIT;
GO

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
    VALUES (N'20261208224226_AddClubOperationsFeatures', N'10.0.16');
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
    DECLARE @var11 nvarchar(max);
    SELECT @var11 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[DiscountRedemptions]') AND [c].[name] = N'RedeemedAt');
    IF @var11 IS NOT NULL EXEC(N'ALTER TABLE [DiscountRedemptions] DROP CONSTRAINT ' + @var11 + ';');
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
    VALUES (N'20261208230307_AddOperationalReportingFields', N'10.0.16');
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
    VALUES (N'20261208231500_AddOrderPaidTimestamp', N'10.0.16');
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
    VALUES (N'20261209094300_AddPackagePaymentRefundWorkflow', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210165744_AddAiConversations'
)
BEGIN
    CREATE TABLE [AiConversations] (
        [Id] uniqueidentifier NOT NULL,
        [UserId] nvarchar(450) NULL,
        [SessionKey] nvarchar(120) NULL,
        [Scope] nvarchar(20) NOT NULL,
        [PageContext] nvarchar(200) NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_AiConversations] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210165744_AddAiConversations'
)
BEGIN
    CREATE TABLE [AiChatMessages] (
        [Id] bigint NOT NULL IDENTITY,
        [ConversationId] uniqueidentifier NOT NULL,
        [Role] nvarchar(20) NOT NULL,
        [Text] nvarchar(max) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_AiChatMessages] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AiChatMessages_AiConversations_ConversationId] FOREIGN KEY ([ConversationId]) REFERENCES [AiConversations] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210165744_AddAiConversations'
)
BEGIN
    CREATE INDEX [IX_AiChatMessages_ConversationId_CreatedAt] ON [AiChatMessages] ([ConversationId], [CreatedAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210165744_AddAiConversations'
)
BEGIN
    CREATE INDEX [IX_AiConversations_SessionKey] ON [AiConversations] ([SessionKey]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210165744_AddAiConversations'
)
BEGIN
    CREATE INDEX [IX_AiConversations_UpdatedAt] ON [AiConversations] ([UpdatedAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210165744_AddAiConversations'
)
BEGIN
    CREATE INDEX [IX_AiConversations_UserId] ON [AiConversations] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210165744_AddAiConversations'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261210165744_AddAiConversations', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210195920_AiHumanHandoffAndFaq'
)
BEGIN
    ALTER TABLE [AiConversations] ADD [AssignedToName] nvarchar(200) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210195920_AiHumanHandoffAndFaq'
)
BEGIN
    ALTER TABLE [AiConversations] ADD [AssignedToUserId] nvarchar(450) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210195920_AiHumanHandoffAndFaq'
)
BEGIN
    ALTER TABLE [AiConversations] ADD [HumanAssignedAt] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210195920_AiHumanHandoffAndFaq'
)
BEGIN
    ALTER TABLE [AiConversations] ADD [HumanRequestedAt] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210195920_AiHumanHandoffAndFaq'
)
BEGIN
    ALTER TABLE [AiConversations] ADD [Mode] nvarchar(10) NOT NULL DEFAULT N'ai';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210195920_AiHumanHandoffAndFaq'
)
BEGIN
    ALTER TABLE [AiConversations] ADD [OwnerLastReadAt] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210195920_AiHumanHandoffAndFaq'
)
BEGIN
    ALTER TABLE [AiConversations] ADD [StaffLastReadAt] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210195920_AiHumanHandoffAndFaq'
)
BEGIN
    ALTER TABLE [AiChatMessages] ADD [SenderName] nvarchar(200) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210195920_AiHumanHandoffAndFaq'
)
BEGIN
    CREATE TABLE [AiFaqs] (
        [Id] bigint NOT NULL IDENTITY,
        [Topic] nvarchar(200) NOT NULL,
        [Keywords] nvarchar(max) NOT NULL,
        [Answer] nvarchar(max) NOT NULL,
        [Priority] int NOT NULL,
        [IsActive] bit NOT NULL,
        [AppliesToPublic] bit NOT NULL,
        [AppliesToMember] bit NOT NULL,
        [CreatedByUserId] nvarchar(450) NULL,
        [UpdatedByUserId] nvarchar(450) NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_AiFaqs] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210195920_AiHumanHandoffAndFaq'
)
BEGIN
    CREATE INDEX [IX_AiConversations_Mode_UpdatedAt] ON [AiConversations] ([Mode], [UpdatedAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210195920_AiHumanHandoffAndFaq'
)
BEGIN
    CREATE INDEX [IX_AiFaqs_IsActive_Priority] ON [AiFaqs] ([IsActive], [Priority]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210195920_AiHumanHandoffAndFaq'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261210195920_AiHumanHandoffAndFaq', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212230837_AddClassEnrollmentManagement'
)
BEGIN
    ALTER TABLE [ClassSchedules] ADD [ClassCode] nvarchar(50) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212230837_AddClassEnrollmentManagement'
)
BEGIN
    ALTER TABLE [ClassSchedules] ADD [ClubLocationId] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212230837_AddClassEnrollmentManagement'
)
BEGIN
    ALTER TABLE [ClassSchedules] ADD [CoachUserId] nvarchar(450) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212230837_AddClassEnrollmentManagement'
)
BEGIN
    ALTER TABLE [ClassSchedules] ADD [Discipline] nvarchar(100) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212230837_AddClassEnrollmentManagement'
)
BEGIN
    ALTER TABLE [ClassSchedules] ADD [Status] nvarchar(30) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212230837_AddClassEnrollmentManagement'
)
BEGIN
    ALTER TABLE [AttendanceRecords] ADD [ClassId] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212230837_AddClassEnrollmentManagement'
)
BEGIN
    CREATE TABLE [ClassEnrollmentHistories] (
        [Id] int NOT NULL IDENTITY,
        [MemberId] int NOT NULL,
        [FromClassId] int NULL,
        [ToClassId] int NULL,
        [Action] nvarchar(max) NOT NULL,
        [Note] nvarchar(max) NULL,
        [PerformedBy] nvarchar(max) NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_ClassEnrollmentHistories] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ClassEnrollmentHistories_ClassSchedules_FromClassId] FOREIGN KEY ([FromClassId]) REFERENCES [ClassSchedules] ([Id]),
        CONSTRAINT [FK_ClassEnrollmentHistories_ClassSchedules_ToClassId] FOREIGN KEY ([ToClassId]) REFERENCES [ClassSchedules] ([Id]),
        CONSTRAINT [FK_ClassEnrollmentHistories_Members_MemberId] FOREIGN KEY ([MemberId]) REFERENCES [Members] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212230837_AddClassEnrollmentManagement'
)
BEGIN
    CREATE TABLE [ClassEnrollments] (
        [Id] int NOT NULL IDENTITY,
        [ClassId] int NOT NULL,
        [MemberId] int NOT NULL,
        [EnrolledAt] datetime2 NOT NULL,
        [Status] nvarchar(max) NOT NULL,
        [EnrolledBy] nvarchar(max) NULL,
        [EndedAt] datetime2 NULL,
        CONSTRAINT [PK_ClassEnrollments] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ClassEnrollments_ClassSchedules_ClassId] FOREIGN KEY ([ClassId]) REFERENCES [ClassSchedules] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_ClassEnrollments_Members_MemberId] FOREIGN KEY ([MemberId]) REFERENCES [Members] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212230837_AddClassEnrollmentManagement'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_ClassSchedules_ClassCode] ON [ClassSchedules] ([ClassCode]) WHERE [ClassCode] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212230837_AddClassEnrollmentManagement'
)
BEGIN
    CREATE INDEX [IX_ClassSchedules_ClubLocationId] ON [ClassSchedules] ([ClubLocationId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212230837_AddClassEnrollmentManagement'
)
BEGIN
    CREATE INDEX [IX_AttendanceRecords_ClassId] ON [AttendanceRecords] ([ClassId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212230837_AddClassEnrollmentManagement'
)
BEGIN
    CREATE INDEX [IX_ClassEnrollmentHistories_CreatedAt] ON [ClassEnrollmentHistories] ([CreatedAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212230837_AddClassEnrollmentManagement'
)
BEGIN
    CREATE INDEX [IX_ClassEnrollmentHistories_FromClassId] ON [ClassEnrollmentHistories] ([FromClassId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212230837_AddClassEnrollmentManagement'
)
BEGIN
    CREATE INDEX [IX_ClassEnrollmentHistories_MemberId] ON [ClassEnrollmentHistories] ([MemberId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212230837_AddClassEnrollmentManagement'
)
BEGIN
    CREATE INDEX [IX_ClassEnrollmentHistories_ToClassId] ON [ClassEnrollmentHistories] ([ToClassId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212230837_AddClassEnrollmentManagement'
)
BEGIN
    CREATE INDEX [IX_ClassEnrollments_ClassId] ON [ClassEnrollments] ([ClassId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212230837_AddClassEnrollmentManagement'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_ClassEnrollments_ClassId_MemberId] ON [ClassEnrollments] ([ClassId], [MemberId]) WHERE [Status] = ''Active''');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212230837_AddClassEnrollmentManagement'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_ClassEnrollments_MemberId] ON [ClassEnrollments] ([MemberId]) WHERE [Status] = ''Active''');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212230837_AddClassEnrollmentManagement'
)
BEGIN
    ALTER TABLE [AttendanceRecords] ADD CONSTRAINT [FK_AttendanceRecords_ClassSchedules_ClassId] FOREIGN KEY ([ClassId]) REFERENCES [ClassSchedules] ([Id]) ON DELETE SET NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212230837_AddClassEnrollmentManagement'
)
BEGIN
    ALTER TABLE [ClassSchedules] ADD CONSTRAINT [FK_ClassSchedules_ClubLocations_ClubLocationId] FOREIGN KEY ([ClubLocationId]) REFERENCES [ClubLocations] ([Id]) ON DELETE SET NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261212230837_AddClassEnrollmentManagement'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261212230837_AddClassEnrollmentManagement', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214061458_AddMartialArtsAndRegistrationTrialPreferences'
)
BEGIN
    ALTER TABLE [Registrations] ADD [PreferredLocation] nvarchar(150) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214061458_AddMartialArtsAndRegistrationTrialPreferences'
)
BEGIN
    ALTER TABLE [Registrations] ADD [PreferredMartialArt] nvarchar(100) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214061458_AddMartialArtsAndRegistrationTrialPreferences'
)
BEGIN
    CREATE TABLE [MartialArts] (
        [Id] int NOT NULL IDENTITY,
        [Name] nvarchar(max) NOT NULL,
        [Description] nvarchar(max) NULL,
        [SortOrder] int NOT NULL,
        [AllowTrial] bit NOT NULL,
        [IsActive] bit NOT NULL,
        CONSTRAINT [PK_MartialArts] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214061458_AddMartialArtsAndRegistrationTrialPreferences'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261214061458_AddMartialArtsAndRegistrationTrialPreferences', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214175336_AddAiAuditLogs'
)
BEGIN
    CREATE TABLE [AiAuditLogs] (
        [Id] bigint NOT NULL IDENTITY,
        [Scope] nvarchar(20) NOT NULL,
        [Intent] nvarchar(80) NOT NULL,
        [ToolName] nvarchar(120) NOT NULL,
        [RecordCount] int NOT NULL,
        [GeminiCalled] bit NOT NULL,
        [Success] bit NOT NULL,
        [ErrorType] nvarchar(120) NULL,
        [LatencyMs] int NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_AiAuditLogs] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214175336_AddAiAuditLogs'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261214175336_AddAiAuditLogs', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214184524_SubscriptionLifecycleFixes'
)
BEGIN
    ALTER TABLE [TrainingPackages] ADD [SessionsPerWeekCount] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214184524_SubscriptionLifecycleFixes'
)
BEGIN
    ALTER TABLE [ProgressNotes] ADD [ClassId] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214184524_SubscriptionLifecycleFixes'
)
BEGIN
    ALTER TABLE [MemberSubscriptions] ADD [RowVersion] rowversion NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214184524_SubscriptionLifecycleFixes'
)
BEGIN
    ALTER TABLE [MemberSubscriptions] ADD [SourcePaymentId] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214184524_SubscriptionLifecycleFixes'
)
BEGIN
    ALTER TABLE [ClassEnrollments] ADD [RowVersion] rowversion NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214184524_SubscriptionLifecycleFixes'
)
BEGIN
    CREATE INDEX [IX_ProgressNotes_ClassId] ON [ProgressNotes] ([ClassId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214184524_SubscriptionLifecycleFixes'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_MemberSubscriptions_SourcePaymentId] ON [MemberSubscriptions] ([SourcePaymentId]) WHERE [SourcePaymentId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214184524_SubscriptionLifecycleFixes'
)
BEGIN
    ALTER TABLE [MemberSubscriptions] ADD CONSTRAINT [FK_MemberSubscriptions_PackagePayments_SourcePaymentId] FOREIGN KEY ([SourcePaymentId]) REFERENCES [PackagePayments] ([Id]) ON DELETE SET NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214184524_SubscriptionLifecycleFixes'
)
BEGIN
    ALTER TABLE [ProgressNotes] ADD CONSTRAINT [FK_ProgressNotes_ClassSchedules_ClassId] FOREIGN KEY ([ClassId]) REFERENCES [ClassSchedules] ([Id]) ON DELETE SET NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214184524_SubscriptionLifecycleFixes'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261214184524_SubscriptionLifecycleFixes', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214210524_AddSubscriptionPackageSnapshot'
)
BEGIN
    ALTER TABLE [MemberSubscriptions] ADD [BenefitsAtPurchase] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214210524_AddSubscriptionPackageSnapshot'
)
BEGIN
    ALTER TABLE [MemberSubscriptions] ADD [PackageNameAtPurchase] nvarchar(200) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214210524_AddSubscriptionPackageSnapshot'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261214210524_AddSubscriptionPackageSnapshot', N'10.0.16');
END;

COMMIT;
GO

