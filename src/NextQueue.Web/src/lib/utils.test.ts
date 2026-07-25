import { describe, expect, it } from "vitest"
import { statusLabel } from "./utils"

describe("statusLabel", () => {
  it("formats public uppercase queue states", () => {
    expect(statusLabel("DEAD_LETTERED")).toBe("DEAD LETTERED")
    expect(statusLabel("PROCESSING")).toBe("PROCESSING")
  })
})
