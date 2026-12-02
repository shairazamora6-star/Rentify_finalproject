/*
    Additive setup for Rentify API credentials and direct messaging.
    Run only after reviewing the schema preflight output in inspect-rentify-schema.sql.
    This script creates objects only in rentify_api; it does not alter legacy tables
    and must not be run against production without the database owner's approval.

    Required legacy keys/columns assumed by this API:
      dbo.users(id)
      dbo.admin_users(id, full_name, email, avatar_url)
    Owner credential bootstrap additionally requires a reliable registered email
    on dbo.admin_users. Messaging:CanonicalOwnerId must be set by an operator
    after identifying and verifying the one canonical Owner; it is never inferred.
*/
SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF OBJECT_ID(N'dbo.users', N'U') IS NULL
   OR COL_LENGTH(N'dbo.users', N'id') IS NULL
   OR OBJECT_ID(N'dbo.admin_users', N'U') IS NULL
   OR COL_LENGTH(N'dbo.admin_users', N'id') IS NULL
   OR COL_LENGTH(N'dbo.admin_users', N'full_name') IS NULL
   OR COL_LENGTH(N'dbo.admin_users', N'email') IS NULL
   OR COL_LENGTH(N'dbo.admin_users', N'avatar_url') IS NULL
BEGIN
    THROW 51000, 'Required legacy users/admin_users tables or owner columns are missing. Review inspect-rentify-schema.sql; no API objects were created.', 1;
END;

IF SCHEMA_ID(N'rentify_api') IS NULL
    EXEC(N'CREATE SCHEMA rentify_api AUTHORIZATION dbo');

IF OBJECT_ID(N'rentify_api.CustomerCredentials', N'U') IS NULL
BEGIN
    CREATE TABLE rentify_api.CustomerCredentials
    (
        UserId int NOT NULL CONSTRAINT PK_rentify_api_CustomerCredentials PRIMARY KEY,
        NormalizedEmail nvarchar(255) NOT NULL,
        PasswordHash nvarchar(max) NOT NULL,
        CreatedAt datetime2 NOT NULL,
        CONSTRAINT FK_rentify_api_CustomerCredentials_users
            FOREIGN KEY (UserId) REFERENCES dbo.users(id)
    );
    CREATE UNIQUE INDEX UX_rentify_api_CustomerCredentials_NormalizedEmail
        ON rentify_api.CustomerCredentials(NormalizedEmail);
END;

IF OBJECT_ID(N'rentify_api.OwnerCredentials', N'U') IS NULL
BEGIN
    CREATE TABLE rentify_api.OwnerCredentials
    (
        OwnerId int NOT NULL CONSTRAINT PK_rentify_api_OwnerCredentials PRIMARY KEY,
        NormalizedEmail nvarchar(255) NOT NULL,
        PasswordHash nvarchar(max) NOT NULL,
        CreatedAt datetime2 NOT NULL,
        CONSTRAINT FK_rentify_api_OwnerCredentials_admin_users
            FOREIGN KEY (OwnerId) REFERENCES dbo.admin_users(id)
    );
    CREATE UNIQUE INDEX UX_rentify_api_OwnerCredentials_NormalizedEmail
        ON rentify_api.OwnerCredentials(NormalizedEmail);
END;

IF OBJECT_ID(N'rentify_api.MessageConversations', N'U') IS NULL
BEGIN
    CREATE TABLE rentify_api.MessageConversations
    (
        Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_rentify_api_MessageConversations PRIMARY KEY,
        OwnerId int NOT NULL,
        CustomerId int NOT NULL,
        CreatedAt datetime2 NOT NULL,
        LastMessageAt datetime2 NOT NULL,
        CONSTRAINT FK_rentify_api_MessageConversations_admin_users
            FOREIGN KEY (OwnerId) REFERENCES dbo.admin_users(id),
        CONSTRAINT FK_rentify_api_MessageConversations_users
            FOREIGN KEY (CustomerId) REFERENCES dbo.users(id)
    );
    CREATE UNIQUE INDEX UX_rentify_api_MessageConversations_Customer
        ON rentify_api.MessageConversations(CustomerId);
    CREATE INDEX IX_rentify_api_MessageConversations_Customer_LastMessage
        ON rentify_api.MessageConversations(CustomerId, LastMessageAt DESC);
    CREATE INDEX IX_rentify_api_MessageConversations_Owner_LastMessage
        ON rentify_api.MessageConversations(OwnerId, LastMessageAt DESC);
END;

IF OBJECT_ID(N'rentify_api.DirectMessages', N'U') IS NULL
BEGIN
    CREATE TABLE rentify_api.DirectMessages
    (
        Id bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_rentify_api_DirectMessages PRIMARY KEY,
        ConversationId int NOT NULL,
        SenderRole nvarchar(16) NOT NULL,
        SenderCustomerId int NULL,
        SenderOwnerId int NULL,
        Text nvarchar(4000) NOT NULL,
        SentAt datetime2 NOT NULL,
        ReadAt datetime2 NULL,
        AttachmentStorageKey nvarchar(100) NULL,
        AttachmentFileName nvarchar(255) NULL,
        AttachmentContentType nvarchar(100) NULL,
        AttachmentSizeBytes bigint NULL,
        CONSTRAINT FK_rentify_api_DirectMessages_Conversation
            FOREIGN KEY (ConversationId) REFERENCES rentify_api.MessageConversations(Id) ON DELETE CASCADE,
        CONSTRAINT FK_rentify_api_DirectMessages_Customer
            FOREIGN KEY (SenderCustomerId) REFERENCES dbo.users(id),
        CONSTRAINT FK_rentify_api_DirectMessages_Owner
            FOREIGN KEY (SenderOwnerId) REFERENCES dbo.admin_users(id),
        CONSTRAINT CK_rentify_api_DirectMessages_Sender
            CHECK (
                (SenderRole = N'Customer' AND SenderCustomerId IS NOT NULL AND SenderOwnerId IS NULL)
                OR (SenderRole = N'Owner' AND SenderOwnerId IS NOT NULL AND SenderCustomerId IS NULL)
            ),
        CONSTRAINT CK_rentify_api_DirectMessages_Content
            CHECK (LEN(Text) > 0 OR AttachmentStorageKey IS NOT NULL)
    );
    CREATE INDEX IX_rentify_api_DirectMessages_Conversation_Id
        ON rentify_api.DirectMessages(ConversationId, Id);
    CREATE INDEX IX_rentify_api_DirectMessages_Unread
        ON rentify_api.DirectMessages(ConversationId, SenderRole, ReadAt);
END;

IF OBJECT_ID(N'rentify_api.OwnerPresence', N'U') IS NULL
BEGIN
    CREATE TABLE rentify_api.OwnerPresence
    (
        OwnerId int NOT NULL CONSTRAINT PK_rentify_api_OwnerPresence PRIMARY KEY,
        LastSeenAt datetime2 NOT NULL,
        CONSTRAINT FK_rentify_api_OwnerPresence_admin_users
            FOREIGN KEY (OwnerId) REFERENCES dbo.admin_users(id)
    );
END;

COMMIT TRANSACTION;
