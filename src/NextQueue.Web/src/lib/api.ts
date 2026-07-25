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

export function resetAntiforgeryToken() {
  antiforgeryToken = undefined
}

async function getAntiforgeryToken() {
  if (antiforgeryToken) return antiforgeryToken
  const response = await fetch("/api/v1/auth/antiforgery", { credentials: "include" })
  if (!response.ok) throw new ApiError("Unable to initialize a secure session.", response.status)
  antiforgeryToken = (await response.json() as { token: string }).token
  return antiforgeryToken
}

export async function api<T>(
  path: string,
  options: RequestInit & { mutation?: boolean } = {},
): Promise<T> {
  const headers = new Headers(options.headers)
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

export type Dashboard = {
  pending: number
  processing: number
  succeededLast24Hours: number
  failedLast24Hours: number
  deadLettered: number
  healthyWorkers: number
  staleWorkers: number
  queues: QueueHealth[]
  throughput: Array<{
    bucketStartUtc: string
    enqueued: number
    succeeded: number
    failed: number
  }>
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
}
