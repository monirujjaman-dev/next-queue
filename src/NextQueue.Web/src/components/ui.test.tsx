// @vitest-environment jsdom
import { describe, expect, it } from "vitest"
import { render, screen } from "@testing-library/react"
import { Button, Field, Input, Spinner } from "./ui"

describe("UI primitives", () => {
  it("renders an accessible button", () => {
    render(<Button>Pause queue</Button>)
    expect(screen.getByRole("button", { name: "Pause queue" })).toBeTruthy()
  })

  it("associates field text and validation feedback with an input", () => {
    render(
      <Field label="Queue name" error="Queue name is required.">
        <Input aria-label="Queue name" />
      </Field>,
    )
    expect(screen.getByLabelText("Queue name")).toBeTruthy()
    expect(screen.getByText("Queue name is required.")).toBeTruthy()
  })

  it("announces component loading state to assistive technology", () => {
    render(<Spinner label="Loading queue health" showLabel />)

    expect(screen.getByRole("status").textContent).toContain("Loading queue health")
  })
})
