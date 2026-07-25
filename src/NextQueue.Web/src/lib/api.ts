export class ApiError extends Error {
  status: number
  details?: Record<string, string[]>

  constructor(
    message: string,
    status: number,
    details?: Record<string, string[]>,
  ) {
    super(message)
    this.status = status
    this.details = details
  }
}

let antiforgeryToken: string | undefined
let antiforgeryTokenRequest: Promise<string> | undefined

export function resetAntiforgeryToken() {
  antiforgeryToken = undefined
  antiforgeryTokenRequest = undefined
}

type QueryRequestContext = {
  readonly signal: AbortSignal
}

/**
 * Strict Mode deliberately detaches and reattaches query observers during
 * development. Avoid consuming TanStack Query's abort signal in that mode so
 * the pending request remains cached and the remount reuses the same promise.
 * Production builds still cancel requests that no longer have an observer.
 */
export function queryRequestOptions(context: QueryRequestContext): RequestInit {
  return import.meta.env.DEV ? {} : { signal: context.signal }
}

async function getAntiforgeryToken() {
  if (antiforgeryToken) return antiforgeryToken
  if (!antiforgeryTokenRequest) {
    antiforgeryTokenRequest = fetch(
      "/api/v1/auth/antiforgery",
      { credentials: "include" },
    ).then(async (response) => {
      if (!response.ok)
        throw new ApiError("Unable to initialize a secure session.", response.status)
      antiforgeryToken = (await response.json() as { token: string }).token
      return antiforgeryToken
    }).finally(() => {
      antiforgeryTokenRequest = undefined
    })
  }
  return antiforgeryTokenRequest
}

export async function api<T>(
  path: string,
  options: RequestInit & { mutation?: boolean } = {},
): Promise<T> {
  const headers = new Headers(options.headers)
  if (!headers.has("Accept")) headers.set("Accept", "application/json")
  if (options.body && !headers.has("Content-Type")) headers.set("Content-Type", "application/json")
  if (options.mutation) headers.set("X-XSRF-TOKEN", await getAntiforgeryToken())

  const response = await fetch(path, {
    ...options,
    headers,
    credentials: "include",
  })
  if (!response.ok) {
    const problem = await response.json().catch(() => undefined) as
      | { title?: string; detail?: string; errors?: Record<string, string[]> }
      | undefined
    throw new ApiError(
      problem?.detail ?? problem?.title ?? `Request failed (${response.status})`,
      response.status,
      problem?.errors,
    )
  }
  if (response.status === 204) return undefined as T
  return response.json() as Promise<T>
}

export type CurrentUser = {
  id: string
  email: string
  displayName: string
  mustChangePassword: boolean
  roles: string[]
}

export type ProcessingMode = "AT_LEAST_ONCE" | "TRANSACTIONAL_SAME_DATABASE"
export type BackoffStrategy = "FIXED" | "LINEAR" | "EXPONENTIAL"
export type QueueItemStatus =
  | "PENDING"
  | "PROCESSING"
  | "SUCCEEDED"
  | "DEAD_LETTERED"
  | "CANCELLED"

export type QueueDefinition = {
  id: number
  name: string
  displayName: string
  description?: string
  processingMode: ProcessingMode
  isEnabled: boolean
  isPaused: boolean
  maxConcurrency: number
  batchSize: number
  leaseSeconds: number
  heartbeatSeconds: number
  maxAttempts: number
  backoffStrategy: BackoffStrategy
  initialRetryDelaySeconds: number
  maximumRetryDelaySeconds: number
  payloadLimitBytes: number
  hotRetentionDays: number
  archiveRetentionDays: number
  rowVersion: string
}

export type QueueHealth = {
  name: string
  isPaused: boolean
  pending: number
  processing: number
  deadLettered: number
  successRate: number
  averageDurationMilliseconds: number
}

export type DashboardTotals = {
  pending: number
  processing: number
  succeededLast24Hours: number
  failedLast24Hours: number
  deadLettered: number
}

export type WorkerHealth = {
  healthyWorkers: number
  staleWorkers: number
}

export type ThroughputPoint = {
  bucketStartUtc: string
  enqueued: number
  succeeded: number
  failed: number
}

export type Dashboard = DashboardTotals & WorkerHealth & {
  queues: QueueHealth[]
  throughput: ThroughputPoint[]
}

export type QueueItem = {
  id: number
  publicId: string
  queueName: string
  messageType: string
  status: QueueItemStatus
  attemptCount: number
  priority: number
  enqueuedAtUtc: string
  availableAtUtc: string
  completedAtUtc?: string
  correlationId?: string
}

export type QueueItemAttempt = {
  attemptNumber: number
  status: string
  worker: string
  startedAtUtc: string
  completedAtUtc?: string
  durationMilliseconds?: number
  errorCode?: string
  errorMessage?: string
}

export type QueueItemDetail = {
  item: QueueItem
  schemaVersion: number
  payload?: string
  idempotencyKey: string
  lastErrorCode?: string
  lastErrorMessage?: string
  workerInstanceId?: string
  leaseExpiresAtUtc?: string
  leaseGeneration: number
  replayOfQueueItemId?: number
  rowVersion: string
  attempts: QueueItemAttempt[]
}

export type ReplayQueueItemResult = {
  queueItemId: string
}

export type Worker = {
  id: string
  name: string
  machineName: string
  version: string
  maxConcurrency: number
  activeCount: number
  startedAtUtc: string
  lastHeartbeatAtUtc: string
  isStale: boolean
}

export type ApiClientSummary = {
  clientId: string
  name: string
  keyPrefix: string
  isEnabled: boolean
  expiresAtUtc?: string
  lastUsedAtUtc?: string
  createdAtUtc: string
  queueNames: string[]
  rowVersion: string
}

export type AuditEntry = {
  id: number
  actorName: string
  action: string
  entityType: string
  entityId?: string
  correlationId?: string
  ipAddress?: string
  occurredAtUtc: string
}

export type AuditLogDetail = AuditEntry & {
  userId?: string
  beforeJson?: string
  afterJson?: string
  traceId?: string
}
