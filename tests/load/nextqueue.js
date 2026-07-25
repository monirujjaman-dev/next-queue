import http from "k6/http"
import { check } from "k6"
import { Counter, Trend } from "k6/metrics"

const enqueueLatency = new Trend("nextqueue_enqueue_latency", true)
const enqueueFailures = new Counter("nextqueue_enqueue_failures")
const baseUrl = __ENV.NEXTQUEUE_BASE_URL || "https://localhost:7147"
const apiKey = __ENV.NEXTQUEUE_API_KEY || "nq_e14357cb099daed6_qoqWV1JrAorY8mVckAyrJ3egEhdKh2keL2WhzuA6PTg"
const queueName = __ENV.NEXTQUEUE_QUEUE || "LOAD.TEST"
const rate = Number(__ENV.NEXTQUEUE_RATE || 1000)
const duration = __ENV.NEXTQUEUE_DURATION || "1m"
const runId = __ENV.NEXTQUEUE_RUN_ID || `${Date.now()}`

if (!baseUrl || !apiKey)
  throw new Error("NEXTQUEUE_BASE_URL and NEXTQUEUE_API_KEY are required.")

export const options = {
  scenarios: {
    enqueue: {
      executor: "constant-arrival-rate",
      rate,
      timeUnit: "1s",
      duration,
      preAllocatedVUs: Math.max(200, Math.ceil(rate / 2)),
      maxVUs: Math.max(2000, rate * 2),
    },
  },
  thresholds: {
    http_req_failed: ["rate<0.001"],
    nextqueue_enqueue_failures: ["count==0"],
    nextqueue_enqueue_latency: ["p(95)<250", "p(99)<750"],
    dropped_iterations: ["count==0"],
  },
  discardResponseBodies: true,
}

export default function () {
  const idempotencyKey = `${runId}-${__VU}-${__ITER}-${Date.now()}`
  const response = http.post(
    `${baseUrl}/api/v1/queues/${queueName}/items`,
    JSON.stringify({
      messageType: "SYSTEM.PROBE",
      schemaVersion: 1,
      payload: { message: "reference load", source: runId },
      correlationId: idempotencyKey,
      priority: 50,
    }),
    {
      headers: {
        "Content-Type": "application/json",
        "X-API-Key": apiKey,
        "Idempotency-Key": idempotencyKey,
      },
      tags: { operation: "enqueue" },
    },
  )
  enqueueLatency.add(response.timings.duration)
  const accepted = check(response, {
    "enqueue accepted": (result) => result.status === 202 || result.status === 200,
  })
  if (!accepted) enqueueFailures.add(1)
}
