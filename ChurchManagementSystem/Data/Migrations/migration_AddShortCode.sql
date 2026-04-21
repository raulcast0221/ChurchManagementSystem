-- Migration SQL: Add ShortCode column and unique filtered index to Assignment table
-- Up
SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE Name = N'ShortCode' AND Object_ID = Object_ID(N'dbo.Assignment'))
BEGIN
    ALTER TABLE [dbo].[Assignment]
    ADD [ShortCode] nvarchar(50) NULL;
END

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Assignment_ShortCode' AND object_id = OBJECT_ID(N'dbo.Assignment'))
BEGIN
    -- Create unique filtered index to enforce uniqueness for non-null shortcodes
    CREATE UNIQUE INDEX [IX_Assignment_ShortCode]
    ON [dbo].[Assignment] ([ShortCode])
    WHERE [ShortCode] IS NOT NULL;
END

COMMIT TRANSACTION;

-- Down (rollback) -- run only if you want to undo the changes
-- BEGIN TRANSACTION;
-- IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Assignment_ShortCode' AND object_id = OBJECT_ID(N'dbo.Assignment'))
-- BEGIN
--     DROP INDEX [IX_Assignment_ShortCode] ON [dbo].[Assignment];
-- END
-- IF EXISTS (SELECT 1 FROM sys.columns WHERE Name = N'ShortCode' AND Object_ID = Object_ID(N'dbo.Assignment'))
-- BEGIN
--     ALTER TABLE [dbo].[Assignment] DROP COLUMN [ShortCode];
-- END
-- COMMIT TRANSACTION;
