using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NextQueue.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialApplicationSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "AUTH");

            migrationBuilder.EnsureSchema(
                name: "AUDIT");

            migrationBuilder.EnsureSchema(
                name: "NQ");

            migrationBuilder.CreateTable(
                name: "API_CLIENT",
                schema: "AUTH",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    NAME = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    KEY_PREFIX = table.Column<string>(type: "varchar(24)", unicode: false, maxLength: 24, nullable: false),
                    SECRET_HASH = table.Column<byte[]>(type: "binary(32)", fixedLength: true, maxLength: 32, nullable: false),
                    IS_ENABLED = table.Column<bool>(type: "bit", nullable: false),
                    EXPIRES_AT_UTC = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    LAST_USED_AT_UTC = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    CREATED_AT_UTC = table.Column<DateTime>(type: "datetime2(7)", nullable: false),
                    UPDATED_AT_UTC = table.Column<DateTime>(type: "datetime2(7)", nullable: false),
                    ROW_VERSION = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_API_CLIENT", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "AUDIT_LOG",
                schema: "AUDIT",
                columns: table => new
                {
                    ID = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    USER_ID = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ACTOR_NAME = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    ACTION = table.Column<string>(type: "varchar(100)", unicode: false, maxLength: 100, nullable: false),
                    ENTITY_TYPE = table.Column<string>(type: "varchar(200)", unicode: false, maxLength: 200, nullable: false),
                    ENTITY_ID = table.Column<string>(type: "varchar(100)", unicode: false, maxLength: 100, nullable: true),
                    BEFORE_JSON = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    AFTER_JSON = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CORRELATION_ID = table.Column<string>(type: "varchar(100)", unicode: false, maxLength: 100, nullable: true),
                    TRACE_ID = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: true),
                    IP_ADDRESS = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: true),
                    OCCURRED_AT_UTC = table.Column<DateTime>(type: "datetime2(7)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AUDIT_LOG", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "DATA_PROTECTION_KEY",
                schema: "AUTH",
                columns: table => new
                {
                    ID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FRIENDLY_NAME = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: true),
                    XML = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DATA_PROTECTION_KEY", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "INBOX_MESSAGE",
                schema: "NQ",
                columns: table => new
                {
                    ID = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PRODUCER_ID = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IDEMPOTENCY_KEY = table.Column<string>(type: "varchar(200)", unicode: false, maxLength: 200, nullable: false),
                    QUEUE_NAME = table.Column<string>(type: "varchar(100)", unicode: false, maxLength: 100, nullable: false),
                    PAYLOAD_HASH = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false),
                    STATUS = table.Column<byte>(type: "tinyint", nullable: false),
                    RECEIVED_AT_UTC = table.Column<DateTime>(type: "datetime2(7)", nullable: false),
                    ENQUEUED_AT_UTC = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    REJECTION_REASON = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_INBOX_MESSAGE", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "QUEUE_DEFINITION",
                schema: "NQ",
                columns: table => new
                {
                    ID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    NAME = table.Column<string>(type: "varchar(100)", unicode: false, maxLength: 100, nullable: false),
                    DISPLAY_NAME = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    DESCRIPTION = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    PROCESSING_MODE = table.Column<byte>(type: "tinyint", nullable: false),
                    IS_ENABLED = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    IS_PAUSED = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    MAX_CONCURRENCY = table.Column<int>(type: "int", nullable: false),
                    BATCH_SIZE = table.Column<int>(type: "int", nullable: false),
                    LEASE_SECONDS = table.Column<int>(type: "int", nullable: false),
                    HEARTBEAT_SECONDS = table.Column<int>(type: "int", nullable: false),
                    MAX_ATTEMPTS = table.Column<int>(type: "int", nullable: false),
                    BACKOFF_STRATEGY = table.Column<byte>(type: "tinyint", nullable: false),
                    INITIAL_RETRY_DELAY_SECONDS = table.Column<int>(type: "int", nullable: false),
                    MAXIMUM_RETRY_DELAY_SECONDS = table.Column<int>(type: "int", nullable: false),
                    PAYLOAD_LIMIT_BYTES = table.Column<int>(type: "int", nullable: false, defaultValue: 262144),
                    HOT_RETENTION_DAYS = table.Column<int>(type: "int", nullable: false, defaultValue: 7),
                    ARCHIVE_RETENTION_DAYS = table.Column<int>(type: "int", nullable: false, defaultValue: 90),
                    CREATED_AT_UTC = table.Column<DateTime>(type: "datetime2(7)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    UPDATED_AT_UTC = table.Column<DateTime>(type: "datetime2(7)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    ROW_VERSION = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QUEUE_DEFINITION", x => x.ID);
                    table.CheckConstraint("CK_QUEUE_DEFINITION_CONCURRENCY", "[MAX_CONCURRENCY] BETWEEN 1 AND 10000");
                    table.CheckConstraint("CK_QUEUE_DEFINITION_HEARTBEAT", "[HEARTBEAT_SECONDS] >= 5 AND [HEARTBEAT_SECONDS] * 3 <= [LEASE_SECONDS]");
                    table.CheckConstraint("CK_QUEUE_DEFINITION_RETENTION", "[HOT_RETENTION_DAYS] >= 1 AND [ARCHIVE_RETENTION_DAYS] >= [HOT_RETENTION_DAYS]");
                });

            migrationBuilder.CreateTable(
                name: "QUEUE_ITEM_ARCHIVE",
                schema: "NQ",
                columns: table => new
                {
                    ID = table.Column<long>(type: "bigint", nullable: false),
                    PUBLIC_ID = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    QUEUE_DEFINITION_ID = table.Column<int>(type: "int", nullable: false),
                    QUEUE_NAME = table.Column<string>(type: "varchar(100)", unicode: false, maxLength: 100, nullable: false),
                    MESSAGE_TYPE = table.Column<string>(type: "varchar(200)", unicode: false, maxLength: 200, nullable: false),
                    SCHEMA_VERSION = table.Column<int>(type: "int", nullable: false),
                    PAYLOAD = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    IDEMPOTENCY_KEY = table.Column<string>(type: "varchar(200)", unicode: false, maxLength: 200, nullable: false),
                    CORRELATION_ID = table.Column<string>(type: "varchar(100)", unicode: false, maxLength: 100, nullable: true),
                    STATUS = table.Column<byte>(type: "tinyint", nullable: false),
                    ATTEMPT_COUNT = table.Column<int>(type: "int", nullable: false),
                    ENQUEUED_AT_UTC = table.Column<DateTime>(type: "datetime2(7)", nullable: false),
                    COMPLETED_AT_UTC = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    ARCHIVED_AT_UTC = table.Column<DateTime>(type: "datetime2(7)", nullable: false),
                    LAST_ERROR_CODE = table.Column<string>(type: "varchar(100)", unicode: false, maxLength: 100, nullable: true),
                    LAST_ERROR_MESSAGE = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    REPLAY_OF_QUEUE_ITEM_ID = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QUEUE_ITEM_ARCHIVE", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "QUEUE_METRIC_MINUTE",
                schema: "NQ",
                columns: table => new
                {
                    ID = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    QUEUE_DEFINITION_ID = table.Column<int>(type: "int", nullable: false),
                    BUCKET_START_UTC = table.Column<DateTime>(type: "datetime2(0)", nullable: false),
                    ENQUEUED_COUNT = table.Column<int>(type: "int", nullable: false),
                    SUCCEEDED_COUNT = table.Column<int>(type: "int", nullable: false),
                    FAILED_COUNT = table.Column<int>(type: "int", nullable: false),
                    DEAD_LETTERED_COUNT = table.Column<int>(type: "int", nullable: false),
                    TOTAL_DURATION_MILLISECONDS = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QUEUE_METRIC_MINUTE", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "ROLE",
                schema: "AUTH",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DESCRIPTION = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CREATED_AT_UTC = table.Column<DateTime>(type: "datetime2(7)", nullable: false),
                    NAME = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    NORMALIZED_NAME = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    CONCURRENCY_STAMP = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ROLE", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "USER",
                schema: "AUTH",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DISPLAY_NAME = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    MUST_CHANGE_PASSWORD = table.Column<bool>(type: "bit", nullable: false),
                    CREATED_AT_UTC = table.Column<DateTime>(type: "datetime2(7)", nullable: false),
                    LAST_LOGIN_AT_UTC = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    ROW_VERSION = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    USER_NAME = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    NORMALIZED_USER_NAME = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    EMAIL = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    NORMALIZED_EMAIL = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    EMAIL_CONFIRMED = table.Column<bool>(type: "bit", nullable: false),
                    PASSWORD_HASH = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    SECURITY_STAMP = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    CONCURRENCY_STAMP = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    PHONE_NUMBER = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    PHONE_NUMBER_CONFIRMED = table.Column<bool>(type: "bit", nullable: false),
                    TWO_FACTOR_ENABLED = table.Column<bool>(type: "bit", nullable: false),
                    LOCKOUT_END = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    LOCKOUT_ENABLED = table.Column<bool>(type: "bit", nullable: false),
                    ACCESS_FAILED_COUNT = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_USER", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "USER_EVENT_LOG",
                schema: "AUDIT",
                columns: table => new
                {
                    ID = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    USER_ID = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    EVENT_TYPE = table.Column<string>(type: "varchar(100)", unicode: false, maxLength: 100, nullable: false),
                    IS_SUCCESSFUL = table.Column<bool>(type: "bit", nullable: false),
                    DETAIL = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    CORRELATION_ID = table.Column<string>(type: "varchar(100)", unicode: false, maxLength: 100, nullable: true),
                    IP_ADDRESS = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: true),
                    USER_AGENT = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: true),
                    OCCURRED_AT_UTC = table.Column<DateTime>(type: "datetime2(7)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_USER_EVENT_LOG", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "WORKER_INSTANCE",
                schema: "NQ",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    NAME = table.Column<string>(type: "varchar(200)", unicode: false, maxLength: 200, nullable: false),
                    MACHINE_NAME = table.Column<string>(type: "varchar(200)", unicode: false, maxLength: 200, nullable: false),
                    VERSION = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: false),
                    MAX_CONCURRENCY = table.Column<int>(type: "int", nullable: false),
                    ACTIVE_COUNT = table.Column<int>(type: "int", nullable: false),
                    STARTED_AT_UTC = table.Column<DateTime>(type: "datetime2(7)", nullable: false),
                    LAST_HEARTBEAT_AT_UTC = table.Column<DateTime>(type: "datetime2(7)", nullable: false),
                    STOPPED_AT_UTC = table.Column<DateTime>(type: "datetime2(7)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WORKER_INSTANCE", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "API_CLIENT_QUEUE_SCOPE",
                schema: "AUTH",
                columns: table => new
                {
                    ID = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    API_CLIENT_ID = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    QUEUE_DEFINITION_ID = table.Column<int>(type: "int", nullable: false),
                    CAN_ENQUEUE = table.Column<bool>(type: "bit", nullable: false),
                    CAN_READ = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_API_CLIENT_QUEUE_SCOPE", x => x.ID);
                    table.ForeignKey(
                        name: "FK_API_CLIENT_QUEUE_SCOPE_CLIENT",
                        column: x => x.API_CLIENT_ID,
                        principalSchema: "AUTH",
                        principalTable: "API_CLIENT",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "QUEUE_ITEM",
                schema: "NQ",
                columns: table => new
                {
                    ID = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PUBLIC_ID = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWID()"),
                    QUEUE_DEFINITION_ID = table.Column<int>(type: "int", nullable: false),
                    INBOX_MESSAGE_ID = table.Column<long>(type: "bigint", nullable: false),
                    MESSAGE_TYPE = table.Column<string>(type: "varchar(200)", unicode: false, maxLength: 200, nullable: false),
                    SCHEMA_VERSION = table.Column<int>(type: "int", nullable: false),
                    PAYLOAD = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    IDEMPOTENCY_KEY = table.Column<string>(type: "varchar(200)", unicode: false, maxLength: 200, nullable: false),
                    CORRELATION_ID = table.Column<string>(type: "varchar(100)", unicode: false, maxLength: 100, nullable: true),
                    PRIORITY = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)50),
                    STATUS = table.Column<byte>(type: "tinyint", nullable: false),
                    ATTEMPT_COUNT = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    ENQUEUED_AT_UTC = table.Column<DateTime>(type: "datetime2(7)", nullable: false),
                    AVAILABLE_AT_UTC = table.Column<DateTime>(type: "datetime2(7)", nullable: false),
                    CLAIMED_AT_UTC = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    LEASE_EXPIRES_AT_UTC = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    COMPLETED_AT_UTC = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    CANCELLATION_REQUESTED_AT_UTC = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    WORKER_INSTANCE_ID = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LOCK_TOKEN = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LEASE_GENERATION = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                    LAST_ERROR_CODE = table.Column<string>(type: "varchar(100)", unicode: false, maxLength: 100, nullable: true),
                    LAST_ERROR_MESSAGE = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    REPLAY_OF_QUEUE_ITEM_ID = table.Column<long>(type: "bigint", nullable: true),
                    ROW_VERSION = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QUEUE_ITEM", x => x.ID);
                    table.CheckConstraint("CK_QUEUE_ITEM_PAYLOAD_JSON", "ISJSON([PAYLOAD]) = 1");
                    table.CheckConstraint("CK_QUEUE_ITEM_PRIORITY", "[PRIORITY] BETWEEN 0 AND 100");
                    table.CheckConstraint("CK_QUEUE_ITEM_STATUS", "[STATUS] BETWEEN 1 AND 5");
                    table.ForeignKey(
                        name: "FK_QUEUE_ITEM_INBOX_MESSAGE",
                        column: x => x.INBOX_MESSAGE_ID,
                        principalSchema: "NQ",
                        principalTable: "INBOX_MESSAGE",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_QUEUE_ITEM_QUEUE_DEFINITION",
                        column: x => x.QUEUE_DEFINITION_ID,
                        principalSchema: "NQ",
                        principalTable: "QUEUE_DEFINITION",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "QUEUE_ITEM_ATTEMPT_ARCHIVE",
                schema: "NQ",
                columns: table => new
                {
                    ID = table.Column<long>(type: "bigint", nullable: false),
                    QUEUE_ITEM_ARCHIVE_ID = table.Column<long>(type: "bigint", nullable: false),
                    ATTEMPT_NUMBER = table.Column<int>(type: "int", nullable: false),
                    WORKER_INSTANCE_ID = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    STATUS = table.Column<byte>(type: "tinyint", nullable: false),
                    STARTED_AT_UTC = table.Column<DateTime>(type: "datetime2(7)", nullable: false),
                    COMPLETED_AT_UTC = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    DURATION_MILLISECONDS = table.Column<long>(type: "bigint", nullable: true),
                    ERROR_CODE = table.Column<string>(type: "varchar(100)", unicode: false, maxLength: 100, nullable: true),
                    ERROR_MESSAGE = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QUEUE_ITEM_ATTEMPT_ARCHIVE", x => x.ID);
                    table.ForeignKey(
                        name: "FK_QUEUE_ITEM_ATTEMPT_ARCHIVE_ITEM",
                        column: x => x.QUEUE_ITEM_ARCHIVE_ID,
                        principalSchema: "NQ",
                        principalTable: "QUEUE_ITEM_ARCHIVE",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ROLE_CLAIM",
                schema: "AUTH",
                columns: table => new
                {
                    ID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ROLE_ID = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CLAIM_TYPE = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    CLAIM_VALUE = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ROLE_CLAIM", x => x.ID);
                    table.ForeignKey(
                        name: "FK_ROLE_CLAIM_ROLE_ROLE_ID",
                        column: x => x.ROLE_ID,
                        principalSchema: "AUTH",
                        principalTable: "ROLE",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "USER_CLAIM",
                schema: "AUTH",
                columns: table => new
                {
                    ID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    USER_ID = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CLAIM_TYPE = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    CLAIM_VALUE = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_USER_CLAIM", x => x.ID);
                    table.ForeignKey(
                        name: "FK_USER_CLAIM_USER_USER_ID",
                        column: x => x.USER_ID,
                        principalSchema: "AUTH",
                        principalTable: "USER",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "USER_LOGIN",
                schema: "AUTH",
                columns: table => new
                {
                    LOGIN_PROVIDER = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    PROVIDER_KEY = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    PROVIDER_DISPLAY_NAME = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    USER_ID = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_USER_LOGIN", x => new { x.LOGIN_PROVIDER, x.PROVIDER_KEY });
                    table.ForeignKey(
                        name: "FK_USER_LOGIN_USER_USER_ID",
                        column: x => x.USER_ID,
                        principalSchema: "AUTH",
                        principalTable: "USER",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "USER_ROLE",
                schema: "AUTH",
                columns: table => new
                {
                    USER_ID = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ROLE_ID = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_USER_ROLE", x => new { x.USER_ID, x.ROLE_ID });
                    table.ForeignKey(
                        name: "FK_USER_ROLE_ROLE_ROLE_ID",
                        column: x => x.ROLE_ID,
                        principalSchema: "AUTH",
                        principalTable: "ROLE",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_USER_ROLE_USER_USER_ID",
                        column: x => x.USER_ID,
                        principalSchema: "AUTH",
                        principalTable: "USER",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "USER_TOKEN",
                schema: "AUTH",
                columns: table => new
                {
                    USER_ID = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LOGIN_PROVIDER = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    NAME = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    VALUE = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_USER_TOKEN", x => new { x.USER_ID, x.LOGIN_PROVIDER, x.NAME });
                    table.ForeignKey(
                        name: "FK_USER_TOKEN_USER_USER_ID",
                        column: x => x.USER_ID,
                        principalSchema: "AUTH",
                        principalTable: "USER",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "QUEUE_ITEM_ATTEMPT",
                schema: "NQ",
                columns: table => new
                {
                    ID = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    QUEUE_ITEM_ID = table.Column<long>(type: "bigint", nullable: false),
                    ATTEMPT_NUMBER = table.Column<int>(type: "int", nullable: false),
                    WORKER_INSTANCE_ID = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LOCK_TOKEN = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LEASE_GENERATION = table.Column<long>(type: "bigint", nullable: false),
                    STATUS = table.Column<byte>(type: "tinyint", nullable: false),
                    STARTED_AT_UTC = table.Column<DateTime>(type: "datetime2(7)", nullable: false),
                    COMPLETED_AT_UTC = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    DURATION_MILLISECONDS = table.Column<long>(type: "bigint", nullable: true),
                    ERROR_CODE = table.Column<string>(type: "varchar(100)", unicode: false, maxLength: 100, nullable: true),
                    ERROR_MESSAGE = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    ERROR_DETAIL = table.Column<string>(type: "nvarchar(max)", maxLength: 8000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QUEUE_ITEM_ATTEMPT", x => x.ID);
                    table.ForeignKey(
                        name: "FK_QUEUE_ITEM_ATTEMPT_QUEUE_ITEM",
                        column: x => x.QUEUE_ITEM_ID,
                        principalSchema: "NQ",
                        principalTable: "QUEUE_ITEM",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "UX_API_CLIENT_KEY_PREFIX",
                schema: "AUTH",
                table: "API_CLIENT",
                column: "KEY_PREFIX",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_API_CLIENT_QUEUE_SCOPE",
                schema: "AUTH",
                table: "API_CLIENT_QUEUE_SCOPE",
                columns: new[] { "API_CLIENT_ID", "QUEUE_DEFINITION_ID" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AUDIT_LOG_ENTITY",
                schema: "AUDIT",
                table: "AUDIT_LOG",
                columns: new[] { "ENTITY_TYPE", "ENTITY_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_AUDIT_LOG_OCCURRED",
                schema: "AUDIT",
                table: "AUDIT_LOG",
                column: "OCCURRED_AT_UTC");

            migrationBuilder.CreateIndex(
                name: "UX_INBOX_MESSAGE_IDEMPOTENCY",
                schema: "NQ",
                table: "INBOX_MESSAGE",
                columns: new[] { "PRODUCER_ID", "IDEMPOTENCY_KEY" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_QUEUE_DEFINITION_NAME",
                schema: "NQ",
                table: "QUEUE_DEFINITION",
                column: "NAME",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_QUEUE_ITEM_CLAIM",
                schema: "NQ",
                table: "QUEUE_ITEM",
                columns: new[] { "QUEUE_DEFINITION_ID", "STATUS", "AVAILABLE_AT_UTC", "PRIORITY", "ENQUEUED_AT_UTC", "ID" },
                filter: "[STATUS] IN (1, 2)");

            migrationBuilder.CreateIndex(
                name: "IX_QUEUE_ITEM_EXPIRED_LEASE",
                schema: "NQ",
                table: "QUEUE_ITEM",
                columns: new[] { "STATUS", "LEASE_EXPIRES_AT_UTC" },
                filter: "[STATUS] = 2");

            migrationBuilder.CreateIndex(
                name: "IX_QUEUE_ITEM_INBOX_MESSAGE_ID",
                schema: "NQ",
                table: "QUEUE_ITEM",
                column: "INBOX_MESSAGE_ID",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_QUEUE_ITEM_PUBLIC_ID",
                schema: "NQ",
                table: "QUEUE_ITEM",
                column: "PUBLIC_ID",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_QUEUE_ITEM_ARCHIVE_QUEUE_COMPLETED",
                schema: "NQ",
                table: "QUEUE_ITEM_ARCHIVE",
                columns: new[] { "QUEUE_DEFINITION_ID", "COMPLETED_AT_UTC" });

            migrationBuilder.CreateIndex(
                name: "UX_QUEUE_ITEM_ARCHIVE_PUBLIC_ID",
                schema: "NQ",
                table: "QUEUE_ITEM_ARCHIVE",
                column: "PUBLIC_ID",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_QUEUE_ITEM_ATTEMPT_NUMBER",
                schema: "NQ",
                table: "QUEUE_ITEM_ATTEMPT",
                columns: new[] { "QUEUE_ITEM_ID", "ATTEMPT_NUMBER" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_QUEUE_ITEM_ATTEMPT_ARCHIVE_QUEUE_ITEM_ARCHIVE_ID",
                schema: "NQ",
                table: "QUEUE_ITEM_ATTEMPT_ARCHIVE",
                column: "QUEUE_ITEM_ARCHIVE_ID");

            migrationBuilder.CreateIndex(
                name: "UX_QUEUE_METRIC_MINUTE_BUCKET",
                schema: "NQ",
                table: "QUEUE_METRIC_MINUTE",
                columns: new[] { "QUEUE_DEFINITION_ID", "BUCKET_START_UTC" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_ROLE_NORMALIZED_NAME",
                schema: "AUTH",
                table: "ROLE",
                column: "NORMALIZED_NAME",
                unique: true,
                filter: "[NORMALIZED_NAME] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ROLE_CLAIM_ROLE_ID",
                schema: "AUTH",
                table: "ROLE_CLAIM",
                column: "ROLE_ID");

            migrationBuilder.CreateIndex(
                name: "IX_USER_NORMALIZED_EMAIL",
                schema: "AUTH",
                table: "USER",
                column: "NORMALIZED_EMAIL");

            migrationBuilder.CreateIndex(
                name: "UX_USER_NORMALIZED_USER_NAME",
                schema: "AUTH",
                table: "USER",
                column: "NORMALIZED_USER_NAME",
                unique: true,
                filter: "[NORMALIZED_USER_NAME] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_USER_CLAIM_USER_ID",
                schema: "AUTH",
                table: "USER_CLAIM",
                column: "USER_ID");

            migrationBuilder.CreateIndex(
                name: "IX_USER_EVENT_LOG_OCCURRED",
                schema: "AUDIT",
                table: "USER_EVENT_LOG",
                column: "OCCURRED_AT_UTC");

            migrationBuilder.CreateIndex(
                name: "IX_USER_EVENT_LOG_USER_OCCURRED",
                schema: "AUDIT",
                table: "USER_EVENT_LOG",
                columns: new[] { "USER_ID", "OCCURRED_AT_UTC" });

            migrationBuilder.CreateIndex(
                name: "IX_USER_LOGIN_USER_ID",
                schema: "AUTH",
                table: "USER_LOGIN",
                column: "USER_ID");

            migrationBuilder.CreateIndex(
                name: "IX_USER_ROLE_ROLE_ID",
                schema: "AUTH",
                table: "USER_ROLE",
                column: "ROLE_ID");

            migrationBuilder.CreateIndex(
                name: "IX_WORKER_INSTANCE_HEARTBEAT",
                schema: "NQ",
                table: "WORKER_INSTANCE",
                column: "LAST_HEARTBEAT_AT_UTC");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "API_CLIENT_QUEUE_SCOPE",
                schema: "AUTH");

            migrationBuilder.DropTable(
                name: "AUDIT_LOG",
                schema: "AUDIT");

            migrationBuilder.DropTable(
                name: "DATA_PROTECTION_KEY",
                schema: "AUTH");

            migrationBuilder.DropTable(
                name: "QUEUE_ITEM_ATTEMPT",
                schema: "NQ");

            migrationBuilder.DropTable(
                name: "QUEUE_ITEM_ATTEMPT_ARCHIVE",
                schema: "NQ");

            migrationBuilder.DropTable(
                name: "QUEUE_METRIC_MINUTE",
                schema: "NQ");

            migrationBuilder.DropTable(
                name: "ROLE_CLAIM",
                schema: "AUTH");

            migrationBuilder.DropTable(
                name: "USER_CLAIM",
                schema: "AUTH");

            migrationBuilder.DropTable(
                name: "USER_EVENT_LOG",
                schema: "AUDIT");

            migrationBuilder.DropTable(
                name: "USER_LOGIN",
                schema: "AUTH");

            migrationBuilder.DropTable(
                name: "USER_ROLE",
                schema: "AUTH");

            migrationBuilder.DropTable(
                name: "USER_TOKEN",
                schema: "AUTH");

            migrationBuilder.DropTable(
                name: "WORKER_INSTANCE",
                schema: "NQ");

            migrationBuilder.DropTable(
                name: "API_CLIENT",
                schema: "AUTH");

            migrationBuilder.DropTable(
                name: "QUEUE_ITEM",
                schema: "NQ");

            migrationBuilder.DropTable(
                name: "QUEUE_ITEM_ARCHIVE",
                schema: "NQ");

            migrationBuilder.DropTable(
                name: "ROLE",
                schema: "AUTH");

            migrationBuilder.DropTable(
                name: "USER",
                schema: "AUTH");

            migrationBuilder.DropTable(
                name: "INBOX_MESSAGE",
                schema: "NQ");

            migrationBuilder.DropTable(
                name: "QUEUE_DEFINITION",
                schema: "NQ");
        }
    }
}
