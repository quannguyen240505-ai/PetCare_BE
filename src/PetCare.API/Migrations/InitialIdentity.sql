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
CREATE TABLE [Users] (
    [Id] uniqueidentifier NOT NULL,
    [Username] varchar(50) COLLATE Latin1_General_100_CI_AS NOT NULL,
    [FullName] nvarchar(100) NOT NULL,
    [Email] nvarchar(256) COLLATE Latin1_General_100_CI_AS NOT NULL,
    [PhoneNumber] varchar(15) NOT NULL,
    [Address] nvarchar(500) NULL,
    [PasswordHash] nvarchar(500) NULL,
    [GoogleSubject] varchar(255) COLLATE Latin1_General_100_BIN2 NULL,
    [AvatarUrl] nvarchar(500) NULL,
    [EmailVerifiedAt] datetime2 NULL,
    [Role] varchar(20) NOT NULL,
    [Status] varchar(20) NOT NULL DEFAULT 'Active',
    [TokenVersion] int NOT NULL DEFAULT 0,
    [MustChangePassword] bit NOT NULL DEFAULT CAST(0 AS bit),
    [CreatedByUserId] uniqueidentifier NULL,
    [CreatedAt] datetime2 NOT NULL,
    [UpdatedAt] datetime2 NOT NULL,
    [LastLoginAt] datetime2 NULL,
    CONSTRAINT [PK_Users] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_Users_Role] CHECK ([Role] COLLATE Latin1_General_100_BIN2 IN ('Admin', 'Manager', 'Staff', 'Customer') AND DATALENGTH([Role]) = DATALENGTH(RTRIM([Role]))),
    CONSTRAINT [CK_Users_Status] CHECK ([Status] COLLATE Latin1_General_100_BIN2 IN ('Active', 'Locked') AND DATALENGTH([Status]) = DATALENGTH(RTRIM([Status]))),
    CONSTRAINT [CK_Users_TokenVersion] CHECK ([TokenVersion] >= 0),
    CONSTRAINT [FK_Users_Users_CreatedByUserId] FOREIGN KEY ([CreatedByUserId]) REFERENCES [Users] ([Id])
);

CREATE TABLE [AccountTokens] (
    [Id] uniqueidentifier NOT NULL,
    [UserId] uniqueidentifier NOT NULL,
    [TokenHash] varchar(128) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [TokenType] varchar(30) NOT NULL,
    [TargetEmail] nvarchar(256) NULL,
    [ExpiresAt] datetime2 NOT NULL,
    [UsedAt] datetime2 NULL,
    [RevokedAt] datetime2 NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_AccountTokens] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_AccountTokens_ExpiresAt] CHECK ([ExpiresAt] > [CreatedAt]),
    CONSTRAINT [CK_AccountTokens_TokenType] CHECK ([TokenType] COLLATE Latin1_General_100_BIN2 IN ('EmailVerification', 'PasswordReset', 'EmailChange') AND DATALENGTH([TokenType]) = DATALENGTH(RTRIM([TokenType]))),
    CONSTRAINT [FK_AccountTokens_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id])
);

CREATE TABLE [AuditLogs] (
    [Id] uniqueidentifier NOT NULL,
    [ActorUserId] uniqueidentifier NULL,
    [Action] varchar(50) NOT NULL,
    [EntityType] varchar(50) NOT NULL,
    [EntityId] uniqueidentifier NULL,
    [OldValues] nvarchar(max) NULL,
    [NewValues] nvarchar(max) NULL,
    [Description] nvarchar(1000) NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_AuditLogs] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_AuditLogs_Users_ActorUserId] FOREIGN KEY ([ActorUserId]) REFERENCES [Users] ([Id])
);

CREATE INDEX [IX_AccountTokens_ExpiresAt] ON [AccountTokens] ([ExpiresAt]);

CREATE INDEX [IX_AccountTokens_UserId_TokenType] ON [AccountTokens] ([UserId], [TokenType]);

CREATE UNIQUE INDEX [UX_AccountTokens_TokenHash] ON [AccountTokens] ([TokenHash]);

CREATE INDEX [IX_AuditLogs_ActorUserId_CreatedAt] ON [AuditLogs] ([ActorUserId], [CreatedAt]);

CREATE INDEX [IX_AuditLogs_CreatedAt] ON [AuditLogs] ([CreatedAt]);

CREATE INDEX [IX_AuditLogs_EntityType_EntityId_CreatedAt] ON [AuditLogs] ([EntityType], [EntityId], [CreatedAt]);

CREATE INDEX [IX_Users_CreatedByUserId] ON [Users] ([CreatedByUserId]);

CREATE UNIQUE INDEX [UX_Users_Email] ON [Users] ([Email]);

CREATE UNIQUE INDEX [UX_Users_GoogleSubject] ON [Users] ([GoogleSubject]) WHERE [GoogleSubject] IS NOT NULL;

CREATE UNIQUE INDEX [UX_Users_Username] ON [Users] ([Username]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261220133828_InitialIdentity', N'10.0.12');

COMMIT;
GO
