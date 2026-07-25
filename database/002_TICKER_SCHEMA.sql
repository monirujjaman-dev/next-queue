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
    WHERE [MigrationId] = N'20260725070556_InitialTickerSchema'
)
BEGIN
    IF SCHEMA_ID(N'TICKER') IS NULL EXEC(N'CREATE SCHEMA [TICKER];');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070556_InitialTickerSchema'
)
BEGIN
    CREATE TABLE [TICKER].[CronTickers] (
        [Id] uniqueidentifier NOT NULL,
        [Expression] nvarchar(450) NULL,
        [Request] varbinary(max) NULL,
        [Retries] int NOT NULL,
        [RetryIntervals] nvarchar(max) NULL,
        [IsEnabled] bit NOT NULL,
        [IsSystemPaused] bit NOT NULL DEFAULT CAST(0 AS bit),
        [Function] nvarchar(450) NULL,
        [Description] nvarchar(max) NULL,
        [InitIdentifier] nvarchar(max) NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_CronTickers] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070556_InitialTickerSchema'
)
BEGIN
    CREATE TABLE [TICKER].[TimeTickers] (
        [Id] uniqueidentifier NOT NULL,
        [Function] nvarchar(max) NULL,
        [Description] nvarchar(max) NULL,
        [InitIdentifier] nvarchar(max) NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        [Status] int NOT NULL,
        [LockHolder] nvarchar(max) NULL,
        [Request] varbinary(max) NULL,
        [ExecutionTime] datetime2 NULL,
        [LockedAt] datetime2 NULL,
        [ExecutedAt] datetime2 NULL,
        [ExceptionMessage] nvarchar(max) NULL,
        [SkippedReason] nvarchar(max) NULL,
        [ElapsedTime] bigint NOT NULL,
        [Retries] int NOT NULL,
        [RetryCount] int NOT NULL,
        [RetryIntervals] nvarchar(max) NULL,
        [ParentId] uniqueidentifier NULL,
        [RunCondition] int NULL,
        CONSTRAINT [PK_TimeTickers] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_TimeTickers_TimeTickers_ParentId] FOREIGN KEY ([ParentId]) REFERENCES [TICKER].[TimeTickers] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070556_InitialTickerSchema'
)
BEGIN
    CREATE TABLE [TICKER].[CronTickerOccurrences] (
        [Id] uniqueidentifier NOT NULL,
        [Status] int NOT NULL,
        [LockHolder] nvarchar(max) NULL,
        [ExecutionTime] datetime2 NOT NULL,
        [CronTickerId] uniqueidentifier NOT NULL,
        [LockedAt] datetime2 NULL,
        [ExecutedAt] datetime2 NULL,
        [ExceptionMessage] nvarchar(max) NULL,
        [SkippedReason] nvarchar(max) NULL,
        [ElapsedTime] bigint NOT NULL,
        [RetryCount] int NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_CronTickerOccurrences] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_CronTickerOccurrences_CronTickers_CronTickerId] FOREIGN KEY ([CronTickerId]) REFERENCES [TICKER].[CronTickers] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070556_InitialTickerSchema'
)
BEGIN
    CREATE INDEX [IX_CronTickerOccurrence_CronTickerId] ON [TICKER].[CronTickerOccurrences] ([CronTickerId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070556_InitialTickerSchema'
)
BEGIN
    CREATE INDEX [IX_CronTickerOccurrence_ExecutionTime] ON [TICKER].[CronTickerOccurrences] ([ExecutionTime]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070556_InitialTickerSchema'
)
BEGIN
    CREATE INDEX [IX_CronTickerOccurrence_Status_ExecutionTime] ON [TICKER].[CronTickerOccurrences] ([Status], [ExecutionTime]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070556_InitialTickerSchema'
)
BEGIN
    CREATE UNIQUE INDEX [UQ_CronTickerId_ExecutionTime] ON [TICKER].[CronTickerOccurrences] ([CronTickerId], [ExecutionTime]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070556_InitialTickerSchema'
)
BEGIN
    CREATE INDEX [IX_CronTickers_Expression] ON [TICKER].[CronTickers] ([Expression]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070556_InitialTickerSchema'
)
BEGIN
    CREATE INDEX [IX_Function_Expression] ON [TICKER].[CronTickers] ([Function], [Expression]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070556_InitialTickerSchema'
)
BEGIN
    CREATE INDEX [IX_TimeTicker_ExecutionTime] ON [TICKER].[TimeTickers] ([ExecutionTime]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070556_InitialTickerSchema'
)
BEGIN
    CREATE INDEX [IX_TimeTicker_Status_ExecutionTime] ON [TICKER].[TimeTickers] ([Status], [ExecutionTime]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070556_InitialTickerSchema'
)
BEGIN
    CREATE INDEX [IX_TimeTickers_ParentId] ON [TICKER].[TimeTickers] ([ParentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070556_InitialTickerSchema'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260725070556_InitialTickerSchema', N'10.0.10');
END;

COMMIT;
GO

