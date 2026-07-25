import { describe, expect, it } from "vitest"
import { dhakaInputFromUtc, dhakaInputToUtc, statusLabel } from "./utils"

describe("statusLabel", () => {
  it("formats public uppercase queue states", () => {
    expect(statusLabel("DEAD_LETTERED")).toBe("DEAD LETTERED")
    expect(statusLabel("PROCESSING")).toBe("PROCESSING")
  })
})

describe("Bangladesh time input conversion", () => {
  it("round-trips UTC through the Asia/Dhaka input boundary", () => {
    const utc = "2026-07-25T06:30:45.000Z"
    const localInput = dhakaInputFromUtc(utc)

    expect(localInput).toBe("2026-07-25T12:30:45")
    expect(dhakaInputToUtc(localInput)).toBe("2026-07-25T06:30:45.000Z")
  })
})
