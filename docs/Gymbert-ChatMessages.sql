-- Gymbert encrypted ChatMessages schema upgrade
-- Generated from EF Core migration 20261231061841_SeparateChatMessages (EF Core 10.0.16).
-- In SSMS, select the existing gymbert database and execute this entire script.
-- Run after Gymbert-InitialSqlServer.sql. This script performs no data import or decryption.
-- Existing embedded chat history moves to separate encrypted rows on the first successful account save.
-- Run this script before starting the updated server. Safe to rerun after successful application.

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
IF OBJECT_ID(N'dbo.__EFMigrationsHistory', N'U') IS NULL
    OR OBJECT_ID(N'dbo.Users', N'U') IS NULL
    OR OBJECT_ID(N'dbo.Jobs', N'U') IS NULL
    OR OBJECT_ID(N'dbo.Budget', N'U') IS NULL
    THROW 50002, 'Apply Gymbert-InitialSqlServer.sql before this upgrade.', 1;
IF NOT EXISTS (
    SELECT 1 FROM [dbo].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230170738_InitialSqlServer'
)
    THROW 50003, 'The initial EF migration record is missing. Review the target database first.', 1;
IF NOT EXISTS (
    SELECT 1 FROM [dbo].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231061841_SeparateChatMessages'
)
AND OBJECT_ID(N'dbo.ChatMessages') IS NOT NULL
    THROW 50004, 'ChatMessages already exists without the corresponding EF migration. Review the schema first.', 1;
IF EXISTS (
    SELECT 1 FROM [dbo].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231061841_SeparateChatMessages'
)
AND OBJECT_ID(N'dbo.ChatMessages', N'U') IS NULL
    THROW 50005, 'The ChatMessages migration is recorded but the table is missing. Review the target database first.', 1;

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231061841_SeparateChatMessages'
)
BEGIN
    CREATE TABLE [ChatMessages] (
        [Id] uniqueidentifier NOT NULL,
        [Owner] varchar(64) NOT NULL,
        [Sequence] bigint NOT NULL,
        [Data] varchar(max) NOT NULL,
        CONSTRAINT [PK_ChatMessages] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ChatMessages_Users_Owner] FOREIGN KEY ([Owner]) REFERENCES [Users] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231061841_SeparateChatMessages'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ChatMessages_Owner_Sequence] ON [ChatMessages] ([Owner], [Sequence]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261231061841_SeparateChatMessages'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261231061841_SeparateChatMessages', N'10.0.16');
END;

COMMIT;

-- Verify the migration and message table without reading any chat contents.
SELECT SCHEMA_NAME(schema_id) AS [Schema], name AS [Table]
FROM sys.tables
WHERE schema_id = SCHEMA_ID(N'dbo') AND name = N'ChatMessages';

SELECT [MigrationId], [ProductVersion]
FROM [dbo].[__EFMigrationsHistory]
WHERE [MigrationId] = N'20261231061841_SeparateChatMessages';
GO

