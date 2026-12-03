/*
 * RentifyDB legacy dbo schema – DO NOT touch __EFMigrationsHistory.
 * Safe to rerun.
 */
USE [RentifyDB];
GO

IF NOT EXISTS (SELECT 1 FROM sys.tables t JOIN sys.schemas s ON t.schema_id=s.schema_id WHERE s.name='dbo' AND t.name='users')
BEGIN
CREATE TABLE [dbo].[users] (
    [id] INT IDENTITY(1,1) NOT NULL PRIMARY KEY CLUSTERED,
    [full_name] NVARCHAR(200) NOT NULL,
    [email] NVARCHAR(255) NOT NULL,
    [phone] NVARCHAR(50) NULL,
    [password_hash] NVARCHAR(255) NOT NULL,
    [avatar_url] NVARCHAR(500) NULL,
    [status] NVARCHAR(20) NOT NULL,
    [role] NVARCHAR(20) NOT NULL,
    [joined_date] DATE NULL,
    [created_at] DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    [updated_at] DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME()
);
CREATE UNIQUE NONCLUSTERED INDEX [uq_users_email] ON [dbo].[users]([email]);
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.tables t JOIN sys.schemas s ON t.schema_id=s.schema_id WHERE s.name='dbo' AND t.name='admin_users')
BEGIN
CREATE TABLE [dbo].[admin_users] (
    [id] INT IDENTITY(1,1) NOT NULL PRIMARY KEY CLUSTERED,
    [full_name] NVARCHAR(200) NOT NULL,
    [avatar_url] NVARCHAR(500) NULL
);
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.tables t JOIN sys.schemas s ON t.schema_id=s.schema_id WHERE s.name='dbo' AND t.name='categories')
BEGIN
CREATE TABLE [dbo].[categories] (
    [id] INT IDENTITY(1,1) NOT NULL PRIMARY KEY CLUSTERED,
    [name] NVARCHAR(100) NOT NULL,
    [slug] NVARCHAR(100) NOT NULL,
    [icon] NVARCHAR(50) NULL
);
CREATE UNIQUE NONCLUSTERED INDEX [uq_categories_slug] ON [dbo].[categories]([slug]);
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.tables t JOIN sys.schemas s ON t.schema_id=s.schema_id WHERE s.name='dbo' AND t.name='features')
BEGIN
CREATE TABLE [dbo].[features] (
    [id] INT IDENTITY(1,1) NOT NULL PRIMARY KEY CLUSTERED,
    [name] NVARCHAR(150) NOT NULL
);
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.tables t JOIN sys.schemas s ON t.schema_id=s.schema_id WHERE s.name='dbo' AND t.name='items')
BEGIN
CREATE TABLE [dbo].[items] (
    [id] INT IDENTITY(1,1) NOT NULL PRIMARY KEY CLUSTERED,
    [owner_id] INT NOT NULL,
    [title] NVARCHAR(200) NOT NULL,
    [description] NVARCHAR(MAX) NULL,
    [price] DECIMAL(10,2) NOT NULL,
    [price_period] NVARCHAR(10) NOT NULL,
    [is_featured] BIT NOT NULL CONSTRAINT [DF_items_is_featured] DEFAULT 0,
    [is_active] BIT NOT NULL CONSTRAINT [DF_items_is_active] DEFAULT 1,
    [category_id] INT NULL,
    [created_at] DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    [updated_at] DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME()
);
CREATE NONCLUSTERED INDEX [idx_items_owner_id] ON [dbo].[items]([owner_id]);
CREATE NONCLUSTERED INDEX [idx_items_category_id] ON [dbo].[items]([category_id]);
ALTER TABLE [dbo].[items] WITH CHECK ADD CONSTRAINT [FK_items_users_owner]
    FOREIGN KEY ([owner_id]) REFERENCES [dbo].[users]([id]) ON DELETE CASCADE;
ALTER TABLE [dbo].[items] CHECK CONSTRAINT [FK_items_users_owner];
ALTER TABLE [dbo].[items] WITH CHECK ADD CONSTRAINT [FK_items_categories]
    FOREIGN KEY ([category_id]) REFERENCES [dbo].[categories]([id]) ON DELETE SET NULL;
ALTER TABLE [dbo].[items] CHECK CONSTRAINT [FK_items_categories];
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.tables t JOIN sys.schemas s ON t.schema_id=s.schema_id WHERE s.name='dbo' AND t.name='locations')
BEGIN
CREATE TABLE [dbo].[locations] (
    [id] INT IDENTITY(1,1) NOT NULL PRIMARY KEY CLUSTERED,
    [city] NVARCHAR(100) NOT NULL,
    [state] NVARCHAR(100) NULL
);
CREATE UNIQUE NONCLUSTERED INDEX [uq_locations_city_state] ON [dbo].[locations]([city],[state]);
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.tables t JOIN sys.schemas s ON t.schema_id=s.schema_id WHERE s.name='dbo' AND t.name='user_addresses')
BEGIN
CREATE TABLE [dbo].[user_addresses] (
    [id] INT IDENTITY(1,1) NOT NULL PRIMARY KEY CLUSTERED,
    [user_id] INT NOT NULL,
    [city] NVARCHAR(100) NOT NULL,
    [created_at] DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME()
);
CREATE NONCLUSTERED INDEX [idx_user_addresses_user_id] ON [dbo].[user_addresses]([user_id]);
ALTER TABLE [dbo].[user_addresses] WITH CHECK ADD CONSTRAINT [FK_user_addresses_users]
    FOREIGN KEY ([user_id]) REFERENCES [dbo].[users]([id]) ON DELETE CASCADE;
ALTER TABLE [dbo].[user_addresses] CHECK CONSTRAINT [FK_user_addresses_users];
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.tables t JOIN sys.schemas s ON t.schema_id=s.schema_id WHERE s.name='dbo' AND t.name='item_features')
BEGIN
CREATE TABLE [dbo].[item_features] (
    [item_id] INT NOT NULL,
    [feature_id] INT NOT NULL,
    CONSTRAINT [PK_item_features] PRIMARY KEY CLUSTERED ([item_id],[feature_id])
);
ALTER TABLE [dbo].[item_features] WITH CHECK ADD CONSTRAINT [FK_item_features_items]
    FOREIGN KEY ([item_id]) REFERENCES [dbo].[items]([id]) ON DELETE CASCADE;
ALTER TABLE [dbo].[item_features] CHECK CONSTRAINT [FK_item_features_items];
ALTER TABLE [dbo].[item_features] WITH CHECK ADD CONSTRAINT [FK_item_features_features]
    FOREIGN KEY ([feature_id]) REFERENCES [dbo].[features]([id]) ON DELETE CASCADE;
ALTER TABLE [dbo].[item_features] CHECK CONSTRAINT [FK_item_features_features];
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.tables t JOIN sys.schemas s ON t.schema_id=s.schema_id WHERE s.name='dbo' AND t.name='item_images')
BEGIN
CREATE TABLE [dbo].[item_images] (
    [id] INT IDENTITY(1,1) NOT NULL PRIMARY KEY CLUSTERED,
    [item_id] INT NOT NULL,
    [image_url] NVARCHAR(500) NOT NULL,
    [is_primary] BIT NOT NULL CONSTRAINT [DF_item_images_is_primary] DEFAULT 0,
    [sort_order] INT NOT NULL CONSTRAINT [DF_item_images_sort_order] DEFAULT 0
);
CREATE NONCLUSTERED INDEX [idx_item_images_item_id] ON [dbo].[item_images]([item_id]);
ALTER TABLE [dbo].[item_images] WITH CHECK ADD CONSTRAINT [FK_item_images_items]
    FOREIGN KEY ([item_id]) REFERENCES [dbo].[items]([id]) ON DELETE CASCADE;
ALTER TABLE [dbo].[item_images] CHECK CONSTRAINT [FK_item_images_items];
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.tables t JOIN sys.schemas s ON t.schema_id=s.schema_id WHERE s.name='dbo' AND t.name='item_locations')
BEGIN
CREATE TABLE [dbo].[item_locations] (
    [item_id] INT NOT NULL,
    [location_id] INT NOT NULL,
    CONSTRAINT [PK_item_locations] PRIMARY KEY CLUSTERED ([item_id],[location_id])
);
ALTER TABLE [dbo].[item_locations] WITH CHECK ADD CONSTRAINT [FK_item_locations_items]
    FOREIGN KEY ([item_id]) REFERENCES [dbo].[items]([id]) ON DELETE CASCADE;
ALTER TABLE [dbo].[item_locations] CHECK CONSTRAINT [FK_item_locations_items];
ALTER TABLE [dbo].[item_locations] WITH CHECK ADD CONSTRAINT [FK_item_locations_locations]
    FOREIGN KEY ([location_id]) REFERENCES [dbo].[locations]([id]) ON DELETE CASCADE;
ALTER TABLE [dbo].[item_locations] CHECK CONSTRAINT [FK_item_locations_locations];
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.tables t JOIN sys.schemas s ON t.schema_id=s.schema_id WHERE s.name='dbo' AND t.name='item_reviews')
BEGIN
CREATE TABLE [dbo].[item_reviews] (
    [id] INT IDENTITY(1,1) NOT NULL PRIMARY KEY CLUSTERED,
    [item_id] INT NOT NULL,
    [reviewer_name] NVARCHAR(150) NULL,
    [rating] TINYINT NOT NULL,
    [comment] NVARCHAR(1000) NULL,
    [created_at] DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME()
);
CREATE NONCLUSTERED INDEX [idx_item_reviews_item_id] ON [dbo].[item_reviews]([item_id]);
ALTER TABLE [dbo].[item_reviews] WITH CHECK ADD CONSTRAINT [FK_item_reviews_items]
    FOREIGN KEY ([item_id]) REFERENCES [dbo].[items]([id]) ON DELETE CASCADE;
ALTER TABLE [dbo].[item_reviews] CHECK CONSTRAINT [FK_item_reviews_items];
END
GO

PRINT 'Legacy dbo schema creation complete.';
