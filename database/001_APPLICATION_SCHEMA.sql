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
    WHERE [MigrationId] = N'20260725070447_InitialApplicationSchema'
)
BEGIN
    IF SCHEMA_ID(N'AUTH') IS NULL EXEC(N'CREATE SCHEMA [AUTH];');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070447_InitialApplicationSchema'
)
BEGIN
    IF SCHEMA_ID(N'AUDIT') IS NULL EXEC(N'CREATE SCHEMA [AUDIT];');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070447_InitialApplicationSchema'
)
BEGIN
    IF SCHEMA_ID(N'NQ') IS NULL EXEC(N'CREATE SCHEMA [NQ];');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070447_InitialApplicationSchema'
)
BEGIN
    CREATE TABLE [AUTH].[API_CLIENT] (
        [ID] uniqueidentifier NOT NULL,
        [NAME] nvarchar(150) NOT NULL,
        [KEY_PREFIX] varchar(24) NOT NULL,
        [SECRET_HASH] binary(32) NOT NULL,
        [IS_ENABLED] bit NOT NULL,
        [EXPIRES_AT_UTC] datetime2(7) NULL,
        [LAST_USED_AT_UTC] datetime2(7) NULL,
        [CREATED_AT_UTC] datetime2(7) NOT NULL,
        [UPDATED_AT_UTC] datetime2(7) NOT NULL,
        [ROW_VERSION] rowversion NOT NULL,
        CONSTRAINT [PK_API_CLIENT] PRIMARY KEY ([ID])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070447_InitialApplicationSchema'
)
BEGIN
    CREATE TABLE [AUDIT].[AUDIT_LOG] (
        [ID] bigint NOT NULL IDENTITY,
        [USER_ID] uniqueidentifier NULL,
        [ACTOR_NAME] nvarchar(256) NOT NULL,
        [ACTION] varchar(100) NOT NULL,
        [ENTITY_TYPE] varchar(200) NOT NULL,
        [ENTITY_ID] varchar(100) NULL,
        [BEFORE_JSON] nvarchar(max) NULL,
        [AFTER_JSON] nvarchar(max) NULL,
        [CORRELATION_ID] varchar(100) NULL,
        [TRACE_ID] varchar(64) NULL,
        [IP_ADDRESS] varchar(64) NULL,
        [OCCURRED_AT_UTC] datetime2(7) NOT NULL,
        CONSTRAINT [PK_AUDIT_LOG] PRIMARY KEY ([ID])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070447_InitialApplicationSchema'
)
BEGIN
    CREATE TABLE [AUTH].[DATA_PROTECTION_KEY] (
        [ID] int NOT NULL IDENTITY,
        [FRIENDLY_NAME] nvarchar(512) NULL,
        [XML] nvarchar(max) NULL,
        CONSTRAINT [PK_DATA_PROTECTION_KEY] PRIMARY KEY ([ID])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070447_InitialApplicationSchema'
)
BEGIN
    CREATE TABLE [NQ].[INBOX_MESSAGE] (
        [ID] bigint NOT NULL IDENTITY,
        [PRODUCER_ID] uniqueidentifier NOT NULL,
        [IDEMPOTENCY_KEY] varchar(200) NOT NULL,
        [QUEUE_NAME] varchar(100) NOT NULL,
        [PAYLOAD_HASH] varchar(64) NOT NULL,
        [STATUS] tinyint NOT NULL,
        [RECEIVED_AT_UTC] datetime2(7) NOT NULL,
        [ENQUEUED_AT_UTC] datetime2(7) NULL,
        [REJECTION_REASON] nvarchar(1000) NULL,
        CONSTRAINT [PK_INBOX_MESSAGE] PRIMARY KEY ([ID])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070447_InitialApplicationSchema'
)
BEGIN
    CREATE TABLE [NQ].[QUEUE_DEFINITION] (
        [ID] int NOT NULL IDENTITY,
        [NAME] varchar(100) NOT NULL,
        [DISPLAY_NAME] nvarchar(150) NOT NULL,
        [DESCRIPTION] nvarchar(1000) NULL,
        [PROCESSING_MODE] tinyint NOT NULL,
        [IS_ENABLED] bit NOT NULL DEFAULT CAST(1 AS bit),
        [IS_PAUSED] bit NOT NULL DEFAULT CAST(0 AS bit),
        [MAX_CONCURRENCY] int NOT NULL,
        [BATCH_SIZE] int NOT NULL,
        [LEASE_SECONDS] int NOT NULL,
        [HEARTBEAT_SECONDS] int NOT NULL,
        [MAX_ATTEMPTS] int NOT NULL,
        [BACKOFF_STRATEGY] tinyint NOT NULL,
        [INITIAL_RETRY_DELAY_SECONDS] int NOT NULL,
        [MAXIMUM_RETRY_DELAY_SECONDS] int NOT NULL,
        [PAYLOAD_LIMIT_BYTES] int NOT NULL DEFAULT 262144,
        [HOT_RETENTION_DAYS] int NOT NULL DEFAULT 7,
        [ARCHIVE_RETENTION_DAYS] int NOT NULL DEFAULT 90,
        [CREATED_AT_UTC] datetime2(7) NOT NULL DEFAULT (SYSUTCDATETIME()),
        [UPDATED_AT_UTC] datetime2(7) NOT NULL DEFAULT (SYSUTCDATETIME()),
        [ROW_VERSION] rowversion NOT NULL,
        CONSTRAINT [PK_QUEUE_DEFINITION] PRIMARY KEY ([ID]),
        CONSTRAINT [CK_QUEUE_DEFINITION_CONCURRENCY] CHECK ([MAX_CONCURRENCY] BETWEEN 1 AND 10000),
        CONSTRAINT [CK_QUEUE_DEFINITION_HEARTBEAT] CHECK ([HEARTBEAT_SECONDS] >= 5 AND [HEARTBEAT_SECONDS] * 3 <= [LEASE_SECONDS]),
        CONSTRAINT [CK_QUEUE_DEFINITION_RETENTION] CHECK ([HOT_RETENTION_DAYS] >= 1 AND [ARCHIVE_RETENTION_DAYS] >= [HOT_RETENTION_DAYS])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070447_InitialApplicationSchema'
)
BEGIN
    CREATE TABLE [NQ].[QUEUE_ITEM_ARCHIVE] (
        [ID] bigint NOT NULL,
        [PUBLIC_ID] uniqueidentifier NOT NULL,
        [QUEUE_DEFINITION_ID] int NOT NULL,
        [QUEUE_NAME] varchar(100) NOT NULL,
        [MESSAGE_TYPE] varchar(200) NOT NULL,
        [SCHEMA_VERSION] int NOT NULL,
        [PAYLOAD] nvarchar(max) NOT NULL,
        [IDEMPOTENCY_KEY] varchar(200) NOT NULL,
        [CORRELATION_ID] varchar(100) NULL,
        [STATUS] tinyint NOT NULL,
        [ATTEMPT_COUNT] int NOT NULL,
        [ENQUEUED_AT_UTC] datetime2(7) NOT NULL,
        [COMPLETED_AT_UTC] datetime2(7) NULL,
        [ARCHIVED_AT_UTC] datetime2(7) NOT NULL,
        [LAST_ERROR_CODE] varchar(100) NULL,
        [LAST_ERROR_MESSAGE] nvarchar(2000) NULL,
        [REPLAY_OF_QUEUE_ITEM_ID] bigint NULL,
        CONSTRAINT [PK_QUEUE_ITEM_ARCHIVE] PRIMARY KEY ([ID])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070447_InitialApplicationSchema'
)
BEGIN
    CREATE TABLE [NQ].[QUEUE_METRIC_MINUTE] (
        [ID] bigint NOT NULL IDENTITY,
        [QUEUE_DEFINITION_ID] int NOT NULL,
        [BUCKET_START_UTC] datetime2(0) NOT NULL,
        [ENQUEUED_COUNT] int NOT NULL,
        [SUCCEEDED_COUNT] int NOT NULL,
        [FAILED_COUNT] int NOT NULL,
        [DEAD_LETTERED_COUNT] int NOT NULL,
        [TOTAL_DURATION_MILLISECONDS] bigint NOT NULL,
        CONSTRAINT [PK_QUEUE_METRIC_MINUTE] PRIMARY KEY ([ID])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070447_InitialApplicationSchema'
)
BEGIN
    CREATE TABLE [AUTH].[ROLE] (
        [ID] uniqueidentifier NOT NULL,
        [DESCRIPTION] nvarchar(500) NULL,
        [CREATED_AT_UTC] datetime2(7) NOT NULL,
        [NAME] nvarchar(256) NULL,
        [NORMALIZED_NAME] nvarchar(256) NULL,
        [CONCURRENCY_STAMP] nvarchar(256) NULL,
        CONSTRAINT [PK_ROLE] PRIMARY KEY ([ID])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070447_InitialApplicationSchema'
)
BEGIN
    CREATE TABLE [AUTH].[USER] (
        [ID] uniqueidentifier NOT NULL,
        [DISPLAY_NAME] nvarchar(150) NOT NULL,
        [IS_ACTIVE] bit NOT NULL DEFAULT CAST(1 AS bit),
        [MUST_CHANGE_PASSWORD] bit NOT NULL,
        [CREATED_AT_UTC] datetime2(7) NOT NULL,
        [LAST_LOGIN_AT_UTC] datetime2(7) NULL,
        [ROW_VERSION] rowversion NOT NULL,
        [USER_NAME] nvarchar(256) NULL,
        [NORMALIZED_USER_NAME] nvarchar(256) NULL,
        [EMAIL] nvarchar(256) NULL,
        [NORMALIZED_EMAIL] nvarchar(256) NULL,
        [EMAIL_CONFIRMED] bit NOT NULL,
        [PASSWORD_HASH] nvarchar(2000) NULL,
        [SECURITY_STAMP] nvarchar(256) NULL,
        [CONCURRENCY_STAMP] nvarchar(256) NULL,
        [PHONE_NUMBER] nvarchar(50) NULL,
        [PHONE_NUMBER_CONFIRMED] bit NOT NULL,
        [TWO_FACTOR_ENABLED] bit NOT NULL,
        [LOCKOUT_END] datetimeoffset NULL,
        [LOCKOUT_ENABLED] bit NOT NULL,
        [ACCESS_FAILED_COUNT] int NOT NULL,
        CONSTRAINT [PK_USER] PRIMARY KEY ([ID])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070447_InitialApplicationSchema'
)
BEGIN
    CREATE TABLE [AUDIT].[USER_EVENT_LOG] (
        [ID] bigint NOT NULL IDENTITY,
        [USER_ID] uniqueidentifier NULL,
        [EVENT_TYPE] varchar(100) NOT NULL,
        [IS_SUCCESSFUL] bit NOT NULL,
        [DETAIL] nvarchar(2000) NULL,
        [CORRELATION_ID] varchar(100) NULL,
        [IP_ADDRESS] varchar(64) NULL,
        [USER_AGENT] nvarchar(512) NULL,
        [OCCURRED_AT_UTC] datetime2(7) NOT NULL,
        CONSTRAINT [PK_USER_EVENT_LOG] PRIMARY KEY ([ID])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070447_InitialApplicationSchema'
)
BEGIN
    CREATE TABLE [NQ].[WORKER_INSTANCE] (
        [ID] uniqueidentifier NOT NULL,
        [NAME] varchar(200) NOT NULL,
        [MACHINE_NAME] varchar(200) NOT NULL,
        [VERSION] varchar(50) NOT NULL,
        [MAX_CONCURRENCY] int NOT NULL,
        [ACTIVE_COUNT] int NOT NULL,
        [STARTED_AT_UTC] datetime2(7) NOT NULL,
        [LAST_HEARTBEAT_AT_UTC] datetime2(7) NOT NULL,
        [STOPPED_AT_UTC] datetime2(7) NULL,
        CONSTRAINT [PK_WORKER_INSTANCE] PRIMARY KEY ([ID])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070447_InitialApplicationSchema'
)
BEGIN
    CREATE TABLE [AUTH].[API_CLIENT_QUEUE_SCOPE] (
        [ID] bigint NOT NULL IDENTITY,
        [API_CLIENT_ID] uniqueidentifier NOT NULL,
        [QUEUE_DEFINITION_ID] int NOT NULL,
        [CAN_ENQUEUE] bit NOT NULL,
        [CAN_READ] bit NOT NULL,
        CONSTRAINT [PK_API_CLIENT_QUEUE_SCOPE] PRIMARY KEY ([ID]),
        CONSTRAINT [FK_API_CLIENT_QUEUE_SCOPE_CLIENT] FOREIGN KEY ([API_CLIENT_ID]) REFERENCES [AUTH].[API_CLIENT] ([ID]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070447_InitialApplicationSchema'
)
BEGIN
    CREATE TABLE [NQ].[QUEUE_ITEM] (
        [ID] bigint NOT NULL IDENTITY,
        [PUBLIC_ID] uniqueidentifier NOT NULL DEFAULT (NEWID()),
        [QUEUE_DEFINITION_ID] int NOT NULL,
        [INBOX_MESSAGE_ID] bigint NOT NULL,
        [MESSAGE_TYPE] varchar(200) NOT NULL,
        [SCHEMA_VERSION] int NOT NULL,
        [PAYLOAD] nvarchar(max) NOT NULL,
        [IDEMPOTENCY_KEY] varchar(200) NOT NULL,
        [CORRELATION_ID] varchar(100) NULL,
        [PRIORITY] smallint NOT NULL DEFAULT CAST(50 AS smallint),
        [STATUS] tinyint NOT NULL,
        [ATTEMPT_COUNT] int NOT NULL DEFAULT 0,
        [ENQUEUED_AT_UTC] datetime2(7) NOT NULL,
        [AVAILABLE_AT_UTC] datetime2(7) NOT NULL,
        [CLAIMED_AT_UTC] datetime2(7) NULL,
        [LEASE_EXPIRES_AT_UTC] datetime2(7) NULL,
        [COMPLETED_AT_UTC] datetime2(7) NULL,
        [CANCELLATION_REQUESTED_AT_UTC] datetime2(7) NULL,
        [WORKER_INSTANCE_ID] uniqueidentifier NULL,
        [LOCK_TOKEN] uniqueidentifier NULL,
        [LEASE_GENERATION] bigint NOT NULL DEFAULT CAST(0 AS bigint),
        [LAST_ERROR_CODE] varchar(100) NULL,
        [LAST_ERROR_MESSAGE] nvarchar(2000) NULL,
        [REPLAY_OF_QUEUE_ITEM_ID] bigint NULL,
        [ROW_VERSION] rowversion NOT NULL,
        CONSTRAINT [PK_QUEUE_ITEM] PRIMARY KEY ([ID]),
        CONSTRAINT [CK_QUEUE_ITEM_PAYLOAD_JSON] CHECK (ISJSON([PAYLOAD]) = 1),
        CONSTRAINT [CK_QUEUE_ITEM_PRIORITY] CHECK ([PRIORITY] BETWEEN 0 AND 100),
        CONSTRAINT [CK_QUEUE_ITEM_STATUS] CHECK ([STATUS] BETWEEN 1 AND 5),
        CONSTRAINT [FK_QUEUE_ITEM_INBOX_MESSAGE] FOREIGN KEY ([INBOX_MESSAGE_ID]) REFERENCES [NQ].[INBOX_MESSAGE] ([ID]) ON DELETE NO ACTION,
        CONSTRAINT [FK_QUEUE_ITEM_QUEUE_DEFINITION] FOREIGN KEY ([QUEUE_DEFINITION_ID]) REFERENCES [NQ].[QUEUE_DEFINITION] ([ID]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070447_InitialApplicationSchema'
)
BEGIN
    CREATE TABLE [NQ].[QUEUE_ITEM_ATTEMPT_ARCHIVE] (
        [ID] bigint NOT NULL,
        [QUEUE_ITEM_ARCHIVE_ID] bigint NOT NULL,
        [ATTEMPT_NUMBER] int NOT NULL,
        [WORKER_INSTANCE_ID] uniqueidentifier NOT NULL,
        [STATUS] tinyint NOT NULL,
        [STARTED_AT_UTC] datetime2(7) NOT NULL,
        [COMPLETED_AT_UTC] datetime2(7) NULL,
        [DURATION_MILLISECONDS] bigint NULL,
        [ERROR_CODE] varchar(100) NULL,
        [ERROR_MESSAGE] nvarchar(2000) NULL,
        CONSTRAINT [PK_QUEUE_ITEM_ATTEMPT_ARCHIVE] PRIMARY KEY ([ID]),
        CONSTRAINT [FK_QUEUE_ITEM_ATTEMPT_ARCHIVE_ITEM] FOREIGN KEY ([QUEUE_ITEM_ARCHIVE_ID]) REFERENCES [NQ].[QUEUE_ITEM_ARCHIVE] ([ID]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070447_InitialApplicationSchema'
)
BEGIN
    CREATE TABLE [AUTH].[ROLE_CLAIM] (
        [ID] int NOT NULL IDENTITY,
        [ROLE_ID] uniqueidentifier NOT NULL,
        [CLAIM_TYPE] nvarchar(256) NULL,
        [CLAIM_VALUE] nvarchar(2000) NULL,
        CONSTRAINT [PK_ROLE_CLAIM] PRIMARY KEY ([ID]),
        CONSTRAINT [FK_ROLE_CLAIM_ROLE_ROLE_ID] FOREIGN KEY ([ROLE_ID]) REFERENCES [AUTH].[ROLE] ([ID]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070447_InitialApplicationSchema'
)
BEGIN
    CREATE TABLE [AUTH].[USER_CLAIM] (
        [ID] int NOT NULL IDENTITY,
        [USER_ID] uniqueidentifier NOT NULL,
        [CLAIM_TYPE] nvarchar(256) NULL,
        [CLAIM_VALUE] nvarchar(2000) NULL,
        CONSTRAINT [PK_USER_CLAIM] PRIMARY KEY ([ID]),
        CONSTRAINT [FK_USER_CLAIM_USER_USER_ID] FOREIGN KEY ([USER_ID]) REFERENCES [AUTH].[USER] ([ID]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070447_InitialApplicationSchema'
)
BEGIN
    CREATE TABLE [AUTH].[USER_LOGIN] (
        [LOGIN_PROVIDER] nvarchar(128) NOT NULL,
        [PROVIDER_KEY] nvarchar(128) NOT NULL,
        [PROVIDER_DISPLAY_NAME] nvarchar(256) NULL,
        [USER_ID] uniqueidentifier NOT NULL,
        CONSTRAINT [PK_USER_LOGIN] PRIMARY KEY ([LOGIN_PROVIDER], [PROVIDER_KEY]),
        CONSTRAINT [FK_USER_LOGIN_USER_USER_ID] FOREIGN KEY ([USER_ID]) REFERENCES [AUTH].[USER] ([ID]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070447_InitialApplicationSchema'
)
BEGIN
    CREATE TABLE [AUTH].[USER_ROLE] (
        [USER_ID] uniqueidentifier NOT NULL,
        [ROLE_ID] uniqueidentifier NOT NULL,
        CONSTRAINT [PK_USER_ROLE] PRIMARY KEY ([USER_ID], [ROLE_ID]),
        CONSTRAINT [FK_USER_ROLE_ROLE_ROLE_ID] FOREIGN KEY ([ROLE_ID]) REFERENCES [AUTH].[ROLE] ([ID]) ON DELETE CASCADE,
        CONSTRAINT [FK_USER_ROLE_USER_USER_ID] FOREIGN KEY ([USER_ID]) REFERENCES [AUTH].[USER] ([ID]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070447_InitialApplicationSchema'
)
BEGIN
    CREATE TABLE [AUTH].[USER_TOKEN] (
        [USER_ID] uniqueidentifier NOT NULL,
        [LOGIN_PROVIDER] nvarchar(128) NOT NULL,
        [NAME] nvarchar(128) NOT NULL,
        [VALUE] nvarchar(2000) NULL,
        CONSTRAINT [PK_USER_TOKEN] PRIMARY KEY ([USER_ID], [LOGIN_PROVIDER], [NAME]),
        CONSTRAINT [FK_USER_TOKEN_USER_USER_ID] FOREIGN KEY ([USER_ID]) REFERENCES [AUTH].[USER] ([ID]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070447_InitialApplicationSchema'
)
BEGIN
    CREATE TABLE [NQ].[QUEUE_ITEM_ATTEMPT] (
        [ID] bigint NOT NULL IDENTITY,
        [QUEUE_ITEM_ID] bigint NOT NULL,
        [ATTEMPT_NUMBER] int NOT NULL,
        [WORKER_INSTANCE_ID] uniqueidentifier NOT NULL,
        [LOCK_TOKEN] uniqueidentifier NOT NULL,
        [LEASE_GENERATION] bigint NOT NULL,
        [STATUS] tinyint NOT NULL,
        [STARTED_AT_UTC] datetime2(7) NOT NULL,
        [COMPLETED_AT_UTC] datetime2(7) NULL,
        [DURATION_MILLISECONDS] bigint NULL,
        [ERROR_CODE] varchar(100) NULL,
        [ERROR_MESSAGE] nvarchar(2000) NULL,
        [ERROR_DETAIL] nvarchar(max) NULL,
        CONSTRAINT [PK_QUEUE_ITEM_ATTEMPT] PRIMARY KEY ([ID]),
        CONSTRAINT [FK_QUEUE_ITEM_ATTEMPT_QUEUE_ITEM] FOREIGN KEY ([QUEUE_ITEM_ID]) REFERENCES [NQ].[QUEUE_ITEM] ([ID]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070447_InitialApplicationSchema'
)
BEGIN
    CREATE UNIQUE INDEX [UX_API_CLIENT_KEY_PREFIX] ON [AUTH].[API_CLIENT] ([KEY_PREFIX]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070447_InitialApplicationSchema'
)
BEGIN
    CREATE UNIQUE INDEX [UX_API_CLIENT_QUEUE_SCOPE] ON [AUTH].[API_CLIENT_QUEUE_SCOPE] ([API_CLIENT_ID], [QUEUE_DEFINITION_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070447_InitialApplicationSchema'
)
BEGIN
    CREATE INDEX [IX_AUDIT_LOG_ENTITY] ON [AUDIT].[AUDIT_LOG] ([ENTITY_TYPE], [ENTITY_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070447_InitialApplicationSchema'
)
BEGIN
    CREATE INDEX [IX_AUDIT_LOG_OCCURRED] ON [AUDIT].[AUDIT_LOG] ([OCCURRED_AT_UTC]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070447_InitialApplicationSchema'
)
BEGIN
    CREATE UNIQUE INDEX [UX_INBOX_MESSAGE_IDEMPOTENCY] ON [NQ].[INBOX_MESSAGE] ([PRODUCER_ID], [IDEMPOTENCY_KEY]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070447_InitialApplicationSchema'
)
BEGIN
    CREATE UNIQUE INDEX [UX_QUEUE_DEFINITION_NAME] ON [NQ].[QUEUE_DEFINITION] ([NAME]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070447_InitialApplicationSchema'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_QUEUE_ITEM_CLAIM] ON [NQ].[QUEUE_ITEM] ([QUEUE_DEFINITION_ID], [STATUS], [AVAILABLE_AT_UTC], [PRIORITY], [ENQUEUED_AT_UTC], [ID]) WHERE [STATUS] IN (1, 2)');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070447_InitialApplicationSchema'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_QUEUE_ITEM_EXPIRED_LEASE] ON [NQ].[QUEUE_ITEM] ([STATUS], [LEASE_EXPIRES_AT_UTC]) WHERE [STATUS] = 2');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070447_InitialApplicationSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_QUEUE_ITEM_INBOX_MESSAGE_ID] ON [NQ].[QUEUE_ITEM] ([INBOX_MESSAGE_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070447_InitialApplicationSchema'
)
BEGIN
    CREATE UNIQUE INDEX [UX_QUEUE_ITEM_PUBLIC_ID] ON [NQ].[QUEUE_ITEM] ([PUBLIC_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070447_InitialApplicationSchema'
)
BEGIN
    CREATE INDEX [IX_QUEUE_ITEM_ARCHIVE_QUEUE_COMPLETED] ON [NQ].[QUEUE_ITEM_ARCHIVE] ([QUEUE_DEFINITION_ID], [COMPLETED_AT_UTC]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070447_InitialApplicationSchema'
)
BEGIN
    CREATE UNIQUE INDEX [UX_QUEUE_ITEM_ARCHIVE_PUBLIC_ID] ON [NQ].[QUEUE_ITEM_ARCHIVE] ([PUBLIC_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070447_InitialApplicationSchema'
)
BEGIN
    CREATE UNIQUE INDEX [UX_QUEUE_ITEM_ATTEMPT_NUMBER] ON [NQ].[QUEUE_ITEM_ATTEMPT] ([QUEUE_ITEM_ID], [ATTEMPT_NUMBER]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070447_InitialApplicationSchema'
)
BEGIN
    CREATE INDEX [IX_QUEUE_ITEM_ATTEMPT_ARCHIVE_QUEUE_ITEM_ARCHIVE_ID] ON [NQ].[QUEUE_ITEM_ATTEMPT_ARCHIVE] ([QUEUE_ITEM_ARCHIVE_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070447_InitialApplicationSchema'
)
BEGIN
    CREATE UNIQUE INDEX [UX_QUEUE_METRIC_MINUTE_BUCKET] ON [NQ].[QUEUE_METRIC_MINUTE] ([QUEUE_DEFINITION_ID], [BUCKET_START_UTC]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070447_InitialApplicationSchema'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_ROLE_NORMALIZED_NAME] ON [AUTH].[ROLE] ([NORMALIZED_NAME]) WHERE [NORMALIZED_NAME] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070447_InitialApplicationSchema'
)
BEGIN
    CREATE INDEX [IX_ROLE_CLAIM_ROLE_ID] ON [AUTH].[ROLE_CLAIM] ([ROLE_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070447_InitialApplicationSchema'
)
BEGIN
    CREATE INDEX [IX_USER_NORMALIZED_EMAIL] ON [AUTH].[USER] ([NORMALIZED_EMAIL]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070447_InitialApplicationSchema'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_USER_NORMALIZED_USER_NAME] ON [AUTH].[USER] ([NORMALIZED_USER_NAME]) WHERE [NORMALIZED_USER_NAME] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070447_InitialApplicationSchema'
)
BEGIN
    CREATE INDEX [IX_USER_CLAIM_USER_ID] ON [AUTH].[USER_CLAIM] ([USER_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070447_InitialApplicationSchema'
)
BEGIN
    CREATE INDEX [IX_USER_EVENT_LOG_OCCURRED] ON [AUDIT].[USER_EVENT_LOG] ([OCCURRED_AT_UTC]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070447_InitialApplicationSchema'
)
BEGIN
    CREATE INDEX [IX_USER_EVENT_LOG_USER_OCCURRED] ON [AUDIT].[USER_EVENT_LOG] ([USER_ID], [OCCURRED_AT_UTC]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070447_InitialApplicationSchema'
)
BEGIN
    CREATE INDEX [IX_USER_LOGIN_USER_ID] ON [AUTH].[USER_LOGIN] ([USER_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070447_InitialApplicationSchema'
)
BEGIN
    CREATE INDEX [IX_USER_ROLE_ROLE_ID] ON [AUTH].[USER_ROLE] ([ROLE_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070447_InitialApplicationSchema'
)
BEGIN
    CREATE INDEX [IX_WORKER_INSTANCE_HEARTBEAT] ON [NQ].[WORKER_INSTANCE] ([LAST_HEARTBEAT_AT_UTC]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260725070447_InitialApplicationSchema'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260725070447_InitialApplicationSchema', N'10.0.10');
END;

COMMIT;
GO

