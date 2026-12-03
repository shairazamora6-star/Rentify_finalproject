-- ================================================================
-- RENTIFY — Legacy-schema DDL extensions
-- Applies changes to dbo.* tables only (no EF migration).
-- Run against RentifyDB on YURICHIEE\SQL_VER2 after the EF
-- migration [20261202090000_AddRentalWorkflowTables] has been applied.
-- ================================================================

USE [RentifyDB];
GO

-- -----------------------------------------------------------------
-- 1. items: add status column (ERD specifies item_status enum)
-- -----------------------------------------------------------------
IF COL_LENGTH('dbo.items', 'status') IS NULL
BEGIN
    ALTER TABLE dbo.items ADD status NVARCHAR(32) NOT NULL DEFAULT N'active';
END
GO

-- -----------------------------------------------------------------
-- 2. users: add role column for future admin/user split
-- -----------------------------------------------------------------
IF COL_LENGTH('dbo.users', 'role') IS NULL
BEGIN
    ALTER TABLE dbo.users ADD role NVARCHAR(20) NOT NULL DEFAULT N'user';
END
GO

-- -----------------------------------------------------------------
-- 3. item_reviews: add reviewer_id FK to close the loop to users
-- -----------------------------------------------------------------
IF NOT EXISTS (
    SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_item_reviews_users_reviewer_id'
)
BEGIN
    ALTER TABLE dbo.item_reviews
        ADD reviewer_id INT NULL;
END
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_item_reviews_users_reviewer_id'
)
BEGIN
    -- If the column wasn't added above, re-attempt within same batch
    ALTER TABLE dbo.item_reviews ADD reviewer_id INT NULL;
END
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_item_reviews_users_reviewer_id'
)
BEGIN
    ALTER TABLE dbo.item_reviews
        ADD CONSTRAINT FK_item_reviews_users_reviewer_id
            FOREIGN KEY (reviewer_id) REFERENCES dbo.users(id)
            ON DELETE SET NULL;
END
GO

-- Back-fill existing reviews with null reviewer_id if needed
UPDATE dbo.item_reviews
SET reviewer_id = NULL
WHERE reviewer_id IS NULL;
GO
