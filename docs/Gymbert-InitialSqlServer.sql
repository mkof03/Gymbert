-- Gymbert initial SQL Server schema
-- Generated from EF Core migration 20261230170738_InitialSqlServer (EF Core 10.0.16).
-- Open in SSMS, connect to the intended server, and select the gymbert database.
-- Execute the entire script while connected as a schema migration identity with dbo as its default schema.
-- Creates schema only. Existing SQLite rows are not copied.
-- Safe to rerun after the recorded migration completes.

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET ARITHABORT ON;
SET NUMERIC_ROUNDABORT OFF;
SET XACT_ABORT ON;
IF LOWER(DB_NAME()) <> N'gymbert' OR SCHEMA_NAME() <> N'dbo'
    THROW 50001, 'Select the gymbert database and use a dbo-default migration identity.', 1;

-- Reject a partial or manually created schema before writing migration history.
IF NOT EXISTS (
    SELECT 1 FROM sys.tables
    WHERE name = N'__EFMigrationsHistory' AND schema_id = SCHEMA_ID(N'dbo')
)
AND (
    OBJECT_ID(N'dbo.Users') IS NOT NULL OR
    OBJECT_ID(N'dbo.Jobs') IS NOT NULL OR
    OBJECT_ID(N'dbo.Budget') IS NOT NULL
)
    THROW 50002, 'Gymbert tables already exist without EF migration history. Review the target schema first.', 1;

IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

IF LOWER(DB_NAME()) <> N'gymbert' OR SCHEMA_NAME() <> N'dbo'
    THROW 50001, 'Select the gymbert database and use a dbo-default migration identity.', 1;

IF OBJECT_ID(N'dbo.__EFMigrationsHistory', N'U') IS NULL
    THROW 50003, 'EF migration history is missing. Review the preceding batch before continuing.', 1;

IF NOT EXISTS (
    SELECT 1 FROM [dbo].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230170738_InitialSqlServer'
)
AND (
    OBJECT_ID(N'dbo.Users') IS NOT NULL OR
    OBJECT_ID(N'dbo.Jobs') IS NOT NULL OR
    OBJECT_ID(N'dbo.Budget') IS NOT NULL
)
    THROW 50002, 'Gymbert tables already exist without the initial EF migration. Review the target schema first.', 1;

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230170738_InitialSqlServer'
)
BEGIN
    CREATE TABLE [Budget] (
        [Month] varchar(7) NOT NULL,
        [Calls] int NOT NULL,
        CONSTRAINT [PK_Budget] PRIMARY KEY ([Month]),
        CONSTRAINT [CK_Budget_Calls] CHECK ([Calls] >= 0)
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230170738_InitialSqlServer'
)
BEGIN
    CREATE TABLE [Users] (
        [Id] varchar(64) NOT NULL,
        [Generation] varchar(32) NOT NULL,
        [Telegram] varchar(64) NULL,
        [Link] varchar(64) NULL,
        [Data] varchar(max) NOT NULL,
        CONSTRAINT [PK_Users] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230170738_InitialSqlServer'
)
BEGIN
    CREATE TABLE [Jobs] (
        [Owner] varchar(64) NOT NULL,
        [Workout] varchar(64) NOT NULL,
        [Due] bigint NULL,
        [Attempts] int NOT NULL,
        [Revision] uniqueidentifier NOT NULL,
        CONSTRAINT [PK_Jobs] PRIMARY KEY ([Owner], [Workout]),
        CONSTRAINT [CK_Jobs_Attempts] CHECK ([Attempts] >= 0),
        CONSTRAINT [FK_Jobs_Users_Owner] FOREIGN KEY ([Owner]) REFERENCES [Users] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230170738_InitialSqlServer'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_Jobs_Due] ON [Jobs] ([Due]) WHERE [Due] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230170738_InitialSqlServer'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Users_Link] ON [Users] ([Link]) WHERE [Link] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230170738_InitialSqlServer'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Users_Telegram] ON [Users] ([Telegram]) WHERE [Telegram] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230170738_InitialSqlServer'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261230170738_InitialSqlServer', N'10.0.16');
END;

COMMIT;

-- Verify all four tables and the migration record in SSMS Results.
SELECT SCHEMA_NAME(schema_id) AS [Schema], name AS [Table]
FROM sys.tables
WHERE schema_id = SCHEMA_ID(N'dbo')
  AND name IN (N'Users', N'Jobs', N'Budget', N'__EFMigrationsHistory')
ORDER BY name;

SELECT [MigrationId], [ProductVersion]
FROM [dbo].[__EFMigrationsHistory]
WHERE [MigrationId] = N'20261230170738_InitialSqlServer';
GO

