# Next Queue

Next Queue is a SQL Server-backed enterprise work-queue platform for .NET 10. It
provides named queues, distributed workers, bounded parallelism, leasing and
fencing, retries, dead letters, inbox deduplication, local role-based
administration, audit history, and a responsive React operations plane.

The design is intended for organizations that want durable asynchronous
processing without operating a separate broker. SQL Server is both the control
plane and coordination store. The API and workers are separate deployable
processes, so web traffic and processing capacity scale independently.

> **Production qualification:** the repository includes a reference k6 workload
> and SQL verification report for the 1,000 items/second objective. That number is
> a target, not a universal guarantee. Run the documented 15-minute test on the
> exact SQL, network, payload, handler, and worker topology that will be used in
> production before declaring a capacity envelope.

## Guarantees and limitations

### What Next Queue guarantees

- An atomic inbox-and-item insert for both REST and stored-procedure ingress.
- A producer-scoped idempotency key returns the original queue item.
- A queue item has at most one **active, valid lease** at a time.
- Completion, failure, and renewal require the current worker ID, lock token,
  and monotonically increasing lease generation.
- A stale worker cannot finalize queue state after losing ownership.
- Per-queue concurrency is enforced across worker nodes inside a short,
  transaction-owned `sp_getapplock` claim transaction.
- `TRANSACTIONAL_SAME_DATABASE` handlers commit business SQL changes and queue
  completion in one SQL connection and transaction.
- Configuration changes are audited and protected with row-version ETags.
- Application timestamps are UTC `DateTime` values stored as `datetime2(7)`.

### What Next Queue does not guarantee

- `AT_LEAST_ONCE` handlers can run again after a crash. Their external side
  effects must be idempotent or fenced.
- Ordering is best-effort FIFO within priority. Retries, leases, multiple
  workers, and higher-priority work can reorder execution.
- Transactional processing is exactly-once only for effects in the same SQL
  Server database and transaction. Network calls, email, file operations, and
  other external I/O are forbidden in that mode.
- V1 is single-organization and runs trusted, compiled handlers. It is not a
  multi-tenant callback or arbitrary-code platform.
- SQL Server availability remains a platform dependency; no Redis or external
  message broker is used as a fallback.

## Terminology

| Term | Meaning |
|---|---|
| Named queue | Immutable, case-insensitive identifier normalized to uppercase. |
| Inbox message | Producer/idempotency record inserted in the same transaction as the item. |
| Queue item | Durable JSON message and its current lifecycle state. |
| Attempt | Immutable execution history for one claim of an item. |
| Lease | Time-bounded ownership represented by worker ID, lock token, generation, and expiry. |
| Fencing | Rejecting state changes whose token or generation no longer owns the item. |
| Dead letter | Terminal item whose retry budget was exhausted or whose failure is permanent. |
| Replay | A new item linked to an immutable dead-letter original. |
| Hot retention | Time terminal items remain in operational tables; seven days by default. |
| Archive retention | Time archived items remain after archival; 90 days by default. |

## Technology

- .NET 10, ASP.NET Core Minimal APIs, ASP.NET Core Identity
- EF Core 10 for the domain/control plane and migrations
- Dapper for the claim, lease, completion, failure, and enqueue hot path
- SQL Server 2022 or later
- TickerQ 10 with its EF Core SQL operational store
- FluentValidation, Scrutor, Serilog, TimeZoneConverter
- React 19, TypeScript, Vite, Tailwind CSS, shadcn-style Radix primitives
- TanStack Query/Table, React Hook Form, Zod, SignalR, native SVG charts
- OpenTelemetry tracing, health checks, Docker, Kubernetes, IIS, Windows Service

All TickerQ packages are pinned to the same `10.4.0` line. .NET 10 is an LTS
release supported through November 2028; see the
[.NET support policy](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core).

## Solution layout

```text
src/
  NextQueue.Domain/                    Aggregates, entities, invariants, enums
  NextQueue.Application/               CQRS contracts, handlers, validators, ports
  NextQueue.Infrastructure/            EF, Identity, Dapper, audit, time, SQL adapters
  NextQueue.Processing.Abstractions/   Public handler contracts
  NextQueue.Api/                       REST API, auth, SignalR, React production host
  NextQueue.Worker/                    Queue runtime, handler registry, TickerQ jobs
  NextQueue.Web/                       React/TypeScript control plane
tests/
  NextQueue.Domain.UnitTests/
  NextQueue.Architecture.Tests/
  NextQueue.Infrastructure.IntegrationTests/
  NextQueue.Api.Tests/
  load/
database/                              Idempotent deployment and report scripts
deploy/kubernetes/                     Deployments, probes, ingress, PDBs, HPA
deploy/windows/                        IIS template and Windows Service scripts
```

Dependencies point inward:

```mermaid
flowchart LR
    WEB["React Web"] --> API["ASP.NET Core API"]
    API --> APP["Application / CQRS"]
    WORKER["Worker + TickerQ"] --> APP
    WORKER --> CONTRACTS["Processing Abstractions"]
    INFRA["Infrastructure"] --> APP
    INFRA --> DOMAIN["Domain"]
    APP --> DOMAIN
    HANDLERS["Typed handlers"] --> CONTRACTS
    API --> INFRA
    WORKER --> INFRA
    INFRA --> SQL[("SQL Server 2022+")]
```

Architecture tests enforce dependency direction, a dedicated Fluent API
configuration for every concrete domain entity, explicit uppercase database
column metadata, and the absence of application-owned `DateTimeOffset`
properties.

## Processing design

### Claim and execution sequence

```mermaid
sequenceDiagram
    participant P as Producer
    participant A as API / SQL procedure
    participant D as SQL Server
    participant W as Worker
    participant H as Typed handler

    P->>A: Enqueue + idempotency key
    A->>D: Inbox and item in one transaction
    D-->>A: Original or new public item ID
    W->>D: USP_QUEUE_ITEM_CLAIM_BATCH
    Note over W,D: UPDLOCK + READPAST + ROWLOCK<br/>READCOMMITTEDLOCK + transaction applock
    D-->>W: Item + token + generation + expiry
    W->>H: Handle(message, context, cancellation)
    loop Before lease expiry
        W->>D: Renew with token and generation
    end
    alt Handler succeeds and still owns lease
        W->>D: Complete with token and generation
    else Retryable failure
        W->>D: Fail and schedule jittered retry
    else Permanent/exhausted failure
        W->>D: Move to DEAD_LETTERED
    else Lease lost
        W--xH: Cancel handler
        Note over D: Recovery makes item eligible or dead-letters it
    end
```

The worker has a bounded channel whose capacity equals local effective
concurrency. `Worker:MaxConcurrency=0` means `Environment.ProcessorCount`.
Polling visits active queues fairly, claims only capacity that can start
immediately, and exponentially backs off when queues are empty. Queue-specific
batch size and global concurrency remain authoritative in SQL.

At shutdown, the worker stops claiming, drains in-flight work for
`Worker:ShutdownGraceSeconds`, then cancels remaining handlers. Unfinished
items recover after their leases expire.

### State machine

```mermaid
stateDiagram-v2
    [*] --> PENDING: enqueue
    PENDING --> PROCESSING: atomic claim
    PENDING --> CANCELLED: immediate cancellation
    PROCESSING --> SUCCEEDED: fenced completion
    PROCESSING --> PENDING: retryable failure + backoff
    PROCESSING --> PENDING: expired lease recovery
    PROCESSING --> DEAD_LETTERED: permanent/exhausted failure
    PROCESSING --> CANCELLED: cooperative cancellation
    DEAD_LETTERED --> PENDING: replay creates a new linked item
    SUCCEEDED --> [*]
    CANCELLED --> [*]
```

Pausing a queue blocks new claims but does not terminate current work. Disabling
a queue blocks new enqueue operations. `DELETE /api/v1/queues/{name}` performs
a safe soft-disable; it does not delete history.

### Retry calculation

- `FIXED`: `initialDelay`
- `LINEAR`: `initialDelay × attempt`
- `EXPONENTIAL`: `initialDelay × 2^(attempt - 1)`

The result is capped at `MaximumRetryDelaySeconds` and SQL adds ±10% jitter.
`PermanentQueueException` bypasses remaining attempts. Attempts are numbered
when claimed, not when enqueued.

`ADMIN` and `OPERATOR` users can select **Requeue** from a dead-letter row or
**Requeue / Retry** from its detail dialog after correcting the failure cause.
`POST /api/v1/items/{publicId}/replay` never mutates the dead letter: it creates
a new immediately available `PENDING` item with a new public ID and inbox
identity, resets the attempt count, and links `REPLAY_OF_QUEUE_ITEM_ID` to the
immutable original. The confirmation dialog prevents duplicate submissions,
shows failures without closing, and refreshes item and dashboard data after a
successful replay.

### Transactional mode

`ITransactionalQueueMessageHandler<T>` receives the same open `DbConnection`
and `DbTransaction` used for queue completion. The unit of work commits only
after both the business operation and fenced completion succeed. Any exception,
process termination, or stale completion rolls the transaction back. Keep the
transaction short and perform no external I/O.

## Data model

Schemas separate operational concerns:

- `NQ`: queues, hot/archive items and attempts, inbox, workers, metrics.
- `AUTH`: Identity, API clients/scopes, direct SQL producer mappings,
  shared data-protection keys.
- `AUDIT`: append-only audit and user-event logs.
- `TICKER`: TickerQ schedules and execution persistence.

```mermaid
erDiagram
    QUEUE_DEFINITION ||--o{ QUEUE_ITEM : owns
    INBOX_MESSAGE ||--|| QUEUE_ITEM : creates
    QUEUE_ITEM ||--o{ QUEUE_ITEM_ATTEMPT : records
    QUEUE_DEFINITION ||--o{ QUEUE_METRIC_MINUTE : aggregates
    API_CLIENT ||--o{ API_CLIENT_QUEUE_SCOPE : grants
    QUEUE_DEFINITION ||--o{ API_CLIENT_QUEUE_SCOPE : scopes
    APPLICATION_USER }o--o{ APPLICATION_ROLE : assigned
    QUEUE_ITEM_ARCHIVE ||--o{ QUEUE_ITEM_ATTEMPT_ARCHIVE : contains
```

Queue items use `BIGINT` clustered/internal keys and GUID public IDs. Claim and
recovery paths have filtered covering indexes. JSON, status, retry,
concurrency, heartbeat, priority, and retention constraints are also enforced
by SQL. Control-plane reads use read-committed snapshot isolation; the claim
procedure explicitly opts into locking semantics required by `READPAST`.

## Prerequisites

- .NET SDK `10.0.301` or a compatible later 10.0 patch
- Node.js 24 LTS and npm
- SQL Server 2022 or later
- `sqlcmd` for script deployment
- Optional: Docker Desktop, k6, and kubectl

Verify:

```powershell
dotnet --version
node --version
npm --version
sqlcmd -?
```

## Local setup

### 1. Restore and build

```powershell
dotnet restore NextQueue.slnx
dotnet build NextQueue.slnx --no-restore

Set-Location src/NextQueue.Web
npm ci
npm run build
Set-Location ../..
```

The Vite production build is written to `src/NextQueue.Api/wwwroot` and is
served same-origin by ASP.NET Core.

### 2. Create and deploy the database

For Windows/integrated authentication:

```powershell
.\database\Deploy.ps1 -Server "localhost"
```

For SQL authentication, keep the password out of command history:

```powershell
$env:SQLCMDPASSWORD = Read-Host "SQL password" -MaskInput
.\database\Deploy.ps1 -Server "localhost,1433" -UserName "sa"
Remove-Item Env:\SQLCMDPASSWORD
```

Scripts run in this order:

1. `000_DATABASE_OPTIONS.sql` — creates `NextQueue` if needed and enables RCSI.
2. `001_APPLICATION_SCHEMA.sql` — EF idempotent application baseline.
3. `002_TICKER_SCHEMA.sql` — EF idempotent TickerQ baseline.
4. `003_SECURITY_EXTENSION.sql` — direct producer mapping.
5. `010_FUNCTIONS_AND_VIEWS.sql` — retry function and operational views.
6. `020_QUEUE_PROCEDURES.sql` — ingress, claim, lease, completion, recovery,
   maintenance, metrics, and archive procedures.
7. `025_REFERENCE_SEED.sql` — fixed application roles.
8. `030_ROLES_AND_GRANTS.sql` — least-privilege database roles.

All procedures, views, and functions are uppercase and use `USP_`, `VW_`, and
`FN_` prefixes. Re-running the deployment is safe.

### 3. Configure secrets

Development settings point at SQL Server on `localhost,1433`. Override them with
user secrets:

```powershell
dotnet user-secrets set "ConnectionStrings:NextQueue" `
  "Server=localhost,1433;Database=NextQueue;User Id=sa;Password=YOUR_PASSWORD;Encrypt=True;TrustServerCertificate=True" `
  --project src/NextQueue.Api
dotnet user-secrets set "BootstrapAdmin:Email" "admin@example.com" `
  --project src/NextQueue.Api
dotnet user-secrets set "BootstrapAdmin:Password" "OneTime-Strong-Password-123!" `
  --project src/NextQueue.Api

dotnet user-secrets set "ConnectionStrings:NextQueue" `
  "Server=localhost,1433;Database=NextQueue;User Id=sa;Password=YOUR_PASSWORD;Encrypt=True;TrustServerCertificate=True" `
  --project src/NextQueue.Worker
```

The API idempotently seeds `ADMIN`, `OPERATOR`, `AUDITOR`, and `VIEWER`. It
creates the bootstrap administrator only when the configured email does not
exist. The first session is blocked from all operational APIs until the
temporary password is replaced.

### 4. Run

In separate terminals:

```powershell
dotnet run --project src/NextQueue.Api --launch-profile https
dotnet run --project src/NextQueue.Worker
```

For Vite hot reload:

```powershell
Set-Location src/NextQueue.Web
npm run dev
```

Open `http://localhost:5173`. Vite proxies API and SignalR traffic to the HTTPS
API profile. Swagger is available at `/swagger` in Development.

## Configuration reference

Environment variables use ASP.NET Core double-underscore nesting.

| Key | Default | Purpose |
|---|---:|---|
| `ConnectionStrings:NextQueue` | required | SQL connection; encrypt in production. |
| `Database:ApplyMigrationsOnStartup` | `false` | Convenience only; production should deploy reviewed scripts. |
| `Database:InitializeIdentityOnStartup` | `true` (API) | Seeds fixed roles and one-time admin. |
| `BootstrapAdmin:Email` | empty | Initial administrator email. |
| `BootstrapAdmin:Password` | empty | One-time initial password from a secret store. |
| `BootstrapAdmin:DisplayName` | Next Queue Administrator | Initial display name. |
| `DataProtection:PersistKeysToDatabase` | `true` | Shares secure-cookie keys across API replicas. |
| `OperationsBroadcast:Enabled` | `true` | Publishes aggregated SignalR dashboard updates. |
| `Caching:Hybrid:Enabled` | `true` | Enables the HybridCache read-repository decorator. |
| `Caching:Hybrid:ExpirationSeconds` | `300` | Absolute repository-entry lifetime and optional L2 lifetime. |
| `Caching:Hybrid:LocalExpirationSeconds` | `30` | Per-process L1 lifetime; must not exceed the absolute lifetime. |
| `Caching:Hybrid:MaximumPayloadBytes` | `1048576` | Rejects oversized HybridCache values. |
| `Caching:Hybrid:MaximumKeyLength` | `512` | Rejects malformed or unexpectedly large cache keys. |
| `Caching:Output:DashboardSeconds` | `2` | Dashboard response-cache lifetime. |
| `Caching:Output:QueueDefinitionsSeconds` | `30` | Queue list/detail response-cache lifetime. |
| `Caching:Output:OperationalSeconds` | `3` | Worker and time-zone response-cache lifetime. |
| `Caching:Output:ReferenceSeconds` | `300` | Static schedule response-cache lifetime. |
| `Caching:Output:SizeLimitBytes` | `67108864` | Per-API-replica output-cache memory budget. |
| `Caching:Output:MaximumBodySizeBytes` | `1048576` | Maximum response body eligible for output caching. |
| `DefaultTimeZone` | Bangladesh Standard Time | Display/input boundary zone. |
| `Worker:InstanceName` | worker | Human-readable worker identity. |
| `Worker:MaxConcurrency` | `0` | Zero uses logical processor count. |
| `Worker:MinimumPollMilliseconds` | `100` | Poll delay after useful work. |
| `Worker:MaximumPollMilliseconds` | `5000` | Adaptive empty-poll ceiling. |
| `Worker:QueueRefreshSeconds` | `10` | Queue configuration refresh cadence. |
| `Worker:ShutdownGraceSeconds` | `30` | In-flight drain timeout. |

Use separate least-privilege SQL identities for API and worker. Do not put
connection strings in `appsettings*.json`, images, source control, or logs.

## Migrations

The application and TickerQ stores have separate EF contexts:

```powershell
dotnet ef migrations add NAME `
  --project src/NextQueue.Infrastructure `
  --startup-project src/NextQueue.Api `
  --context NextQueueDbContext `
  --output-dir Persistence/Migrations

dotnet ef migrations add NAME `
  --project src/NextQueue.Infrastructure `
  --startup-project src/NextQueue.Api `
  --context NextQueueTickerDbContext `
  --output-dir Persistence/TickerMigrations
```

Generate reviewed, idempotent release artifacts:

```powershell
dotnet ef migrations script --idempotent `
  --project src/NextQueue.Infrastructure `
  --startup-project src/NextQueue.Api `
  --context NextQueueDbContext `
  --output database/001_APPLICATION_SCHEMA.sql

dotnet ef migrations script --idempotent `
  --project src/NextQueue.Infrastructure `
  --startup-project src/NextQueue.Api `
  --context NextQueueTickerDbContext `
  --output database/002_TICKER_SCHEMA.sql
```

Never edit an already deployed migration. Add a forward incremental migration,
regenerate the idempotent aggregate scripts, and review both model snapshots.

## REST API

The API is versioned under `/api/v1`, emits RFC Problem Details, uses keyset
pagination, and serializes all enums as uppercase snake case. UTC timestamps
must include `Z`; offset values such as `+06:00` are rejected.

Important routes:

| Area | Routes |
|---|---|
| Session | `auth/antiforgery`, `login`, `logout`, `me`, `change-password` |
| Queues | list, detail, create, `PUT`, soft-disable, enable, pause, resume |
| Items | enqueue, search, detail/attempts, pending-item `PUT`, cancel, replay |
| Operations | combined dashboard, dashboard totals/worker/queue/throughput panels, workers, schedules, system time zone, SignalR hub |
| Security | users, API clients, audit-log list/detail, user events |
| Health | `/health/live`, `/health/ready` |

The React overview uses `GET /api/v1/dashboard/totals`,
`GET /api/v1/dashboard/workers`, `GET /api/v1/dashboard/queues`, and
`GET /api/v1/dashboard/throughput` concurrently. `GET /api/v1/dashboard`
returns the combined representation and is retained for operational broadcast
and compatibility. All dashboard routes require cookie authentication.

### Enqueue with an API key

```bash
curl -i "https://queue.example.com/api/v1/queues/ORDERS.PROCESS/items" \
  -H "Content-Type: application/json" \
  -H "X-API-Key: nq_PREFIX_SECRET" \
  -H "Idempotency-Key: order-4387-created-v1" \
  --data '{
    "messageType": "ORDER.CREATED",
    "schemaVersion": 1,
    "payload": { "orderId": 4387 },
    "correlationId": "order-4387",
    "priority": 50,
    "availableAtUtc": "2026-07-25T08:00:00.0000000Z"
  }'
```

A new item returns `202 Accepted`; a duplicate producer/key pair returns
`200 OK` with the same `queueItemId` and `"isDuplicate": true`.

### Optimistic queue update

Read the queue and retain its `ETag` header, then:

```bash
curl -X PUT "https://queue.example.com/api/v1/queues/ORDERS.PROCESS" \
  -H 'If-Match: "AAAAAAAAB9E="' \
  -H "X-XSRF-TOKEN: TOKEN_FROM_ANTIFORGERY_ENDPOINT" \
  -H "Content-Type: application/json" \
  -b cookies.txt \
  --data '{
    "displayName": "Order processing",
    "description": "Production order workflow",
    "maxConcurrency": 32,
    "batchSize": 16,
    "leaseSeconds": 120,
    "heartbeatSeconds": 30,
    "maxAttempts": 5,
    "backoffStrategy": "EXPONENTIAL",
    "initialRetryDelaySeconds": 10,
    "maximumRetryDelaySeconds": 900,
    "payloadLimitBytes": 262144,
    "hotRetentionDays": 7,
    "archiveRetentionDays": 90
  }'
```

Missing `If-Match` returns 428. A stale ETag returns 412.

### Inspect and edit a pending item

`GET /api/v1/items/{publicId}` returns the item, payload when the caller's role
permits it, attempt history, immutable processing identity, and a row-version
`ETag`. An `ADMIN` or `OPERATOR` can edit only an item that is still `PENDING`:

```bash
curl -X PUT "https://queue.example.com/api/v1/items/ITEM_PUBLIC_GUID" \
  -H 'If-Match: "AAAAAAAACFM="' \
  -H "X-XSRF-TOKEN: TOKEN_FROM_ANTIFORGERY_ENDPOINT" \
  -H "Content-Type: application/json" \
  -b cookies.txt \
  --data '{
    "payload": { "orderId": 4387, "forceReview": true },
    "correlationId": "order-4387-review",
    "priority": 80,
    "availableAtUtc": "2026-07-25T09:30:00.0000000Z"
  }'
```

The update transaction rechecks `PENDING` status and row version under an
update lock, enforces the queue-specific payload limit, updates the inbox
payload hash, and writes a redacted audit record containing payload hashes
rather than payload content. Queue name, message type, schema version,
idempotency key, attempt history, and lease state cannot be edited. A worker
claim racing the update wins or loses atomically: the item is never modified
after it becomes `PROCESSING`.

Cookie-authenticated mutations require the antiforgery token returned by
`GET /api/v1/auth/antiforgery` in the `X-XSRF-TOKEN` header. The React client
rotates that token after login, password change, and logout.

## Direct SQL producer

Create an API client and queue scopes in the control plane, then map the service
database principal to that client ID:

```sql
INSERT [AUTH].[PRODUCER_DATABASE_PRINCIPAL]
    ([DATABASE_PRINCIPAL_NAME], [API_CLIENT_ID])
VALUES
    (N'MY_DOMAIN\ORDER_PRODUCER$', 'CLIENT_GUID_FROM_CONTROL_PLANE');

ALTER ROLE [NQ_SQL_PRODUCER] ADD MEMBER [MY_DOMAIN\ORDER_PRODUCER$];
```

The producer receives execute-only access:

```sql
EXEC [NQ].[USP_QUEUE_ITEM_ENQUEUE]
    @QUEUE_NAME = 'ORDERS.PROCESS',
    @MESSAGE_TYPE = 'ORDER.CREATED',
    @SCHEMA_VERSION = 1,
    @PAYLOAD = N'{"orderId":4387}',
    @IDEMPOTENCY_KEY = 'order-4387-created-v1',
    @CORRELATION_ID = 'order-4387',
    @PRIORITY = 50,
    @AVAILABLE_AT_UTC = NULL;
```

The procedure derives producer identity with `ORIGINAL_LOGIN()`, verifies its
queue scope and expiry, and does not accept caller-supplied identity. Never
grant direct table access or execution on
`NQ.USP_QUEUE_ITEM_ENQUEUE_INTERNAL`.

## Creating handlers

Message type and schema version are explicit and immutable:

```csharp
using NextQueue.Processing.Abstractions;

[QueueMessage("ORDER.CREATED", 1)]
public sealed record OrderCreatedMessage(long OrderId);

public sealed class OrderCreatedHandler : IQueueMessageHandler<OrderCreatedMessage>
{
    public async Task HandleAsync(
        OrderCreatedMessage message,
        QueueExecutionContext context,
        CancellationToken cancellationToken)
    {
        // External effects must use context.IdempotencyKey or a downstream
        // fence such as context.LeaseGeneration.
        await SendIdempotentlyAsync(
            message.OrderId,
            context.IdempotencyKey,
            cancellationToken);
    }
}
```

For database-only transactional work:

```csharp
using Dapper;
using NextQueue.Processing.Abstractions;
using System.Data.Common;

[QueueMessage("ACCOUNT.CREDIT", 1)]
public sealed record AccountCreditMessage(long AccountId, decimal Amount);

public sealed class AccountCreditHandler
    : ITransactionalQueueMessageHandler<AccountCreditMessage>
{
    public Task HandleAsync(
        AccountCreditMessage message,
        QueueExecutionContext context,
        DbConnection connection,
        DbTransaction transaction,
        CancellationToken cancellationToken) =>
        connection.ExecuteAsync(new CommandDefinition(
            """
            UPDATE [BILLING].[ACCOUNT]
            SET [BALANCE] = [BALANCE] + @Amount
            WHERE [ID] = @AccountId;
            """,
            new { message.AccountId, message.Amount },
            transaction,
            cancellationToken: cancellationToken));
}
```

Place handlers in the Worker assembly or extend its Scrutor scan to a dedicated
handler assembly. Each message class must have one `QueueMessageAttribute`.
Duplicate type/version registrations fail startup. A queue/handler processing
mode mismatch is a permanent failure and is dead-lettered.

Do not catch cancellation caused by lease loss and continue writing. A handler
that detects non-retryable input should throw
`PermanentQueueException(code, message)`. Never log message payloads.

## Authentication and authorization

Authentication uses local ASP.NET Core Identity with same-origin secure,
HTTP-only, strict-SameSite cookies. Data-protection keys are shared in SQL so
sessions survive API pod changes. Controls include:

- 12-character complex-password minimum.
- Five failed attempts and a 15-minute lockout.
- one-time bootstrap and temporary-password enforcement.
- antiforgery validation on cookie-authenticated mutations.
- login and enqueue rate limiting.
- CSP, frame denial, MIME sniff prevention, referrer and permissions policies.
- append-only authentication and security event history.

| Role | Access |
|---|---|
| `ADMIN` | Full configuration, users, credentials, security, and operations. |
| `OPERATOR` | Enqueue, pause/resume, cancel, retry/replay, and operations. |
| `AUDITOR` | Read item history/payloads, audit logs, and security events. |
| `VIEWER` | Dashboards and metadata; no payload or security administration. |

API keys contain 256 bits of random secret material. Only a SHA-256 hash and a
lookup prefix are stored. Show/copy the credential once, store it in a secret
manager, create a replacement with overlapping validity, update producers,
verify use, then disable the old client. Never transmit keys in query strings.
Administrators can change an active client's allowed queues without rotating
its credential. The UI sends an optimistic `If-Match` row-version to
`PUT /api/v1/admin/api-clients/{clientId}/queue-scopes`; permission changes take
effect immediately and are written to both the immutable audit trail and user
event history.

## Audit and logging

The EF save interceptor records before/after configuration and security
mutations with actor, entity, correlation/trace ID, IP, and UTC time. Secret
hashes, passwords, tokens, keys, payloads, cookies, and connection strings are
redacted or excluded. User events include login success/failure, lockout,
logout, password changes, API-key lifecycle, and important operations.

Serilog writes compact structured JSON to stdout and daily rolling JSON files.
Container platforms should ship stdout to a centralized protected sink and
mount `/app/logs` only when local retention is required. Restrict audit access
to `ADMIN` and `AUDITOR`.

## Time-zone behavior

- Storage, contracts, commands, handlers, logs, and SQL procedures use UTC.
- Application-owned domain and public types do not use `DateTimeOffset`.
- JSON timestamps are emitted with `Z`; input must be UTC and end in `Z`.
- SQL materialization applies UTC converters so `DateTime.Kind` is `Utc`.
- The display zone is `Bangladesh Standard Time`.
- TimeZoneConverter maps that ID to `Asia/Dhaka` on Linux.
- Conversion happens only at the browser/input boundary. Scheduling remains UTC.

## React operations plane

The accessible responsive UI includes login, mandatory password replacement,
overview, named queues, queue creation, details, editing and pause/resume, item
explorer with payload/attempt details and guarded pending-item editing, dead
letters, TickerQ schedules, worker fleet, users, API clients, audit logs, user
events, and system settings. Audit rows provide a dedicated detail dialog with
actor/user identity, entity identity, correlation and trace identifiers, IP
address, UTC occurrence time, and formatted before/after values. Detail access
uses `GET /api/v1/admin/audit-logs/{id}` and remains restricted to `ADMIN` and
`AUDITOR`.

Interaction features include:

- light, dark, and system themes persisted locally;
- keyboard command menu with `Ctrl/Cmd+K`;
- responsive navigation, dialogs, toasts, accessible loading spinners, empty/error states;
- live aggregated dashboard updates over SignalR;
- Zod and React Hook Form immediate validation;
- backend FluentValidation as the authoritative boundary;
- row-version conflict handling for queue and pending-item edit dialogs;
- keyset-paginated APIs suitable for virtualized grids.

The browser displays UTC data in `Asia/Dhaka`; the pending-item scheduler input
is explicitly labeled Bangladesh time and is converted back to a `Z` UTC value
before submission. Viewer access deliberately omits payloads. The API limits
payloads and edit operations by role even if a client bypasses the UI.

### Web performance behavior

- The overview starts totals, worker health, queue health, and throughput reads
  in parallel. Every panel renders its own accessible loading spinner and retry
  state, so one slow SQL query does not block the rest of the dashboard.
- The combined `/api/v1/dashboard` contract remains available for aggregated
  SignalR broadcasts. Live updates hydrate the four panel caches without
  issuing redundant browser requests.
- React, forms, query, and UI dependencies are emitted as stable vendor chunks
  so routine application releases do not invalidate every cached dependency.
- SignalR loads after authentication and does not delay the login surface.
- The throughput visualization uses a small accessible native SVG component
  instead of shipping a general-purpose charting runtime.
- Development Strict Mode remounts reuse the pending TanStack Query promise
  instead of aborting one request and sending an identical replacement.
  Production builds still cancel genuinely orphaned requests.
- Client-disconnected API requests are classified as HTTP 499 for request
  logging and are not emitted as unexpected HTTP 500 failures.
- Item correlation search is debounced and the existing result table remains
  visible while the next keyed result loads.
- Repeated Bangladesh date and number formatting reuses module-level
  `Intl` formatters rather than allocating formatters for every table cell.
- Hashed `/assets` responses use one-year immutable caching. `index.html`
  remains non-cacheable so deployments are discovered immediately.
- JavaScript, CSS, and SVG responses support Brotli and gzip compression over
  HTTPS.

### Backend caching model

Next Queue uses caching at two explicit boundaries:

1. **Output cache:** authenticated, non-personalized GET responses for dashboard
   panels, queue definitions, workers, schedules, and time-zone metadata are
   cached after authentication and authorization. Keys vary by URL, query
   string, and normalized role set. User profiles, queue items and payloads,
   audit records, user events, API clients, mutations, non-200 responses, and
   responses that renew an authentication cookie are never output-cached.
2. **Repository cache:** `IQueueDefinitionReadRepository` is decorated by
   `CachedQueueDefinitionReadRepository`. It stores immutable
   `QueueDefinitionModel` values through `HybridCache`; tracked EF aggregates
   used by commands are deliberately never cached or shared across scopes.

HybridCache provides L1 memory caching and request coalescing by default, which
prevents cache stampedes. If an `IDistributedCache` implementation is registered
by a deployment, HybridCache automatically uses it as L2; the baseline does not
add a SQL-backed L2 because reading cached queue configuration from the same SQL
Server would move rather than remove database pressure.

Queue create/update/enable/disable/pause/resume commands invalidate repository
tags only after `IUnitOfWork.SaveChangesAsync` succeeds. The same endpoints evict
queue-definition and dashboard output-cache tags. Cache invalidation failures
are logged but do not convert an already committed database mutation into a
false command failure. Output cache is intentionally local to each API replica;
short lifetimes bound cross-replica staleness unless a distributed
`IOutputCacheStore` is configured.

Implementation behavior follows the Microsoft guidance for
[HybridCache](https://learn.microsoft.com/en-us/aspnet/core/performance/caching/hybrid?view=aspnetcore-10.0)
and
[ASP.NET Core output caching](https://learn.microsoft.com/en-us/aspnet/core/performance/caching/output?view=aspnetcore-10.0).

## TickerQ maintenance

TickerQ persists scheduler state in `TICKER` so multiple worker nodes coordinate
the same jobs:

| Function | Schedule | Purpose |
|---|---|---|
| `RECOVER_EXPIRED_LEASES` | every minute | Recover abandoned processing leases. |
| `ROLLUP_QUEUE_METRICS` | every minute at second 15 | Aggregate dashboard metrics. |
| `ARCHIVE_TERMINAL_ITEMS` | hourly at minute 5 | Move terminal hot items in batches. |
| `PURGE_EXPIRED_ARCHIVE` | daily at 02:30 | Purge archive and 365-day security history. |

V1 exposes these code-defined schedules through the main control plane rather
than treating the separate TickerQ dashboard as the operational UI.

## Docker Compose

Copy `.env.example` to `.env`, replace every value, then:

```bash
docker compose build
docker compose up -d
docker compose ps
```

`database-deploy` waits for SQL and applies all scripts before API/worker
startup. SQL data is in the `nextqueue-sql` volume. The API listens on port
8080.

Secure cookies require HTTPS. Put a TLS reverse proxy in front of port 8080 for
browser use; raw HTTP is suitable only for liveness checks. Production must use
a managed secret store, a non-SA runtime login, certificate-validated SQL TLS,
and durable centralized logs. `docker compose down` preserves the SQL volume;
`docker compose down -v` is destructive and must not be used on valued data.

## Kubernetes runbook

1. Build, scan, sign, and push immutable API and worker image tags.
2. Apply `deploy/kubernetes/namespace.yaml`.
3. Create `nextqueue-secrets` through the cluster secret manager; the example
   file is deliberately nonfunctional.
4. Run the database scripts as a controlled release job using a migration
   identity, not from every pod.
5. Replace image names and the ingress host/TLS secret.
6. Apply config, API, worker, and availability manifests.
7. Watch `/health/ready`, worker heartbeats, dead letters, and backlog.

```bash
kubectl apply -f deploy/kubernetes/namespace.yaml
kubectl apply -f deploy/kubernetes/configmap.yaml
kubectl apply -f deploy/kubernetes/api.yaml
kubectl apply -f deploy/kubernetes/worker.yaml
kubectl apply -f deploy/kubernetes/availability.yaml
kubectl -n next-queue rollout status deployment/nextqueue-api
kubectl -n next-queue rollout status deployment/nextqueue-worker
```

The API has startup, liveness, and SQL readiness probes. Worker liveness checks
the process; operational readiness is the worker heartbeat visible in the
dashboard. PDBs retain API and worker capacity during voluntary disruptions.
Scale workers primarily from backlog age/depth through an external metrics
adapter; CPU HPA alone does not describe queue pressure. Keep aggregate worker
capacity below the tested SQL write/lock envelope.

## Windows deployment runbook

### IIS API and UI

1. Install the .NET 10 Hosting Bundle and URL Rewrite/proxy prerequisites.
2. Build the React assets and publish:

   ```powershell
   Set-Location src/NextQueue.Web
   npm ci
   npm run build
   Set-Location ../..
   dotnet publish src/NextQueue.Api -c Release -o C:\Services\NextQueue\Api
   Copy-Item deploy\windows\web.config C:\Services\NextQueue\Api\web.config
   ```

3. Create a dedicated IIS app pool with **No Managed Code**, load-user-profile
   enabled, and a least-privilege service identity.
4. Grant that identity read/execute on the publish directory and SQL membership
   in `NQ_APP_RUNTIME`.
5. Configure the connection string and bootstrap values through protected
   environment configuration or a secret provider.
6. Bind an organization-issued TLS certificate and force HTTPS.
7. Set application initialization/preload and verify `/health/live` and
   `/health/ready`.

Do not use a web garden. Horizontal IIS nodes are supported because cookies use
the shared SQL data-protection key ring.

### Worker Windows Service

```powershell
dotnet publish src/NextQueue.Worker -c Release -r win-x64 `
  --self-contained false -o C:\Services\NextQueue\Worker

.\deploy\windows\Install-NextQueueWorker.ps1 `
  -PublishDirectory C:\Services\NextQueue\Worker
```

Configure service environment securely, run it as a dedicated service account,
grant SQL membership in `NQ_WORKER_RUNTIME`, then start:

```powershell
Start-Service NextQueueWorker
Get-Service NextQueueWorker
```

The installer configures delayed restart escalation and preserves files on
uninstall. Validate service-account ACLs, certificate trust, log directory
quota, and worker heartbeat before routing production work.

## Scaling and capacity

Start with:

- API: two instances for availability.
- Worker: at least two instances; local concurrency equal to logical CPU count.
- Queue `MaxConcurrency`: bounded by downstream and SQL capacity, not worker count.
- Queue `BatchSize`: no larger than work that can begin immediately.
- Lease: comfortably above expected handler p99 duration.
- Heartbeat: at most one third of lease, usually one quarter.

Monitor pending count, oldest pending age, completion rate, retry rate,
dead-letter rate, claim/completion latency, lease expirations, worker
utilization, SQL log latency, CPU, I/O, lock waits, and connection-pool
saturation. Scale workers only while SQL and downstream headroom remain.

### Reference load test

Create an `AT_LEAST_ONCE` queue named `LOAD.TEST`, scope an API client to it, run
multiple worker nodes, then:

```bash
NEXTQUEUE_BASE_URL=https://queue.example.com \
NEXTQUEUE_API_KEY=nq_PREFIX_SECRET \
NEXTQUEUE_QUEUE=LOAD.TEST \
NEXTQUEUE_RATE=1000 \
NEXTQUEUE_DURATION=15m \
NEXTQUEUE_RUN_ID=release-2026-07-25 \
k6 run tests/load/nextqueue.js
```

After drain completes, set `@RUN_ID` and `@FROM_UTC` in
`database/090_LOAD_TEST_REPORT.sql`. Archive the k6 summary and SQL results with
hardware/topology, payload size, worker count/concurrency, zero lost items,
zero duplicate active claim groups, terminal counts, backlog, latency
percentiles, SQL waits, CPU, I/O, and log usage.

## Monitoring and health

- `/health/live`: process-only; no dependencies.
- `/health/ready`: includes a SQL/schema query.
- `NQ.VW_QUEUE_HEALTH`: backlog and state by queue.
- `NQ.VW_QUEUE_THROUGHPUT`: minute rollups.
- `NQ.VW_DEAD_LETTER`: recent dead letters.
- `NQ.VW_WORKER_STATUS`: heartbeat and stale status.
- SignalR `/hubs/operations`: aggregated summaries, never per-item payload events.

OpenTelemetry instruments ASP.NET and SQL spans. Configure an exporter in the
deployment environment. Correlation and trace IDs flow into structured logs and
audits. Alert on readiness failures, stale workers, oldest pending age,
dead-letter growth, repeated lease expiry, SQL throttling, and archive job
failure.

## Backup, restore, and disaster recovery

- Use SQL full recovery for production.
- Take encrypted full, differential, and transaction-log backups appropriate to
  the business RPO/RTO.
- Back up the whole database; queue, inbox, Identity, data-protection keys,
  audit, and TickerQ state must be transactionally consistent.
- Test point-in-time restore to an isolated server on a schedule.
- After restore, keep API/workers stopped, validate DBCC CHECKDB, migration
  history, data-protection keys, inbox/item counts, and permissions.
- Start one API and one worker, verify health and lease recovery, then scale out.
- A restore can replay work committed after the restore point. Downstream
  idempotency remains mandatory.

For regional DR, use supported SQL Server HA/DR technology with tested failover,
DNS/listener behavior, certificate trust, and connection retry. Never run two
writable queue primaries for the same database.

## Security hardening checklist

- TLS from user to ingress and application to SQL; no trusted-server-certificate
  bypass in production.
- Separate migration, API, worker, and direct-producer database identities.
- Secret manager rotation for SQL credentials, API keys, and bootstrap secret.
- Remove bootstrap password configuration after the account is created.
- Network-policy/firewall access only between required tiers.
- Encrypted database files and backups; protected, immutable audit export.
- Container non-root execution, read-only root filesystem, dropped capabilities,
  image scanning/signing, and pinned immutable tags.
- CSP review when adding any third-party frontend dependency.
- Payloads treated as sensitive data and excluded from logs/traces.
- Restore drills, dependency scanning, penetration testing, and least-privilege
  reviews before production.

## Testing

Run the deterministic suite:

```powershell
dotnet test NextQueue.slnx --no-restore

Set-Location src/NextQueue.Web
npm test
npm run lint
npm run build
```

SQL locking tests require a real SQL Server. They intentionally do not use
SQLite:

```powershell
$env:NEXTQUEUE_INTEGRATION_CONNECTION_STRING = `
  "Server=localhost,1433;Database=NextQueue;User Id=sa;Password=...;Encrypt=True;TrustServerCertificate=True"
dotnet test tests/NextQueue.Infrastructure.IntegrationTests
```

The integration suite verifies disjoint parallel claims and stale-token
rejection. Extend it in release CI for worker termination, lease recovery,
concurrent REST/SQL duplicates, transactional rollback, reconnects, poison
messages, cancellation, pause, replay, and multi-node tests. Browser E2E tests
should run against the same SQL-backed deployment used for release smoke tests.

## Upgrade and rollback

1. Back up and verify restore readiness.
2. Run build, unit, architecture, API, React, real-SQL integration, migration
   drift, container, Kubernetes, IIS, and Windows Service smoke checks.
3. Use expand/contract database changes: deploy additive schema first, then
   compatible binaries, backfill, and remove old schema in a later release.
4. Apply reviewed scripts once with the migration identity.
5. Roll API instances, then workers; watch readiness, heartbeats, retry rate,
   expired leases, and backlog.
6. Keep the prior binaries and immutable images.

Binary rollback is safe only while the database remains backward compatible.
SQL migrations are forward-only by default. For a destructive or incompatible
change, rollback requires the rehearsed restore/recovery plan, not an improvised
down migration.

## Troubleshooting

| Symptom | Checks |
|---|---|
| Items remain pending | Queue enabled/not paused, worker heartbeat, handler registration, `AVAILABLE_AT_UTC`, queue/global concurrency. |
| Repeated lease expiry | Handler p99 vs lease, heartbeat failures, SQL latency, thread starvation, cancellation compliance. |
| Completion rejected | Worker lost lease; inspect generation/token history and do not suppress cancellation. |
| Duplicate external effect | Expected at-least-once replay; fix downstream idempotency/fencing. |
| Enqueue returns duplicate | Same producer and idempotency key; response contains original item. |
| 400 timestamp error | Send UTC ISO-8601 ending in `Z`, never an offset. |
| 412 queue update | Reload configuration and retry with its current ETag. |
| 409 item edit | The item was claimed or became terminal; only `PENDING` items can be edited. |
| 412 item edit | Reload item details; another operation changed its row version. |
| 428 after login | Temporary password must be replaced. |
| Browser login does not persist | HTTPS is required for `__Host-` secure cookies; verify proxy forwarded headers and shared keys. |
| Direct SQL producer denied | Principal mapping, API-client enabled/expiry, queue scope, database role, `ORIGINAL_LOGIN()`. |
| Readiness fails | SQL reachability, TLS trust, credentials, schema/migration history, database writable state. |
| Archive job fails | FK/constraint error, log space, batch duration, TickerQ execution history. |

For a stuck item, capture its public ID, queue, status, attempt history,
lease generation, worker heartbeat, correlation ID, and trace ID. Do not paste
payloads or credentials into tickets or logs.

## Further reading

- [TickerQ EF persistence](https://tickerq.net/docs/entity-framework)
- [TickerQ project](https://github.com/Arcenox-co/TickerQ)
- [SQL Server table hints and `READPAST`](https://learn.microsoft.com/en-us/sql/t-sql/queries/hints-transact-sql-table?view=sql-server-ver17)
