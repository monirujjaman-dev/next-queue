// @vitest-environment jsdom
import { StrictMode } from "react"
import { afterEach, describe, expect, it, vi } from "vitest"
import { cleanup, render, screen, waitFor } from "@testing-library/react"
import {
  QueryClient,
  QueryClientProvider,
  useQuery,
} from "@tanstack/react-query"
import { api, queryRequestOptions } from "./api"

afterEach(() => {
  cleanup()
  vi.unstubAllGlobals()
})

describe("query HTTP requests", () => {
  it("reuses the pending request during a Strict Mode development remount", async () => {
    let completeRequest: ((response: Response) => void) | undefined
    const pendingResponse = new Promise<Response>((resolve) => {
      completeRequest = resolve
    })
    const fetchMock = vi.fn(
      (_input: RequestInfo | URL, _init?: RequestInit) => pendingResponse,
    )
    vi.stubGlobal("fetch", fetchMock)

    const queryClient = new QueryClient({
      defaultOptions: { queries: { retry: false } },
    })

    function Probe() {
      const query = useQuery({
        queryKey: ["strict-mode-request"],
        queryFn: (context) => api<{ value: string }>(
          "/api/test",
          queryRequestOptions(context),
        ),
      })
      return <span>{query.data?.value ?? "Loading"}</span>
    }

    render(
      <StrictMode>
        <QueryClientProvider client={queryClient}>
          <Probe />
        </QueryClientProvider>
      </StrictMode>,
    )

    await waitFor(() => expect(fetchMock).toHaveBeenCalledTimes(1))
    expect(fetchMock.mock.calls[0]?.[1]?.signal).toBeUndefined()

    completeRequest?.({
      ok: true,
      status: 200,
      json: async () => ({ value: "Ready" }),
    } as Response)

    expect(await screen.findByText("Ready")).toBeTruthy()
    expect(fetchMock).toHaveBeenCalledTimes(1)
  })
})
