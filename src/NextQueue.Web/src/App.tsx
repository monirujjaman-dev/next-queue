import * as React from "react"
import { useForm } from "react-hook-form"
import { z } from "zod"
import {
  keepPreviousData, useMutation, useQuery, useQueryClient,
} from "@tanstack/react-query"
import {
  Activity, AlertTriangle, Archive, Blocks, Boxes, CheckCircle2, ChevronRight,
  CircleGauge, Clock3, Command, Cpu, Eye, FileClock, KeyRound, ListFilter,
  Loader2, LogOut, Menu, Moon, Pause, Pencil, Play, Plus, RefreshCw, Search,
  RotateCcw, Server, Settings, ShieldCheck, Sun, Users, Workflow, XCircle,
} from "lucide-react"
import { toast } from "sonner"
import { useTheme } from "./components/ThemeProvider"
import {
  Badge, Button, Card, Dialog, DialogContent, DialogDescription, DialogTitle,
  DialogTrigger, Field, Input, Spinner, Textarea,
} from "./components/ui"
import {
  ApiError, api, queryRequestOptions, resetAntiforgeryToken,
  type ApiClientSummary, type AuditEntry, type AuditLogDetail, type CurrentUser,
  type Dashboard, type DashboardTotals, type QueueDefinition, type QueueHealth,
  type QueueItem, type QueueItemDetail, type ReplayQueueItemResult,
  type ThroughputPoint, type Worker, type WorkerHealth,
} from "./lib/api"
import {
  cn, dhakaInputFromUtc, dhakaInputToUtc, formatDate, formatNumber, statusLabel,
} from "./lib/utils"

type Page =
  | "overview" | "queues" | "items" | "dead-letters" | "schedules"
  | "workers" | "users" | "api-clients" | "audit" | "events" | "settings"

type LogEntry = Partial<AuditEntry> & {
  id: number
  occurredAtUtc: string
  eventType?: string
  isSuccessful?: boolean
  detail?: string
}

const nav: Array<{ page: Page; label: string; icon: React.ElementType; section?: string }> = [
  { page: "overview", label: "Overview", icon: CircleGauge, section: "Operate" },
  { page: "queues", label: "Queues", icon: Workflow },
  { page: "items", label: "Queue items", icon: Blocks },
  { page: "dead-letters", label: "Dead letters", icon: AlertTriangle },
  { page: "schedules", label: "Schedules", icon: Clock3 },
  { page: "workers", label: "Workers", icon: Cpu },
  { page: "users", label: "Users & roles", icon: Users, section: "Administration" },
  { page: "api-clients", label: "API clients", icon: KeyRound },
  { page: "audit", label: "Audit log", icon: ShieldCheck },
  { page: "events", label: "User events", icon: FileClock },
  { page: "settings", label: "Settings", icon: Settings },
]

const ThroughputChart = React.lazy(() => import("./components/ThroughputChart"))

function getInitialPage(): Page {
  const candidate = window.location.hash.slice(1) as Page
  return nav.some((item) => item.page === candidate) ? candidate : "overview"
}

export default function App() {
  const me = useQuery({
    queryKey: ["me"],
    queryFn: (context) => api<CurrentUser>(
      "/api/v1/auth/me",
      queryRequestOptions(context),
    ),
    retry: false,
  })

  if (me.isLoading) return <LoadingScreen />
  if (me.isError || !me.data) return <LoginScreen />
  return <AuthenticatedApp user={me.data} />
}

function LoginScreen() {
  const queryClient = useQueryClient()
  const schema = z.object({
    email: z.string().email("Enter a valid email address."),
    password: z.string().min(8, "Password must be at least 8 characters."),
    rememberMe: z.boolean(),
  })
  type LoginValues = z.infer<typeof schema>
  const form = useForm<LoginValues>({
    defaultValues: { email: "", password: "", rememberMe: false },
  })
  const login = useMutation({
    mutationFn: (values: LoginValues) => api<CurrentUser>("/api/v1/auth/login", {
      method: "POST",
      mutation: true,
      body: JSON.stringify(values),
    }),
    onSuccess: (user) => {
      resetAntiforgeryToken()
      queryClient.setQueryData(["me"], user)
    },
    onError: (error: ApiError) => form.setError("root", { message: error.message }),
  })

  const submit = form.handleSubmit((values) => {
    const result = schema.safeParse(values)
    if (!result.success) {
      for (const issue of result.error.issues) {
        const field = issue.path[0] as keyof LoginValues
        form.setError(field, { message: issue.message })
      }
      return
    }
    login.mutate(result.data)
  })

  return (
    <main className="grid min-h-screen lg:grid-cols-[1.05fr_.95fr]">
      <section className="relative hidden overflow-hidden bg-slate-950 p-12 text-white lg:flex lg:flex-col lg:justify-between">
        <div className="absolute -right-32 -top-32 size-96 rounded-full bg-indigo-600/25 blur-3xl" />
        <div className="relative flex items-center gap-3">
          <Logo />
          <div>
            <p className="font-bold">Next Queue</p>
            <p className="text-xs text-slate-400">Enterprise operations plane</p>
          </div>
        </div>
        <div className="relative max-w-xl">
          <Badge className="mb-5 bg-indigo-500/15 text-indigo-300">SQL-coordinated processing</Badge>
          <h1 className="text-5xl font-bold tracking-tight">Control every message.<br />Trust every handoff.</h1>
          <p className="mt-6 max-w-lg text-lg leading-8 text-slate-300">
            Operate named queues, worker fleets, retries, dead letters, schedules, and audit trails from one secure control plane.
          </p>
          <div className="mt-10 grid grid-cols-3 gap-4">
            {[
              ["Leased claims", "No duplicate active ownership"],
              ["Inbox dedupe", "Idempotent producer ingress"],
              ["UTC core", "Bangladesh display time"],
            ].map(([title, copy]) => (
              <div key={title} className="rounded-xl border border-white/10 bg-white/5 p-4">
                <p className="text-sm font-semibold">{title}</p>
                <p className="mt-1 text-xs leading-5 text-slate-400">{copy}</p>
              </div>
            ))}
          </div>
        </div>
        <p className="relative text-xs text-slate-500">Next Queue · Clean Architecture · .NET 10</p>
      </section>
      <section className="flex items-center justify-center p-6">
        <div className="w-full max-w-md">
          <div className="mb-10 flex items-center gap-3 lg:hidden"><Logo /><b>Next Queue</b></div>
          <p className="text-sm font-semibold text-indigo-600">Welcome back</p>
          <h2 className="mt-2 text-3xl font-bold tracking-tight text-slate-950 dark:text-white">Sign in to operations</h2>
          <p className="mt-2 text-sm text-slate-500 dark:text-slate-400">Use your local Next Queue administrator account.</p>
          <form onSubmit={submit} className="mt-8 grid gap-5" noValidate>
            <Field label="Email address" error={form.formState.errors.email?.message}>
              <Input autoFocus autoComplete="username" type="email" placeholder="operator@company.com" {...form.register("email")} />
            </Field>
            <Field label="Password" error={form.formState.errors.password?.message}>
              <Input autoComplete="current-password" type="password" placeholder="••••••••••••" {...form.register("password")} />
            </Field>
            <label className="flex items-center gap-2 text-sm text-slate-600 dark:text-slate-300">
              <input type="checkbox" className="size-4 rounded border-slate-300 accent-indigo-600" {...form.register("rememberMe")} />
              Keep me signed in on this device
            </label>
            {form.formState.errors.root && (
              <div role="alert" className="rounded-lg border border-rose-200 bg-rose-50 p-3 text-sm text-rose-700 dark:border-rose-900 dark:bg-rose-950 dark:text-rose-300">
                {form.formState.errors.root.message}
              </div>
            )}
            <Button type="submit" className="w-full" disabled={login.isPending}>
              {login.isPending && <Loader2 className="size-4 animate-spin" />} Sign in
            </Button>
          </form>
          <p className="mt-8 text-center text-xs text-slate-400">Protected by secure cookies, antiforgery validation, lockout, and role authorization.</p>
        </div>
      </section>
    </main>
  )
}

function AuthenticatedApp({ user }: { user: CurrentUser }) {
  const [page, setPageState] = React.useState<Page>(getInitialPage)
  const [mobileOpen, setMobileOpen] = React.useState(false)
  const [commandOpen, setCommandOpen] = React.useState(false)
  const queryClient = useQueryClient()
  const { theme, setTheme } = useTheme()
  const visibleNav = React.useMemo(
    () => nav.filter((item) => canOpenPage(item.page, user)),
    [user],
  )
  const userInitials = React.useMemo(
    () => user.displayName
      .split(" ")
      .map((part) => part[0])
      .slice(0, 2)
      .join("")
      .toUpperCase(),
    [user.displayName],
  )

  React.useEffect(() => {
    if (!canOpenPage(page, user)) setPageState("overview")
  }, [page, user])

  const setPage = (value: Page) => {
    React.startTransition(() => setPageState(value))
    window.history.replaceState(null, "", `#${value}`)
    setMobileOpen(false)
  }

  React.useEffect(() => {
    const listener = (event: KeyboardEvent) => {
      if ((event.metaKey || event.ctrlKey) && event.key.toLowerCase() === "k") {
        event.preventDefault()
        setCommandOpen((open) => !open)
      }
    }
    window.addEventListener("keydown", listener)
    return () => window.removeEventListener("keydown", listener)
  }, [])

  React.useEffect(() => {
    let disposed = false
    let connection: { stop: () => Promise<void> } | undefined

    void import("@microsoft/signalr")
      .then(({ HubConnectionBuilder }) => {
        if (disposed) return
        const nextConnection = new HubConnectionBuilder()
          .withUrl("/hubs/operations")
          .withAutomaticReconnect()
          .build()
        connection = nextConnection
        nextConnection.on("operations-summary", (summary: Dashboard) => {
          queryClient.setQueryData(["dashboard"], summary)
          queryClient.setQueryData<DashboardTotals>(["dashboard", "totals"], {
            pending: summary.pending,
            processing: summary.processing,
            succeededLast24Hours: summary.succeededLast24Hours,
            failedLast24Hours: summary.failedLast24Hours,
            deadLettered: summary.deadLettered,
          })
          queryClient.setQueryData<WorkerHealth>(["dashboard", "workers"], {
            healthyWorkers: summary.healthyWorkers,
            staleWorkers: summary.staleWorkers,
          })
          queryClient.setQueryData<QueueHealth[]>(["dashboard", "queues"], summary.queues)
          queryClient.setQueryData<ThroughputPoint[]>(["dashboard", "throughput"], summary.throughput)
        })
        return nextConnection.start()
      })
      .catch(() => undefined)

    return () => {
      disposed = true
      if (connection) void connection.stop()
    }
  }, [queryClient])

  const logout = useMutation({
    mutationFn: () => api<void>("/api/v1/auth/logout", { method: "POST", mutation: true }),
    onSuccess: () => {
      resetAntiforgeryToken()
      queryClient.clear()
      window.location.reload()
    },
  })

  return (
    <div className="min-h-screen lg:grid lg:grid-cols-[248px_1fr]">
      <RequiredPasswordChange user={user} />
      {mobileOpen && <button aria-label="Close navigation" className="fixed inset-0 z-30 bg-slate-950/40 lg:hidden" onClick={() => setMobileOpen(false)} />}
      <aside className={cn(
        "fixed inset-y-0 left-0 z-40 flex w-[248px] -translate-x-full flex-col border-r border-slate-200 bg-white p-3 transition-transform dark:border-slate-800 dark:bg-slate-950 lg:sticky lg:top-0 lg:h-screen lg:translate-x-0",
        mobileOpen && "translate-x-0",
      )}>
        <div className="flex h-16 items-center gap-3 px-3">
          <Logo />
          <div><p className="text-sm font-bold text-slate-950 dark:text-white">Next Queue</p><p className="text-[11px] text-slate-400">Operations plane</p></div>
        </div>
        <nav className="mt-3 flex-1 overflow-y-auto">
          {visibleNav.map((item) => (
            <React.Fragment key={item.page}>
              {item.section && <p className="mb-2 mt-5 px-3 text-[10px] font-bold uppercase tracking-[.16em] text-slate-400">{item.section}</p>}
              <button
                onClick={() => setPage(item.page)}
                className={cn(
                  "mb-1 flex h-10 w-full items-center gap-3 rounded-lg px-3 text-left text-sm font-medium transition-colors",
                  page === item.page
                    ? "bg-indigo-50 text-indigo-700 dark:bg-indigo-950 dark:text-indigo-300"
                    : "text-slate-600 hover:bg-slate-100 hover:text-slate-950 dark:text-slate-400 dark:hover:bg-slate-900 dark:hover:text-white",
                )}
              >
                <item.icon className="size-4" />
                {item.label}
                {item.page === "dead-letters" && <span className="ml-auto size-1.5 rounded-full bg-rose-500" />}
              </button>
            </React.Fragment>
          ))}
        </nav>
        <div className="border-t border-slate-200 pt-3 dark:border-slate-800">
          <div className="flex items-center gap-3 rounded-lg p-2">
            <div className="grid size-9 place-items-center rounded-full bg-indigo-100 text-xs font-bold text-indigo-700 dark:bg-indigo-950 dark:text-indigo-300">
              {userInitials}
            </div>
            <div className="min-w-0 flex-1"><p className="truncate text-xs font-semibold">{user.displayName}</p><p className="truncate text-[11px] text-slate-400">{user.roles.join(" · ")}</p></div>
            <Button aria-label="Sign out" size="icon" variant="ghost" className="size-8" onClick={() => logout.mutate()}><LogOut className="size-4" /></Button>
          </div>
        </div>
      </aside>
      <div className="min-w-0">
        <header className="sticky top-0 z-20 flex h-16 items-center gap-3 border-b border-slate-200 bg-white/90 px-4 backdrop-blur dark:border-slate-800 dark:bg-slate-950/85 md:px-6">
          <Button aria-label="Open navigation" size="icon" variant="ghost" className="lg:hidden" onClick={() => setMobileOpen(true)}><Menu className="size-5" /></Button>
          <button onClick={() => setCommandOpen(true)} className="flex h-9 min-w-0 max-w-md flex-1 items-center gap-2 rounded-lg border border-slate-200 bg-slate-50 px-3 text-left text-sm text-slate-400 hover:border-slate-300 dark:border-slate-800 dark:bg-slate-900">
            <Search className="size-4" /><span className="truncate">Search commands and pages</span><kbd className="ml-auto hidden rounded border bg-white px-1.5 py-0.5 text-[10px] text-slate-500 dark:bg-slate-950 sm:block">⌘ K</kbd>
          </button>
          <div className="ml-auto flex items-center gap-2">
            <Badge tone="success"><span className="mr-1 size-1.5 rounded-full bg-emerald-500" />Live</Badge>
            <Button
              aria-label={`Theme: ${theme}`}
              size="icon"
              variant="ghost"
              onClick={() => setTheme(theme === "light" ? "dark" : theme === "dark" ? "system" : "light")}
            >
              {theme === "light" ? <Sun className="size-4" /> : theme === "dark" ? <Moon className="size-4" /> : <Settings className="size-4" />}
            </Button>
          </div>
        </header>
        <main className="mx-auto max-w-[1600px] p-4 md:p-6 lg:p-8">
          <PageContent page={page} user={user} />
        </main>
      </div>
      <Dialog open={commandOpen} onOpenChange={setCommandOpen}>
        <DialogContent className="top-[18%] translate-y-0 p-3">
          <DialogTitle className="sr-only">Command menu</DialogTitle>
          <div className="flex items-center gap-2 border-b px-2 pb-3"><Command className="size-4 text-indigo-500" /><Input autoFocus className="border-0 bg-transparent p-0 shadow-none focus:ring-0" placeholder="Jump to a page…" /></div>
          <div className="max-h-80 overflow-y-auto py-2">
            {visibleNav.map((item) => (
              <button key={item.page} className="flex w-full items-center gap-3 rounded-lg px-3 py-2 text-sm hover:bg-slate-100 dark:hover:bg-slate-800" onClick={() => { setPage(item.page); setCommandOpen(false) }}>
                <item.icon className="size-4 text-slate-400" />{item.label}<ChevronRight className="ml-auto size-3 text-slate-300" />
              </button>
            ))}
          </div>
        </DialogContent>
      </Dialog>
    </div>
  )
}

function canOpenPage(page: Page, user: CurrentUser) {
  if (page === "users" || page === "api-clients")
    return user.roles.includes("ADMIN")
  if (page === "audit" || page === "events")
    return user.roles.some((role) => role === "ADMIN" || role === "AUDITOR")
  return true
}

function RequiredPasswordChange({ user }: { user: CurrentUser }) {
  const queryClient = useQueryClient()
  const schema = z.object({
    currentPassword: z.string().min(1, "Enter your current password."),
    newPassword: z.string()
      .min(8, "Use at least 8 characters.")
      .regex(/[A-Z]/, "Add an uppercase letter.")
      .regex(/[a-z]/, "Add a lowercase letter.")
      .regex(/[0-9]/, "Add a number.")
      .regex(/[^A-Za-z0-9]/, "Add a symbol."),
    confirmPassword: z.string(),
  }).refine((value) => value.newPassword === value.confirmPassword, {
    path: ["confirmPassword"],
    message: "Passwords do not match.",
  })
  type PasswordValues = z.infer<typeof schema>
  const form = useForm<PasswordValues>({
    defaultValues: { currentPassword: "", newPassword: "", confirmPassword: "" },
  })
  const mutation = useMutation({
    mutationFn: (values: PasswordValues) => api<void>("/api/v1/auth/change-password", {
      method: "POST",
      mutation: true,
      body: JSON.stringify(values),
    }),
    onSuccess: () => {
      resetAntiforgeryToken()
      queryClient.setQueryData<CurrentUser>(["me"], { ...user, mustChangePassword: false })
      toast.success("Password changed")
    },
    onError: (error: ApiError) => form.setError("root", { message: error.message }),
  })
  const submit = form.handleSubmit((values) => {
    const result = schema.safeParse(values)
    if (!result.success) {
      for (const issue of result.error.issues)
        form.setError(issue.path[0] as keyof PasswordValues, { message: issue.message })
      return
    }
    mutation.mutate(result.data)
  })

  return (
    <Dialog open={user.mustChangePassword}>
      <DialogContent onEscapeKeyDown={(event) => event.preventDefault()} onPointerDownOutside={(event) => event.preventDefault()}>
        <DialogTitle>Replace the temporary password</DialogTitle>
        <DialogDescription>
          Bootstrap and newly created accounts must choose a private password before using the control plane.
        </DialogDescription>
        <form className="mt-5 space-y-4" onSubmit={submit}>
          <Field label="Current password" error={form.formState.errors.currentPassword?.message}>
            <Input type="password" autoComplete="current-password" {...form.register("currentPassword")} />
          </Field>
          <Field label="New password" error={form.formState.errors.newPassword?.message}>
            <Input type="password" autoComplete="new-password" {...form.register("newPassword")} />
          </Field>
          <Field label="Confirm password" error={form.formState.errors.confirmPassword?.message}>
            <Input type="password" autoComplete="new-password" {...form.register("confirmPassword")} />
          </Field>
          {form.formState.errors.root && <p role="alert" className="text-sm text-rose-600">{form.formState.errors.root.message}</p>}
          <Button className="w-full" disabled={mutation.isPending}>
            {mutation.isPending && <Loader2 className="size-4 animate-spin" />} Change password
          </Button>
        </form>
      </DialogContent>
    </Dialog>
  )
}

function PageContent({ page, user }: { page: Page; user: CurrentUser }) {
  switch (page) {
    case "overview": return <OverviewPage />
    case "queues": return <QueuesPage user={user} />
    case "items": return <ItemsPage user={user} />
    case "dead-letters": return <ItemsPage user={user} deadLetters />
    case "schedules": return <SchedulesPage />
    case "workers": return <WorkersPage />
    case "users": return <UsersPage currentUser={user} />
    case "api-clients": return <ApiClientsPage />
    case "audit": return <LogPage kind="audit-logs" />
    case "events": return <LogPage kind="user-events" />
    case "settings": return <SettingsPage user={user} />
  }
}

function PageHeader({ eyebrow, title, description, actions }: { eyebrow: string; title: string; description: string; actions?: React.ReactNode }) {
  return (
    <div className="mb-6 flex flex-col gap-4 md:flex-row md:items-end">
      <div className="flex-1"><p className="text-xs font-bold uppercase tracking-[.16em] text-indigo-600">{eyebrow}</p><h1 className="mt-1 text-2xl font-bold tracking-tight text-slate-950 dark:text-white">{title}</h1><p className="mt-1 max-w-2xl text-sm text-slate-500 dark:text-slate-400">{description}</p></div>
      {actions && <div className="flex gap-2">{actions}</div>}
    </div>
  )
}

function OverviewPage() {
  const totals = useQuery({
    queryKey: ["dashboard", "totals"],
    queryFn: (context) => api<DashboardTotals>(
      "/api/v1/dashboard/totals",
      queryRequestOptions(context),
    ),
    refetchInterval: 15_000,
  })
  const workers = useQuery({
    queryKey: ["dashboard", "workers"],
    queryFn: (context) => api<WorkerHealth>(
      "/api/v1/dashboard/workers",
      queryRequestOptions(context),
    ),
    refetchInterval: 10_000,
  })
  const queues = useQuery({
    queryKey: ["dashboard", "queues"],
    queryFn: (context) => api<QueueHealth[]>(
      "/api/v1/dashboard/queues",
      queryRequestOptions(context),
    ),
    refetchInterval: 15_000,
  })
  const throughput = useQuery({
    queryKey: ["dashboard", "throughput"],
    queryFn: (context) => api<ThroughputPoint[]>(
      "/api/v1/dashboard/throughput",
      queryRequestOptions(context),
    ),
    refetchInterval: 15_000,
  })
  const isRefreshing = totals.isFetching || workers.isFetching || queues.isFetching || throughput.isFetching
  const refreshAll = () => {
    void Promise.all([
      totals.refetch(),
      workers.refetch(),
      queues.refetch(),
      throughput.refetch(),
    ])
  }

  return (
    <>
      <PageHeader
        eyebrow="Operate"
        title="System overview"
        description="Live queue health, throughput, and worker capacity. Panels load independently and all times display in Bangladesh Standard Time."
        actions={(
          <Button variant="secondary" size="sm" disabled={isRefreshing} onClick={refreshAll}>
            <RefreshCw className={cn("size-3.5", isRefreshing && "animate-spin")} />
            {isRefreshing ? "Refreshing" : "Refresh"}
          </Button>
        )}
      />
      <OverviewMetrics
        data={totals.data}
        error={totals.error}
        loading={totals.isLoading}
        retry={() => totals.refetch()}
      />
      <div className="mt-4 grid gap-4 xl:grid-cols-[1.5fr_1fr]">
        <Card className="p-5">
          <div className="mb-5 flex items-center justify-between"><div><h2 className="font-bold">Throughput</h2><p className="text-xs text-slate-400">Twelve-hour item flow</p></div><Badge tone="info">5s live</Badge></div>
          <div className="h-72">
            {throughput.isLoading ? (
              <Spinner label="Loading throughput" showLabel className="h-full justify-center" />
            ) : throughput.isError || !throughput.data ? (
              <ComponentError error={throughput.error} retry={() => throughput.refetch()} />
            ) : (
              <React.Suspense fallback={<Spinner label="Loading throughput chart" showLabel className="h-full justify-center" />}>
                <ThroughputChart data={throughput.data} />
              </React.Suspense>
            )}
          </div>
        </Card>
        <Card className="p-5">
          <div className="flex items-center justify-between"><div><h2 className="font-bold">Worker fleet</h2><p className="text-xs text-slate-400">Heartbeat within 30 seconds</p></div><Server className="size-4 text-slate-400" /></div>
          <div className="mt-6 min-h-56">
            {workers.isLoading ? (
              <Spinner label="Loading worker health" showLabel className="h-56 justify-center" />
            ) : workers.isError || !workers.data ? (
              <ComponentError error={workers.error} retry={() => workers.refetch()} />
            ) : (
              <div className="grid grid-cols-2 gap-3">
                <div className="rounded-xl bg-emerald-50 p-4 dark:bg-emerald-950/40"><p className="text-2xl font-bold text-emerald-700 dark:text-emerald-300">{workers.data.healthyWorkers}</p><p className="text-xs text-emerald-600">Healthy</p></div>
                <div className="rounded-xl bg-rose-50 p-4 dark:bg-rose-950/40"><p className="text-2xl font-bold text-rose-700 dark:text-rose-300">{workers.data.staleWorkers}</p><p className="text-xs text-rose-600">Stale</p></div>
              </div>
            )}
          </div>
        </Card>
      </div>
      <QueueHealthPanel
        data={queues.data}
        error={queues.error}
        loading={queues.isLoading}
        retry={() => queues.refetch()}
      />
    </>
  )
}

function OverviewMetrics({
  data,
  error,
  loading,
  retry,
}: {
  data?: DashboardTotals
  error: Error | null
  loading: boolean
  retry: () => unknown
}) {
  if (loading) {
    return (
      <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
        {["backlog", "processing", "succeeded", "dead letters"].map((metric) => (
          <Card key={metric} className="grid min-h-32 place-items-center p-5">
            <Spinner label={`Loading ${metric}`} showLabel />
          </Card>
        ))}
      </div>
    )
  }

  if (error || !data) {
    return (
      <Card className="grid min-h-32 place-items-center p-5 sm:col-span-2 xl:col-span-4">
        <ComponentError error={error} retry={retry} />
      </Card>
    )
  }

  const metrics = [
    ["Backlog", data.pending, "Waiting across all active queues", Boxes, "info"],
    ["Processing", data.processing, "Currently leased to workers", Activity, "warning"],
    ["Succeeded", data.succeededLast24Hours, "Completed in the last 24 hours", CheckCircle2, "success"],
    ["Dead letters", data.deadLettered, "Requires operator attention", XCircle, "danger"],
  ] as const

  return (
    <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
      {metrics.map(([label, value, copy, Icon, tone]) => (
        <Card key={label} className="p-5 transition-transform duration-200 hover:-translate-y-0.5 hover:shadow-md">
          <div className="flex items-start justify-between"><div><p className="text-xs font-semibold text-slate-500">{label}</p><p className="mt-2 text-3xl font-bold tracking-tight">{formatNumber(value)}</p></div><div className={cn("rounded-lg p-2", tone === "danger" ? "bg-rose-50 text-rose-600 dark:bg-rose-950" : tone === "success" ? "bg-emerald-50 text-emerald-600 dark:bg-emerald-950" : tone === "warning" ? "bg-amber-50 text-amber-600 dark:bg-amber-950" : "bg-indigo-50 text-indigo-600 dark:bg-indigo-950")}><Icon className="size-4" /></div></div>
          <p className="mt-3 text-xs text-slate-400">{copy}</p>
        </Card>
      ))}
    </div>
  )
}

function QueueHealthPanel({
  data,
  error,
  loading,
  retry,
}: {
  data?: QueueHealth[]
  error: Error | null
  loading: boolean
  retry: () => unknown
}) {
  const [showAll, setShowAll] = React.useState(false)
  const visibleQueues = showAll ? data : data?.slice(0, 6)

  return (
    <Card className="mt-4 p-5">
      <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
        <div><h2 className="font-bold">Queue health</h2><p className="text-xs text-slate-400">Backlog, active work, failure pressure, and recent handler performance</p></div>
        {data && data.length > 6 && (
          <Button size="sm" variant="ghost" onClick={() => setShowAll((current) => !current)}>
            {showAll ? "Show fewer" : `Show all ${data.length}`}
          </Button>
        )}
      </div>
      {loading ? (
        <Spinner label="Loading queue health" showLabel className="min-h-52 justify-center" />
      ) : error || !data ? (
        <ComponentError error={error} retry={retry} className="min-h-52" />
      ) : data.length === 0 ? (
        <EmptyState icon={Workflow} title="No queues have been created" copy="Create a named queue to start tracking workload health." />
      ) : (
        <div className="mt-5 grid gap-3 sm:grid-cols-2 xl:grid-cols-3">
          {visibleQueues?.map((queue) => {
            const successRate = Math.min(100, Math.max(0, queue.successRate))
            return (
              <article key={queue.name} className="rounded-xl border border-slate-200 p-4 transition-colors hover:border-indigo-300 hover:bg-indigo-50/30 dark:border-slate-800 dark:hover:border-indigo-800 dark:hover:bg-indigo-950/20">
                <div className="flex items-center gap-2">
                  <span className={cn("size-2 rounded-full", queue.isPaused ? "bg-amber-500" : "bg-emerald-500")} />
                  <h3 className="min-w-0 flex-1 truncate text-sm font-semibold">{queue.name}</h3>
                  <Badge tone={queue.isPaused ? "warning" : "success"}>{queue.isPaused ? "PAUSED" : "ACTIVE"}</Badge>
                </div>
                <dl className="mt-4 grid grid-cols-3 gap-2 text-center">
                  <div className="rounded-lg bg-slate-50 p-2 dark:bg-slate-950"><dt className="text-[10px] uppercase text-slate-400">Pending</dt><dd className="mt-1 text-sm font-bold">{formatNumber(queue.pending)}</dd></div>
                  <div className="rounded-lg bg-slate-50 p-2 dark:bg-slate-950"><dt className="text-[10px] uppercase text-slate-400">Active</dt><dd className="mt-1 text-sm font-bold">{formatNumber(queue.processing)}</dd></div>
                  <div className="rounded-lg bg-slate-50 p-2 dark:bg-slate-950"><dt className="text-[10px] uppercase text-slate-400">Dead</dt><dd className="mt-1 text-sm font-bold text-rose-600">{formatNumber(queue.deadLettered)}</dd></div>
                </dl>
                <div className="mt-4 flex items-center justify-between text-xs"><span className="text-slate-400">Success rate</span><span className="font-semibold">{successRate.toFixed(1)}%</span></div>
                <div className="mt-1 h-1.5 overflow-hidden rounded-full bg-slate-100 dark:bg-slate-800" role="progressbar" aria-label={`${queue.name} success rate`} aria-valuemin={0} aria-valuemax={100} aria-valuenow={successRate}>
                  <div className="h-full rounded-full bg-emerald-500 transition-[width] duration-500" style={{ width: `${successRate}%` }} />
                </div>
                <p className="mt-3 text-[11px] text-slate-400">Average handler duration {formatNumber(Math.round(queue.averageDurationMilliseconds))} ms</p>
              </article>
            )
          })}
        </div>
      )}
    </Card>
  )
}

function QueuesPage({ user }: { user: CurrentUser }) {
  const queryClient = useQueryClient()
  const [detailQueueName, setDetailQueueName] = React.useState<string>()
  const [editingQueue, setEditingQueue] = React.useState<QueueDefinition>()
  const queues = useQuery({
    queryKey: ["queues"],
    queryFn: (context) => api<QueueDefinition[]>(
      "/api/v1/queues",
      queryRequestOptions(context),
    ),
  })
  const canAdmin = user.roles.includes("ADMIN")
  const canOperate = canAdmin || user.roles.includes("OPERATOR")
  const pause = useMutation({
    mutationFn: ({ queue, paused }: { queue: string; paused: boolean }) => api<void>(`/api/v1/queues/${queue}/${paused ? "pause" : "resume"}`, { method: "POST", mutation: true }),
    onSuccess: (_, variables) => {
      toast.success("Queue state updated")
      void queryClient.invalidateQueries({ queryKey: ["queues"] })
      void queryClient.invalidateQueries({ queryKey: ["queue", variables.queue] })
    },
    onError: (error: Error) => toast.error(error.message),
  })

  return (
    <>
      <PageHeader eyebrow="Operate" title="Named queues" description="Configure concurrency, leases, retries, retention, and processing guarantees per workload." actions={canAdmin && <CreateQueueDialog />} />
      <Card className="overflow-hidden">
        <div className="overflow-x-auto">
          <table className="w-full min-w-[900px] text-left text-sm">
            <thead className="border-b bg-slate-50 text-[11px] uppercase tracking-wider text-slate-500 dark:border-slate-800 dark:bg-slate-950"><tr><th className="px-5 py-3">Queue</th><th>Mode</th><th>Concurrency</th><th>Lease</th><th>Retries</th><th>Retention</th><th>Status</th><th className="pr-5 text-right">Actions</th></tr></thead>
            <tbody className="divide-y divide-slate-100 dark:divide-slate-800">
              {queues.data?.map((queue) => (
                <tr key={queue.name} className="hover:bg-slate-50/60 dark:hover:bg-slate-800/30">
                  <td className="px-5 py-4"><p className="font-semibold">{queue.displayName}</p><p className="font-mono text-[11px] text-slate-400">{queue.name}</p></td>
                  <td><Badge tone={queue.processingMode === "TRANSACTIONAL_SAME_DATABASE" ? "warning" : "info"}>{queue.processingMode.replaceAll("_", " ")}</Badge></td>
                  <td><p className="font-medium">{queue.maxConcurrency} workers</p><p className="text-xs text-slate-400">Batch {queue.batchSize}</p></td>
                  <td><p>{queue.leaseSeconds}s</p><p className="text-xs text-slate-400">Heartbeat {queue.heartbeatSeconds}s</p></td>
                  <td>{queue.maxAttempts} attempts</td>
                  <td>{queue.hotRetentionDays}d hot · {queue.archiveRetentionDays}d archive</td>
                  <td><Badge tone={queue.isPaused ? "warning" : queue.isEnabled ? "success" : "danger"}>{queue.isPaused ? "PAUSED" : queue.isEnabled ? "ACTIVE" : "DISABLED"}</Badge></td>
                  <td className="pr-5">
                    <div className="flex justify-end gap-2">
                      <Button size="sm" variant="ghost" onClick={() => setDetailQueueName(queue.name)}>
                        <Eye className="size-3.5" />View
                      </Button>
                      {canAdmin && (
                        <Button size="sm" variant="secondary" onClick={() => setEditingQueue(queue)}>
                          <Pencil className="size-3.5" />Edit
                        </Button>
                      )}
                      {canOperate && (
                        <Button size="sm" variant="secondary" disabled={pause.isPending || !queue.isEnabled} onClick={() => pause.mutate({ queue: queue.name, paused: !queue.isPaused })}>
                          {queue.isPaused ? <Play className="size-3.5" /> : <Pause className="size-3.5" />}
                          {queue.isPaused ? "Resume" : "Pause"}
                        </Button>
                      )}
                    </div>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
        {queues.isLoading && <TableLoading />}
        {queues.data?.length === 0 && <EmptyState icon={Workflow} title="Create your first named queue" copy="Each queue gets independent concurrency, lease, retry, and retention controls." />}
      </Card>
      <QueueDetailsDialog
        queueName={detailQueueName}
        canEdit={canAdmin}
        onClose={() => setDetailQueueName(undefined)}
        onEdit={(queue) => {
          setDetailQueueName(undefined)
          setEditingQueue(queue)
        }}
      />
      <EditQueueDialog queue={editingQueue} onClose={() => setEditingQueue(undefined)} />
    </>
  )
}

function QueueDetailsDialog({
  queueName,
  canEdit,
  onClose,
  onEdit,
}: {
  queueName?: string
  canEdit: boolean
  onClose: () => void
  onEdit: (queue: QueueDefinition) => void
}) {
  const queue = useQuery({
    queryKey: ["queue", queueName],
    queryFn: (context) => api<QueueDefinition>(
      `/api/v1/queues/${encodeURIComponent(queueName!)}`,
      queryRequestOptions(context),
    ),
    enabled: Boolean(queueName),
  })
  const data = queue.data

  return (
    <Dialog open={Boolean(queueName)} onOpenChange={(open) => { if (!open) onClose() }}>
      <DialogContent className="max-w-3xl">
        <DialogTitle>Queue details</DialogTitle>
        <DialogDescription>Runtime policy, delivery guarantees, and retention configuration.</DialogDescription>
        {queue.isLoading && <TableLoading />}
        {queue.isError && <ErrorState error={queue.error} retry={queue.refetch} />}
        {data && (
          <>
            <div className="mt-5 flex flex-wrap items-center gap-2">
              <h2 className="mr-auto text-xl font-bold">{data.displayName}</h2>
              <Badge tone={data.processingMode === "TRANSACTIONAL_SAME_DATABASE" ? "warning" : "info"}>
                {statusLabel(data.processingMode)}
              </Badge>
              <Badge tone={data.isPaused ? "warning" : data.isEnabled ? "success" : "danger"}>
                {data.isPaused ? "PAUSED" : data.isEnabled ? "ACTIVE" : "DISABLED"}
              </Badge>
            </div>
            <p className="mt-1 font-mono text-xs text-slate-400">{data.name}</p>
            <p className="mt-4 text-sm leading-6 text-slate-600 dark:text-slate-300">
              {data.description || "No queue description has been provided."}
            </p>
            <div className="mt-6 grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
              <DetailValue label="Concurrency" value={`${formatNumber(data.maxConcurrency)} workers`} />
              <DetailValue label="Claim batch" value={`${formatNumber(data.batchSize)} items`} />
              <DetailValue label="Lease / heartbeat" value={`${data.leaseSeconds}s / ${data.heartbeatSeconds}s`} />
              <DetailValue label="Retry policy" value={`${data.maxAttempts} attempts · ${statusLabel(data.backoffStrategy)}`} />
              <DetailValue label="Retry delay" value={`${data.initialRetryDelaySeconds}s – ${data.maximumRetryDelaySeconds}s`} />
              <DetailValue label="Payload limit" value={`${formatNumber(data.payloadLimitBytes)} bytes`} />
              <DetailValue label="Hot retention" value={`${data.hotRetentionDays} days`} />
              <DetailValue label="Archive retention" value={`${data.archiveRetentionDays} days`} />
              <DetailValue label="Immutable ID" value={String(data.id)} />
            </div>
            <div className="mt-6 flex justify-end gap-2">
              <Button variant="secondary" onClick={onClose}>Close</Button>
              {canEdit && <Button onClick={() => onEdit(data)}><Pencil className="size-4" />Edit configuration</Button>}
            </div>
          </>
        )}
      </DialogContent>
    </Dialog>
  )
}

const queueEditSchema = z.object({
  displayName: z.string().min(1, "Display name is required.").max(150),
  description: z.string().max(1000),
  maxConcurrency: z.coerce.number().int().min(1).max(10000),
  batchSize: z.coerce.number().int().min(1).max(1000),
  leaseSeconds: z.coerce.number().int().min(15).max(86400),
  heartbeatSeconds: z.coerce.number().int().min(5),
  maxAttempts: z.coerce.number().int().min(1).max(100),
  backoffStrategy: z.enum(["FIXED", "LINEAR", "EXPONENTIAL"]),
  initialRetryDelaySeconds: z.coerce.number().int().min(1).max(86400),
  maximumRetryDelaySeconds: z.coerce.number().int().min(1).max(604800),
  payloadLimitBytes: z.coerce.number().int().min(1024).max(1048576),
  hotRetentionDays: z.coerce.number().int().min(1).max(365),
  archiveRetentionDays: z.coerce.number().int().min(1).max(3650),
}).refine((value) => value.heartbeatSeconds * 3 <= value.leaseSeconds, {
  message: "Heartbeat must be no more than one third of the lease.",
  path: ["heartbeatSeconds"],
}).refine((value) => value.maximumRetryDelaySeconds >= value.initialRetryDelaySeconds, {
  message: "Maximum retry delay must be at least the initial delay.",
  path: ["maximumRetryDelaySeconds"],
}).refine((value) => value.archiveRetentionDays >= value.hotRetentionDays, {
  message: "Archive retention must be at least hot retention.",
  path: ["archiveRetentionDays"],
})

function EditQueueDialog({ queue, onClose }: { queue?: QueueDefinition; onClose: () => void }) {
  type Values = z.infer<typeof queueEditSchema>
  const queryClient = useQueryClient()
  const form = useForm<Values>()

  React.useEffect(() => {
    if (!queue) return
    form.reset({
      displayName: queue.displayName,
      description: queue.description ?? "",
      maxConcurrency: queue.maxConcurrency,
      batchSize: queue.batchSize,
      leaseSeconds: queue.leaseSeconds,
      heartbeatSeconds: queue.heartbeatSeconds,
      maxAttempts: queue.maxAttempts,
      backoffStrategy: queue.backoffStrategy,
      initialRetryDelaySeconds: queue.initialRetryDelaySeconds,
      maximumRetryDelaySeconds: queue.maximumRetryDelaySeconds,
      payloadLimitBytes: queue.payloadLimitBytes,
      hotRetentionDays: queue.hotRetentionDays,
      archiveRetentionDays: queue.archiveRetentionDays,
    })
  }, [form, queue])

  const update = useMutation({
    mutationFn: (values: Values) => api<QueueDefinition>(
      `/api/v1/queues/${encodeURIComponent(queue!.name)}`,
      {
        method: "PUT",
        mutation: true,
        headers: { "If-Match": `"${queue!.rowVersion}"` },
        body: JSON.stringify(values),
      },
    ),
    onSuccess: (result) => {
      toast.success("Queue configuration updated")
      queryClient.setQueryData(["queue", result.name], result)
      void queryClient.invalidateQueries({ queryKey: ["queues"] })
      onClose()
    },
    onError: (error: ApiError) => form.setError("root", { message: error.message }),
  })
  const submit = form.handleSubmit((values) => {
    const result = queueEditSchema.safeParse(values)
    if (!result.success) {
      result.error.issues.forEach((issue) =>
        form.setError(issue.path[0] as keyof Values, { message: issue.message }))
      return
    }
    update.mutate(result.data)
  })

  return (
    <Dialog open={Boolean(queue)} onOpenChange={(open) => { if (!open) onClose() }}>
      <DialogContent className="max-w-3xl">
        <DialogTitle>Edit queue configuration</DialogTitle>
        <DialogDescription>
          {queue?.name} is immutable. Configuration changes use optimistic concurrency protection.
        </DialogDescription>
        <form onSubmit={submit} className="mt-6 grid gap-4" noValidate>
          <Field label="Display name" error={form.formState.errors.displayName?.message}>
            <Input {...form.register("displayName")} />
          </Field>
          <Field label="Description" error={form.formState.errors.description?.message}>
            <Textarea className="min-h-20 font-sans" {...form.register("description")} />
          </Field>
          <div className="grid gap-4 sm:grid-cols-3">
            <Field label="Concurrency" error={form.formState.errors.maxConcurrency?.message}><Input type="number" {...form.register("maxConcurrency")} /></Field>
            <Field label="Batch size" error={form.formState.errors.batchSize?.message}><Input type="number" {...form.register("batchSize")} /></Field>
            <Field label="Max attempts" error={form.formState.errors.maxAttempts?.message}><Input type="number" {...form.register("maxAttempts")} /></Field>
          </div>
          <div className="grid gap-4 sm:grid-cols-3">
            <Field label="Lease seconds" error={form.formState.errors.leaseSeconds?.message}><Input type="number" {...form.register("leaseSeconds")} /></Field>
            <Field label="Heartbeat seconds" error={form.formState.errors.heartbeatSeconds?.message}><Input type="number" {...form.register("heartbeatSeconds")} /></Field>
            <Field label="Backoff strategy" error={form.formState.errors.backoffStrategy?.message}>
              <select className={selectClassName} {...form.register("backoffStrategy")}>
                <option value="FIXED">Fixed</option>
                <option value="LINEAR">Linear</option>
                <option value="EXPONENTIAL">Exponential</option>
              </select>
            </Field>
          </div>
          <div className="grid gap-4 sm:grid-cols-2">
            <Field label="Initial retry delay (seconds)" error={form.formState.errors.initialRetryDelaySeconds?.message}><Input type="number" {...form.register("initialRetryDelaySeconds")} /></Field>
            <Field label="Maximum retry delay (seconds)" error={form.formState.errors.maximumRetryDelaySeconds?.message}><Input type="number" {...form.register("maximumRetryDelaySeconds")} /></Field>
          </div>
          <div className="grid gap-4 sm:grid-cols-3">
            <Field label="Payload limit (bytes)" error={form.formState.errors.payloadLimitBytes?.message}><Input type="number" {...form.register("payloadLimitBytes")} /></Field>
            <Field label="Hot retention (days)" error={form.formState.errors.hotRetentionDays?.message}><Input type="number" {...form.register("hotRetentionDays")} /></Field>
            <Field label="Archive retention (days)" error={form.formState.errors.archiveRetentionDays?.message}><Input type="number" {...form.register("archiveRetentionDays")} /></Field>
          </div>
          {form.formState.errors.root && <p role="alert" className="text-sm text-rose-600">{form.formState.errors.root.message}</p>}
          <div className="mt-2 flex justify-end gap-2">
            <Button type="button" variant="secondary" onClick={onClose}>Cancel</Button>
            <Button type="submit" disabled={update.isPending}>
              {update.isPending && <Loader2 className="size-4 animate-spin" />}Save changes
            </Button>
          </div>
        </form>
      </DialogContent>
    </Dialog>
  )
}

const queueSchema = z.object({
  name: z.string().regex(/^[A-Za-z][A-Za-z0-9._-]{2,99}$/, "Use 3–100 letters, numbers, dot, underscore, or hyphen."),
  displayName: z.string().min(1).max(150),
  description: z.string().max(1000),
  maxConcurrency: z.coerce.number().int().min(1).max(10000),
  batchSize: z.coerce.number().int().min(1).max(1000),
  leaseSeconds: z.coerce.number().int().min(15).max(86400),
  heartbeatSeconds: z.coerce.number().int().min(5),
  maxAttempts: z.coerce.number().int().min(1).max(100),
}).refine((value) => value.heartbeatSeconds * 3 <= value.leaseSeconds, {
  message: "Heartbeat must be no more than one third of the lease.",
  path: ["heartbeatSeconds"],
})

function CreateQueueDialog() {
  const [open, setOpen] = React.useState(false)
  const queryClient = useQueryClient()
  type Values = z.infer<typeof queueSchema>
  const form = useForm<Values>({ defaultValues: { name: "", displayName: "", description: "", maxConcurrency: 8, batchSize: 8, leaseSeconds: 120, heartbeatSeconds: 30, maxAttempts: 5 } })
  const create = useMutation({
    mutationFn: (values: Values) => api<QueueDefinition>("/api/v1/queues", {
      method: "POST", mutation: true, body: JSON.stringify({
        ...values, processingMode: "AT_LEAST_ONCE", backoffStrategy: "EXPONENTIAL",
        initialRetryDelaySeconds: 10, maximumRetryDelaySeconds: 900,
      }),
    }),
    onSuccess: () => { toast.success("Queue created"); setOpen(false); form.reset(); void queryClient.invalidateQueries({ queryKey: ["queues"] }) },
    onError: (error: Error) => form.setError("root", { message: error.message }),
  })
  const submit = form.handleSubmit((values) => {
    const result = queueSchema.safeParse(values)
    if (!result.success) {
      result.error.issues.forEach((issue) => form.setError(issue.path[0] as keyof Values, { message: issue.message }))
      return
    }
    create.mutate(result.data)
  })
  return (
    <Dialog open={open} onOpenChange={setOpen}>
      <DialogTrigger asChild><Button><Plus className="size-4" />New queue</Button></DialogTrigger>
      <DialogContent>
        <DialogTitle>Create named queue</DialogTitle>
        <DialogDescription>Names are normalized to uppercase and cannot be changed later.</DialogDescription>
        <form onSubmit={submit} className="mt-6 grid gap-4" noValidate>
          <div className="grid gap-4 sm:grid-cols-2"><Field label="Queue name" error={form.formState.errors.name?.message}><Input placeholder="ORDERS.PROCESS" {...form.register("name")} /></Field><Field label="Display name" error={form.formState.errors.displayName?.message}><Input placeholder="Order processing" {...form.register("displayName")} /></Field></div>
          <Field label="Description" error={form.formState.errors.description?.message}><Textarea className="min-h-20 font-sans" placeholder="Describe the workload and ownership…" {...form.register("description")} /></Field>
          <div className="grid gap-4 sm:grid-cols-3"><Field label="Concurrency" error={form.formState.errors.maxConcurrency?.message}><Input type="number" {...form.register("maxConcurrency")} /></Field><Field label="Batch size" error={form.formState.errors.batchSize?.message}><Input type="number" {...form.register("batchSize")} /></Field><Field label="Max attempts" error={form.formState.errors.maxAttempts?.message}><Input type="number" {...form.register("maxAttempts")} /></Field></div>
          <div className="grid gap-4 sm:grid-cols-2"><Field label="Lease seconds" error={form.formState.errors.leaseSeconds?.message}><Input type="number" {...form.register("leaseSeconds")} /></Field><Field label="Heartbeat seconds" error={form.formState.errors.heartbeatSeconds?.message}><Input type="number" {...form.register("heartbeatSeconds")} /></Field></div>
          {form.formState.errors.root && <p className="text-sm text-rose-600">{form.formState.errors.root.message}</p>}
          <div className="mt-2 flex justify-end gap-2"><Button type="button" variant="secondary" onClick={() => setOpen(false)}>Cancel</Button><Button type="submit" disabled={create.isPending}>{create.isPending && <Loader2 className="size-4 animate-spin" />}Create queue</Button></div>
        </form>
      </DialogContent>
    </Dialog>
  )
}

function ItemsPage({ user, deadLetters = false }: { user: CurrentUser; deadLetters?: boolean }) {
  const [search, setSearch] = React.useState("")
  const debouncedSearch = useDebouncedValue(search, 300)
  const [detailItemId, setDetailItemId] = React.useState<string>()
  const [editItemId, setEditItemId] = React.useState<string>()
  const [requeueItem, setRequeueItem] = React.useState<QueueItem>()
  const canEdit = user.roles.includes("ADMIN") || user.roles.includes("OPERATOR")
  const url = `/api/v1/items?take=100${deadLetters ? "&status=4" : ""}${debouncedSearch ? `&correlationId=${encodeURIComponent(debouncedSearch)}` : ""}`
  const items = useQuery({
    queryKey: ["items", deadLetters, debouncedSearch],
    queryFn: (context) => api<{ items: QueueItem[]; nextCursor?: number }>(
      url,
      queryRequestOptions(context),
    ),
    placeholderData: keepPreviousData,
  })
  const showDetails = React.useCallback(
    (publicId: string) => setDetailItemId(publicId),
    [],
  )
  const showEditor = React.useCallback(
    (publicId: string) => setEditItemId(publicId),
    [],
  )
  return (
    <>
      <PageHeader eyebrow="Inspect" title={deadLetters ? "Dead letters" : "Queue items"} description={deadLetters ? "Inspect exhausted and permanent failures, then replay only after correcting the cause." : "Search recent items by queue, status, message type, correlation ID, and time."} actions={<Button variant="secondary" size="sm" onClick={() => items.refetch()}><RefreshCw className="size-3.5" />Refresh</Button>} />
      <Card>
        <div className="flex flex-col gap-3 border-b p-4 dark:border-slate-800 sm:flex-row">
          <div className="relative max-w-md flex-1"><Search className="absolute left-3 top-3 size-4 text-slate-400" /><Input className="pl-9" value={search} onChange={(event) => setSearch(event.target.value)} placeholder="Exact correlation ID…" /></div>
          <Button variant="secondary"><ListFilter className="size-4" />Filters</Button>
        </div>
        <div className="overflow-x-auto">
          <table className="w-full min-w-[1050px] text-left text-sm"><thead className="border-b bg-slate-50 text-[11px] uppercase tracking-wider text-slate-500 dark:border-slate-800 dark:bg-slate-950"><tr><th className="px-5 py-3">Item</th><th>Queue</th><th>Status</th><th>Attempts</th><th>Priority</th><th>Enqueued</th><th>Correlation</th><th className="pr-5 text-right">Actions</th></tr></thead>
            <QueueItemRows
              items={items.data?.items ?? []}
              canEdit={canEdit}
              onView={showDetails}
              onEdit={showEditor}
              onRequeue={setRequeueItem}
            />
          </table>
        </div>
        {items.isLoading && <TableLoading />}
        {items.data?.items.length === 0 && <EmptyState icon={deadLetters ? CheckCircle2 : Archive} title={deadLetters ? "No dead letters" : "No queue items found"} copy={deadLetters ? "All workloads are currently within their retry policy." : "Items will appear here after producers enqueue work."} />}
      </Card>
      <QueueItemDetailsDialog
        publicId={detailItemId}
        canEdit={canEdit}
        onClose={() => setDetailItemId(undefined)}
        onEdit={(publicId) => {
          setDetailItemId(undefined)
          setEditItemId(publicId)
        }}
        onRequeue={(item) => {
          setDetailItemId(undefined)
          setRequeueItem(item)
        }}
      />
      <EditQueueItemDialog publicId={editItemId} onClose={() => setEditItemId(undefined)} />
      <RequeueDeadLetterDialog
        item={requeueItem}
        onClose={() => setRequeueItem(undefined)}
        onRequeued={setDetailItemId}
      />
    </>
  )
}

const QueueItemRows = React.memo(function QueueItemRows({
  items,
  canEdit,
  onView,
  onEdit,
  onRequeue,
}: {
  items: QueueItem[]
  canEdit: boolean
  onView: (publicId: string) => void
  onEdit: (publicId: string) => void
  onRequeue: (item: QueueItem) => void
}) {
  return (
    <tbody className="divide-y divide-slate-100 dark:divide-slate-800">
      {items.map((item) => (
        <tr key={item.publicId} className="hover:bg-slate-50/60 dark:hover:bg-slate-800/30">
          <td className="px-5 py-4"><p className="font-medium">{item.messageType}</p><p className="font-mono text-[10px] text-slate-400">{item.publicId}</p></td>
          <td><Badge>{item.queueName}</Badge></td>
          <td><StatusBadge status={item.status} /></td>
          <td>{item.attemptCount}</td>
          <td>{item.priority}</td>
          <td>{formatDate(item.enqueuedAtUtc)}</td>
          <td className="max-w-48 truncate font-mono text-xs text-slate-500">{item.correlationId ?? "—"}</td>
          <td className="pr-5">
            <div className="flex justify-end gap-2">
              <Button size="sm" variant="ghost" onClick={() => onView(item.publicId)}>
                <Eye className="size-3.5" />View
              </Button>
              {canEdit && item.status === "DEAD_LETTERED" && (
                <Button
                  size="sm"
                  variant="secondary"
                  onClick={() => onRequeue(item)}
                >
                  <RotateCcw className="size-3.5" />Requeue
                </Button>
              )}
              {canEdit && (
                <Button
                  size="sm"
                  variant="secondary"
                  disabled={item.status !== "PENDING"}
                  title={item.status === "PENDING" ? "Edit pending item" : "Only pending items can be edited"}
                  onClick={() => onEdit(item.publicId)}
                >
                  <Pencil className="size-3.5" />Edit
                </Button>
              )}
            </div>
          </td>
        </tr>
      ))}
    </tbody>
  )
})

function RequeueDeadLetterDialog({
  item,
  onClose,
  onRequeued,
}: {
  item?: QueueItem
  onClose: () => void
  onRequeued: (publicId: string) => void
}) {
  const queryClient = useQueryClient()
  const replay = useMutation({
    mutationFn: () => api<ReplayQueueItemResult>(
      `/api/v1/items/${item!.publicId}/replay`,
      { method: "POST", mutation: true },
    ),
    onSuccess: (result) => {
      toast.success("Dead letter requeued", {
        description: `New pending item ${result.queueItemId} was created.`,
        action: {
          label: "View new item",
          onClick: () => onRequeued(result.queueItemId),
        },
      })
      void Promise.all([
        queryClient.invalidateQueries({ queryKey: ["items"] }),
        queryClient.invalidateQueries({ queryKey: ["dashboard"] }),
      ])
      closeDialog()
    },
  })

  function closeDialog() {
    replay.reset()
    onClose()
  }

  return (
    <Dialog
      open={Boolean(item)}
      onOpenChange={(open) => {
        if (!open && !replay.isPending) closeDialog()
      }}
    >
      <DialogContent>
        <DialogTitle>Requeue dead-letter item?</DialogTitle>
        <DialogDescription>
          Retry this message only after correcting the permanent or exhausted failure cause.
        </DialogDescription>
        {item && (
          <>
            <div className="mt-5 flex flex-wrap items-start gap-2 rounded-xl bg-slate-50 p-4 dark:bg-slate-950">
              <div className="mr-auto min-w-0">
                <p className="font-semibold">{item.messageType}</p>
                <p className="mt-1 break-all font-mono text-[11px] text-slate-400">
                  {item.publicId}
                </p>
              </div>
              <Badge>{item.queueName}</Badge>
              <StatusBadge status={item.status} />
            </div>
            <div className="mt-4 grid gap-3 sm:grid-cols-2">
              <DetailValue label="Previous attempts" value={String(item.attemptCount)} />
              <DetailValue label="Original enqueue time" value={formatDate(item.enqueuedAtUtc)} />
              <DetailValue label="Priority" value={String(item.priority)} />
              <DetailValue label="Correlation ID" value={item.correlationId || "—"} mono />
            </div>
            <div className="mt-4 rounded-xl border border-amber-200 bg-amber-50 p-4 text-sm text-amber-800 dark:border-amber-900 dark:bg-amber-950/40 dark:text-amber-200">
              The original dead letter remains immutable. Next Queue will create a new pending
              item with a new ID, reset its attempt count, and link it back to this record.
            </div>
            {replay.isError && (
              <p role="alert" className="mt-4 text-sm font-medium text-rose-600">
                {replay.error.message}
              </p>
            )}
            <div className="mt-6 flex justify-end gap-2">
              <Button variant="secondary" disabled={replay.isPending} onClick={closeDialog}>
                Cancel
              </Button>
              <Button disabled={replay.isPending} onClick={() => replay.mutate()}>
                {replay.isPending
                  ? <Loader2 className="size-4 animate-spin" />
                  : <RotateCcw className="size-4" />}
                Requeue for retry
              </Button>
            </div>
          </>
        )}
      </DialogContent>
    </Dialog>
  )
}

function QueueItemDetailsDialog({
  publicId,
  canEdit,
  onClose,
  onEdit,
  onRequeue,
}: {
  publicId?: string
  canEdit: boolean
  onClose: () => void
  onEdit: (publicId: string) => void
  onRequeue: (item: QueueItem) => void
}) {
  const detail = useQuery({
    queryKey: ["queue-item", publicId],
    queryFn: (context) => api<QueueItemDetail>(
      `/api/v1/items/${publicId}`,
      queryRequestOptions(context),
    ),
    enabled: Boolean(publicId),
  })
  const data = detail.data

  return (
    <Dialog open={Boolean(publicId)} onOpenChange={(open) => { if (!open) onClose() }}>
      <DialogContent className="max-w-4xl">
        <DialogTitle>Queue item details</DialogTitle>
        <DialogDescription>Immutable identity, current delivery state, payload, lease, and attempt history.</DialogDescription>
        {detail.isLoading && <TableLoading />}
        {detail.isError && <ErrorState error={detail.error} retry={detail.refetch} />}
        {data && (
          <>
            <div className="mt-5 flex flex-wrap items-start gap-2">
              <div className="mr-auto">
                <h2 className="text-lg font-bold">{data.item.messageType}</h2>
                <p className="font-mono text-[11px] text-slate-400">{data.item.publicId}</p>
              </div>
              <Badge>{data.item.queueName}</Badge>
              <StatusBadge status={data.item.status} />
            </div>
            <div className="mt-5 grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
              <DetailValue label="Schema version" value={String(data.schemaVersion)} />
              <DetailValue label="Priority" value={String(data.item.priority)} />
              <DetailValue label="Attempts" value={String(data.item.attemptCount)} />
              <DetailValue label="Lease generation" value={String(data.leaseGeneration)} />
              <DetailValue label="Enqueued" value={formatDate(data.item.enqueuedAtUtc)} />
              <DetailValue label="Available" value={formatDate(data.item.availableAtUtc)} />
              <DetailValue label="Completed" value={formatDate(data.item.completedAtUtc)} />
              <DetailValue label="Lease expires" value={formatDate(data.leaseExpiresAtUtc)} />
            </div>
            <div className="mt-4 grid gap-3 sm:grid-cols-2">
              <DetailValue label="Correlation ID" value={data.item.correlationId || "—"} mono />
              <DetailValue label="Idempotency key" value={data.idempotencyKey} mono />
              <DetailValue label="Worker instance" value={data.workerInstanceId || "—"} mono />
              <DetailValue label="Replay source ID" value={data.replayOfQueueItemId ? String(data.replayOfQueueItemId) : "—"} mono />
            </div>
            {(data.lastErrorCode || data.lastErrorMessage) && (
              <div className="mt-5 rounded-xl border border-rose-200 bg-rose-50 p-4 dark:border-rose-900 dark:bg-rose-950/40">
                <p className="text-xs font-bold uppercase tracking-wide text-rose-700 dark:text-rose-300">{data.lastErrorCode || "Processing error"}</p>
                <p className="mt-1 text-sm text-rose-700 dark:text-rose-200">{data.lastErrorMessage}</p>
              </div>
            )}
            <section className="mt-6">
              <h3 className="text-sm font-bold">Payload</h3>
              {data.payload ? (
                <pre className="mt-2 max-h-64 overflow-auto rounded-xl bg-slate-950 p-4 text-xs leading-5 text-slate-200">
                  {formatJson(data.payload)}
                </pre>
              ) : (
                <p className="mt-2 rounded-lg border border-dashed p-4 text-sm text-slate-400">
                  Payload access is restricted for your role.
                </p>
              )}
            </section>
            <section className="mt-6">
              <h3 className="text-sm font-bold">Attempt history</h3>
              <div className="mt-2 divide-y rounded-xl border dark:divide-slate-800">
                {data.attempts.map((attempt) => (
                  <div key={attempt.attemptNumber} className="grid gap-2 p-4 text-sm sm:grid-cols-[80px_1fr_auto]">
                    <Badge tone={attempt.errorCode ? "danger" : "neutral"}>#{attempt.attemptNumber}</Badge>
                    <div>
                      <p className="font-medium">{statusLabel(attempt.status)} · {attempt.worker}</p>
                      {(attempt.errorCode || attempt.errorMessage) && <p className="mt-1 text-xs text-rose-600">{attempt.errorCode}: {attempt.errorMessage}</p>}
                    </div>
                    <div className="text-right text-xs text-slate-400">
                      <p>{formatDate(attempt.startedAtUtc)}</p>
                      <p>{attempt.durationMilliseconds == null ? "In progress" : `${formatNumber(attempt.durationMilliseconds)} ms`}</p>
                    </div>
                  </div>
                ))}
                {data.attempts.length === 0 && <EmptyCopy>No processing attempts yet.</EmptyCopy>}
              </div>
            </section>
            <div className="mt-6 flex justify-end gap-2">
              <Button variant="secondary" onClick={onClose}>Close</Button>
              {canEdit && data.item.status === "DEAD_LETTERED" && (
                <Button onClick={() => onRequeue(data.item)}>
                  <RotateCcw className="size-4" />Requeue / Retry
                </Button>
              )}
              {canEdit && data.item.status === "PENDING" && data.payload && (
                <Button onClick={() => onEdit(data.item.publicId)}><Pencil className="size-4" />Edit pending item</Button>
              )}
            </div>
          </>
        )}
      </DialogContent>
    </Dialog>
  )
}

const queueItemEditSchema = z.object({
  payload: z.string()
    .min(1, "Payload is required.")
    .refine((value) => {
      try { JSON.parse(value); return true } catch { return false }
    }, "Payload must be valid JSON.")
    .refine((value) => new TextEncoder().encode(value).length <= 1_048_576, "Payload exceeds one MB."),
  correlationId: z.string().max(100),
  priority: z.coerce.number().int().min(0).max(100),
  availableAtBangladesh: z.string().min(1, "Available time is required."),
})

function EditQueueItemDialog({ publicId, onClose }: { publicId?: string; onClose: () => void }) {
  type Values = z.infer<typeof queueItemEditSchema>
  const queryClient = useQueryClient()
  const form = useForm<Values>()
  const detail = useQuery({
    queryKey: ["queue-item", publicId],
    queryFn: (context) => api<QueueItemDetail>(
      `/api/v1/items/${publicId}`,
      queryRequestOptions(context),
    ),
    enabled: Boolean(publicId),
  })

  React.useEffect(() => {
    if (!detail.data) return
    form.reset({
      payload: formatJson(detail.data.payload ?? "{}"),
      correlationId: detail.data.item.correlationId ?? "",
      priority: detail.data.item.priority,
      availableAtBangladesh: dhakaInputFromUtc(detail.data.item.availableAtUtc),
    })
  }, [detail.data, form])

  const update = useMutation({
    mutationFn: (values: Values) => api<QueueItemDetail>(
      `/api/v1/items/${publicId}`,
      {
        method: "PUT",
        mutation: true,
        headers: { "If-Match": `"${detail.data!.rowVersion}"` },
        body: JSON.stringify({
          payload: JSON.parse(values.payload),
          correlationId: values.correlationId.trim() || null,
          priority: values.priority,
          availableAtUtc: dhakaInputToUtc(values.availableAtBangladesh),
        }),
      },
    ),
    onSuccess: (result) => {
      toast.success("Pending queue item updated")
      queryClient.setQueryData(["queue-item", result.item.publicId], result)
      void queryClient.invalidateQueries({ queryKey: ["items"] })
      onClose()
    },
    onError: (error: ApiError) => form.setError("root", { message: error.message }),
  })
  const submit = form.handleSubmit((values) => {
    const result = queueItemEditSchema.safeParse(values)
    if (!result.success) {
      result.error.issues.forEach((issue) =>
        form.setError(issue.path[0] as keyof Values, { message: issue.message }))
      return
    }
    try {
      dhakaInputToUtc(result.data.availableAtBangladesh)
    } catch (error) {
      form.setError("availableAtBangladesh", { message: (error as Error).message })
      return
    }
    update.mutate(result.data)
  })

  return (
    <Dialog open={Boolean(publicId)} onOpenChange={(open) => { if (!open) onClose() }}>
      <DialogContent className="max-w-3xl">
        <DialogTitle>Edit pending queue item</DialogTitle>
        <DialogDescription>
          Payload, scheduling, correlation, and priority can change only before a worker claims the item.
          Queue, message type, schema, and idempotency identity remain immutable.
        </DialogDescription>
        {detail.isLoading && <TableLoading />}
        {detail.isError && <ErrorState error={detail.error} retry={detail.refetch} />}
        {detail.data && detail.data.item.status !== "PENDING" && (
          <div className="mt-5 rounded-lg border border-amber-200 bg-amber-50 p-4 text-sm text-amber-800 dark:border-amber-900 dark:bg-amber-950 dark:text-amber-200">
            This item is now {statusLabel(detail.data.item.status).toLowerCase()} and can no longer be edited.
          </div>
        )}
        {detail.data?.item.status === "PENDING" && (
          <form onSubmit={submit} className="mt-6 grid gap-4" noValidate>
            <div className="grid gap-4 sm:grid-cols-2">
              <Field label="Priority (0–100)" error={form.formState.errors.priority?.message}>
                <Input type="number" {...form.register("priority")} />
              </Field>
              <Field label="Available at (Bangladesh time)" error={form.formState.errors.availableAtBangladesh?.message}>
                <Input type="datetime-local" step="1" {...form.register("availableAtBangladesh")} />
              </Field>
            </div>
            <Field label="Correlation ID" error={form.formState.errors.correlationId?.message}>
              <Input {...form.register("correlationId")} />
            </Field>
            <Field label="JSON payload" error={form.formState.errors.payload?.message}>
              <Textarea className="min-h-72" spellCheck={false} {...form.register("payload")} />
            </Field>
            {form.formState.errors.root && <p role="alert" className="text-sm text-rose-600">{form.formState.errors.root.message}</p>}
            <div className="mt-2 flex justify-end gap-2">
              <Button type="button" variant="secondary" onClick={onClose}>Cancel</Button>
              <Button type="submit" disabled={update.isPending}>
                {update.isPending && <Loader2 className="size-4 animate-spin" />}Save pending item
              </Button>
            </div>
          </form>
        )}
      </DialogContent>
    </Dialog>
  )
}

function WorkersPage() {
  const workers = useQuery({
    queryKey: ["workers"],
    queryFn: (context) => api<Worker[]>(
      "/api/v1/workers",
      queryRequestOptions(context),
    ),
    refetchInterval: 10_000,
  })
  return (
    <><PageHeader eyebrow="Capacity" title="Worker fleet" description="Each worker reports capacity and active leases every ten seconds." />
      <div className="grid gap-4 md:grid-cols-2 xl:grid-cols-3">{workers.data?.map((worker) => <Card key={worker.id} className="p-5"><div className="flex items-start justify-between"><div className="flex items-center gap-3"><div className="rounded-lg bg-indigo-50 p-2 text-indigo-600 dark:bg-indigo-950"><Cpu className="size-5" /></div><div><h2 className="font-bold">{worker.name}</h2><p className="text-xs text-slate-400">{worker.machineName}</p></div></div><Badge tone={worker.isStale ? "danger" : "success"}>{worker.isStale ? "STALE" : "HEALTHY"}</Badge></div><div className="mt-5 grid grid-cols-2 gap-3 text-sm"><div className="rounded-lg bg-slate-50 p-3 dark:bg-slate-950"><p className="text-xs text-slate-400">Active</p><p className="mt-1 font-bold">{worker.activeCount} / {worker.maxConcurrency}</p></div><div className="rounded-lg bg-slate-50 p-3 dark:bg-slate-950"><p className="text-xs text-slate-400">Version</p><p className="mt-1 font-mono text-xs">{worker.version}</p></div></div><p className="mt-4 text-xs text-slate-400">Last heartbeat {formatDate(worker.lastHeartbeatAtUtc)}</p></Card>)}</div>
      {workers.data?.length === 0 && <Card><EmptyState icon={Server} title="No workers online" copy="Start the NextQueue.Worker service after deploying the database scripts." /></Card>}
    </>
  )
}

function SchedulesPage() {
  const schedules = useQuery({
    queryKey: ["schedules"],
    queryFn: (context) => api<Array<{
      name: string
      cron: string
      enabled: boolean
      owner: string
    }>>("/api/v1/schedules", queryRequestOptions(context)),
  })
  return <><PageHeader eyebrow="Automate" title="TickerQ schedules" description="Code-defined maintenance jobs run through TickerQ with SQL persistence and multi-node coordination." /><div className="grid gap-4 md:grid-cols-2">{schedules.data?.map((schedule) => <Card key={schedule.name} className="p-5"><div className="flex items-start justify-between"><div className="flex items-center gap-3"><div className="rounded-lg bg-indigo-50 p-2 text-indigo-600 dark:bg-indigo-950"><Clock3 className="size-4" /></div><div><p className="font-semibold">{schedule.name.replaceAll("_", " ")}</p><p className="mt-1 font-mono text-xs text-slate-400">{schedule.cron}</p></div></div><Badge tone={schedule.enabled ? "success" : "neutral"}>{schedule.enabled ? "ENABLED" : "DISABLED"}</Badge></div><p className="mt-4 text-xs text-slate-400">Owner: {schedule.owner}</p></Card>)}</div></>
}

type AdminUser = {
  id: string
  email: string
  displayName: string
  isActive: boolean
  mustChangePassword: boolean
  lastLoginAtUtc?: string
  roles: string[]
}

const fixedRoles = ["ADMIN", "OPERATOR", "AUDITOR", "VIEWER"]

function UsersPage({ currentUser }: { currentUser: CurrentUser }) {
  const queryClient = useQueryClient()
  const users = useQuery({
    queryKey: ["users"],
    queryFn: (context) => api<AdminUser[]>(
      "/api/v1/admin/users",
      queryRequestOptions(context),
    ),
  })
  const roles = useMutation({
    mutationFn: ({ id, roles }: { id: string; roles: string[] }) => api<void>(`/api/v1/admin/users/${id}/roles`, {
      method: "PUT", mutation: true, body: JSON.stringify({ roles }),
    }),
    onSuccess: () => {
      toast.success("Role assignment updated")
      void queryClient.invalidateQueries({ queryKey: ["users"] })
    },
    onError: (error: Error) => toast.error(error.message),
  })
  const state = useMutation({
    mutationFn: ({ id, enabled }: { id: string; enabled: boolean }) => api<void>(`/api/v1/admin/users/${id}/${enabled ? "enable" : "disable"}`, {
      method: "POST", mutation: true,
    }),
    onSuccess: () => {
      toast.success("User state updated")
      void queryClient.invalidateQueries({ queryKey: ["users"] })
    },
    onError: (error: Error) => toast.error(error.message),
  })
  const toggleRole = (user: AdminUser, role: string) => {
    const next = user.roles.includes(role)
      ? user.roles.filter((value) => value !== role)
      : [...user.roles, role]
    if (next.length === 0) {
      toast.error("A user must retain at least one role")
      return
    }
    roles.mutate({ id: user.id, roles: next })
  }
  return <><PageHeader eyebrow="Access" title="Users & roles" description="Local Identity accounts use fixed, least-privilege operational roles." actions={<CreateUserDialog />} /><Card className="overflow-hidden"><div className="divide-y divide-slate-100 dark:divide-slate-800">{users.data?.map((user) => <div key={user.id} className="flex flex-col gap-3 p-5 xl:flex-row xl:items-center"><div className="grid size-10 shrink-0 place-items-center rounded-full bg-indigo-100 text-xs font-bold text-indigo-700 dark:bg-indigo-950">{user.displayName.slice(0, 2).toUpperCase()}</div><div className="min-w-0 flex-1"><p className="font-semibold">{user.displayName}</p><p className="text-xs text-slate-400">{user.email} · Last sign-in {formatDate(user.lastLoginAtUtc)}</p></div><div className="flex flex-wrap gap-1">{fixedRoles.map((role) => <button key={role} disabled={roles.isPending} onClick={() => toggleRole(user, role)}><Badge tone={user.roles.includes(role) ? "info" : "neutral"} className={cn(!user.roles.includes(role) && "opacity-45")}>{role}</Badge></button>)}</div>{user.mustChangePassword && <Badge tone="warning">PASSWORD CHANGE REQUIRED</Badge>}<Button size="sm" variant={user.isActive ? "danger" : "secondary"} disabled={state.isPending || user.id === currentUser.id} onClick={() => { if (window.confirm(`${user.isActive ? "Disable" : "Enable"} ${user.email}?`)) state.mutate({ id: user.id, enabled: !user.isActive }) }}>{user.isActive ? "Disable" : "Enable"}</Button></div>)}</div>{users.data?.length === 0 && <EmptyState icon={Users} title="No users found" copy="Configure BootstrapAdmin for the initial administrator." />}</Card></>
}

function CreateUserDialog() {
  const [open, setOpen] = React.useState(false)
  const [roles, setRoles] = React.useState<string[]>(["VIEWER"])
  const queryClient = useQueryClient()
  const schema = z.object({
    email: z.string().email("Enter a valid email."),
    displayName: z.string().min(1, "Display name is required.").max(150),
    temporaryPassword: z.string().min(8, "Use at least 8 characters."),
  })
  type Values = z.infer<typeof schema>
  const form = useForm<Values>({ defaultValues: { email: "", displayName: "", temporaryPassword: "" } })
  const create = useMutation({
    mutationFn: (values: Values) => api<{ id: string }>("/api/v1/admin/users", {
      method: "POST", mutation: true, body: JSON.stringify({ ...values, roles }),
    }),
    onSuccess: () => {
      toast.success("User created with a mandatory password change")
      setOpen(false)
      form.reset()
      setRoles(["VIEWER"])
      void queryClient.invalidateQueries({ queryKey: ["users"] })
    },
    onError: (error: ApiError) => form.setError("root", { message: error.message }),
  })
  const submit = form.handleSubmit((values) => {
    const result = schema.safeParse(values)
    if (!result.success) {
      for (const issue of result.error.issues)
        form.setError(issue.path[0] as keyof Values, { message: issue.message })
      return
    }
    create.mutate(result.data)
  })
  return <Dialog open={open} onOpenChange={setOpen}><DialogTrigger asChild><Button><Plus className="size-4" />New user</Button></DialogTrigger><DialogContent><DialogTitle>Create user</DialogTitle><DialogDescription>The temporary password must be replaced at first sign-in.</DialogDescription><form className="mt-5 grid gap-4" onSubmit={submit}><Field label="Email" error={form.formState.errors.email?.message}><Input type="email" {...form.register("email")} /></Field><Field label="Display name" error={form.formState.errors.displayName?.message}><Input {...form.register("displayName")} /></Field><Field label="Temporary password" error={form.formState.errors.temporaryPassword?.message}><Input type="password" autoComplete="new-password" {...form.register("temporaryPassword")} /></Field><Field label="Roles"><div className="flex flex-wrap gap-2">{fixedRoles.map((role) => <label key={role} className="flex items-center gap-2 rounded-lg border px-3 py-2 text-xs"><input type="checkbox" checked={roles.includes(role)} onChange={(event) => setRoles((current) => event.target.checked ? [...current, role] : current.filter((value) => value !== role))} />{role}</label>)}</div></Field>{form.formState.errors.root && <p className="text-sm text-rose-600">{form.formState.errors.root.message}</p>}<Button disabled={create.isPending || roles.length === 0}>{create.isPending && <Loader2 className="size-4 animate-spin" />}Create user</Button></form></DialogContent></Dialog>
}

function ApiClientsPage() {
  const queryClient = useQueryClient()
  const [editingClient, setEditingClient] = React.useState<ApiClientSummary>()
  const queues = useQuery({
    queryKey: ["queues"],
    queryFn: (context) => api<QueueDefinition[]>(
      "/api/v1/queues",
      queryRequestOptions(context),
    ),
  })
  const clients = useQuery({
    queryKey: ["api-clients"],
    queryFn: (context) => api<ApiClientSummary[]>(
      "/api/v1/admin/api-clients",
      queryRequestOptions(context),
    ),
  })
  const [credential, setCredential] = React.useState<string>()
  const [name, setName] = React.useState("")
  const [selectedQueues, setSelectedQueues] = React.useState<string[]>([])
  const create = useMutation({
    mutationFn: () => api<{ apiKey: string }>("/api/v1/admin/api-clients", {
      method: "POST",
      mutation: true,
      body: JSON.stringify({
        name,
        queueNames: selectedQueues,
        expiresAtUtc: null,
      }),
    }),
    onSuccess: (result) => {
      setCredential(result.apiKey)
      setName("")
      setSelectedQueues([])
      toast.success("API client created")
      void queryClient.invalidateQueries({ queryKey: ["api-clients"] })
    },
    onError: (error: Error) => toast.error(error.message),
  })
  const rotate = useMutation({
    mutationFn: (clientId: string) => api<{ apiKey: string }>(`/api/v1/admin/api-clients/${clientId}/rotate`, {
      method: "POST", mutation: true, body: JSON.stringify({ expiresAtUtc: null }),
    }),
    onSuccess: (result) => {
      setCredential(result.apiKey)
      toast.success("Credential rotated; the previous key is disabled")
      void queryClient.invalidateQueries({ queryKey: ["api-clients"] })
    },
    onError: (error: Error) => toast.error(error.message),
  })
  const disable = useMutation({
    mutationFn: (clientId: string) => api<void>(`/api/v1/admin/api-clients/${clientId}`, {
      method: "DELETE", mutation: true,
    }),
    onSuccess: () => {
      toast.success("API client disabled")
      void queryClient.invalidateQueries({ queryKey: ["api-clients"] })
    },
    onError: (error: Error) => toast.error(error.message),
  })
  return (
    <>
      <PageHeader
        eyebrow="Integrate"
        title="API clients"
        description="Issue queue-scoped, revocable producer credentials. Secrets are displayed only once."
      />
      <div className="grid gap-4 lg:grid-cols-[1fr_.8fr]">
        <Card className="p-5">
          <h2 className="font-bold">Create producer credential</h2>
          <p className="mt-1 text-xs text-slate-400">
            The backend stores only the SHA-256 hash of a 256-bit random secret.
          </p>
          <div className="mt-5 grid gap-4">
            <Field label="Client name">
              <Input
                value={name}
                onChange={(event) => setName(event.target.value)}
                placeholder="Order service production"
                maxLength={150}
              />
            </Field>
            <Field label="Allowed queues">
              {queues.isLoading && <Spinner label="Loading queues…" showLabel className="p-5" />}
              {queues.isError && (
                <ComponentError error={queues.error} retry={queues.refetch} className="min-h-32" />
              )}
              {queues.data && (
                <QueuePermissionChecklist
                  queues={queues.data}
                  selected={selectedQueues}
                  onChange={setSelectedQueues}
                />
              )}
            </Field>
            <Button
              disabled={!name.trim() || selectedQueues.length === 0 || create.isPending}
              onClick={() => create.mutate()}
            >
              {create.isPending
                ? <Loader2 className="size-4 animate-spin" />
                : <KeyRound className="size-4" />}
              Issue API key
            </Button>
          </div>
        </Card>
        <Card className="p-5">
          <h2 className="font-bold">One-time secret</h2>
          {credential ? (
            <>
              <p className="mt-2 text-sm text-amber-600">
                Copy this value now. It cannot be recovered.
              </p>
              <pre className="mt-4 overflow-x-auto rounded-lg bg-slate-950 p-4 text-xs text-emerald-300">
                {credential}
              </pre>
              <Button
                className="mt-3"
                variant="secondary"
                onClick={() => {
                  void navigator.clipboard.writeText(credential)
                  toast.success("Copied")
                }}
              >
                Copy key
              </Button>
            </>
          ) : (
            <EmptyState
              icon={KeyRound}
              title="No key issued in this session"
              copy="Create or rotate a client to reveal its credential once."
            />
          )}
        </Card>
      </div>
      <Card className="mt-4 overflow-hidden">
        {clients.isLoading && <TableLoading />}
        {clients.isError && (
          <ComponentError error={clients.error} retry={clients.refetch} className="min-h-48" />
        )}
        {clients.data && (
          <div className="divide-y divide-slate-100 dark:divide-slate-800">
            {clients.data.map((client) => (
              <div
                key={client.clientId}
                className="flex flex-col gap-4 p-5 lg:flex-row lg:items-center"
              >
                <div className="min-w-0 flex-1">
                  <div className="flex items-center gap-2">
                    <p className="font-semibold">{client.name}</p>
                    <Badge tone={client.isEnabled ? "success" : "danger"}>
                      {client.isEnabled ? "ACTIVE" : "DISABLED"}
                    </Badge>
                  </div>
                  <p className="mt-1 font-mono text-xs text-slate-400">
                    nq_{client.keyPrefix}_••••••••
                  </p>
                  <div className="mt-3 flex flex-wrap items-center gap-1.5">
                    <span className="mr-1 text-xs text-slate-400">Allowed queues</span>
                    {client.queueNames.map((queueName) => (
                      <Badge key={queueName} tone="info">{queueName}</Badge>
                    ))}
                  </div>
                  <p className="mt-2 text-xs text-slate-400">
                    Last used {formatDate(client.lastUsedAtUtc)}
                  </p>
                </div>
                <div className="flex flex-wrap gap-2">
                  <Button
                    size="sm"
                    variant="secondary"
                    disabled={!client.isEnabled || !queues.data}
                    title={client.isEnabled
                      ? "Change allowed queues"
                      : "Disabled clients cannot be modified"}
                    onClick={() => setEditingClient(client)}
                  >
                    <Pencil className="size-3.5" />Edit access
                  </Button>
                  <Button
                    size="sm"
                    variant="secondary"
                    disabled={!client.isEnabled || rotate.isPending}
                    onClick={() => {
                      if (window.confirm(
                        "Rotate this credential and immediately disable its current key?",
                      ))
                        rotate.mutate(client.clientId)
                    }}
                  >
                    <RefreshCw className="size-3.5" />Rotate
                  </Button>
                  <Button
                    size="sm"
                    variant="danger"
                    disabled={!client.isEnabled || disable.isPending}
                    onClick={() => {
                      if (window.confirm(
                        "Disable this API client? Producers using it will be rejected.",
                      ))
                        disable.mutate(client.clientId)
                    }}
                  >
                    Disable
                  </Button>
                </div>
              </div>
            ))}
          </div>
        )}
        {clients.data?.length === 0 && (
          <EmptyState
            icon={KeyRound}
            title="No API clients"
            copy="Issue a queue-scoped credential for a producer."
          />
        )}
      </Card>
      <EditApiClientQueuePermissionsDialog
        client={editingClient}
        queues={queues.data ?? []}
        onClose={() => setEditingClient(undefined)}
      />
    </>
  )
}

function EditApiClientQueuePermissionsDialog({
  client,
  queues,
  onClose,
}: {
  client?: ApiClientSummary
  queues: QueueDefinition[]
  onClose: () => void
}) {
  const queryClient = useQueryClient()
  const [selectedQueues, setSelectedQueues] = React.useState<string[]>([])

  React.useEffect(() => {
    setSelectedQueues(client?.queueNames ?? [])
  }, [client])

  const hasChanges = Boolean(client) &&
    [...selectedQueues].sort().join("\n") !== [...client!.queueNames].sort().join("\n")

  const update = useMutation({
    mutationFn: () => api<ApiClientSummary>(
      `/api/v1/admin/api-clients/${client!.clientId}/queue-scopes`,
      {
        method: "PUT",
        mutation: true,
        headers: { "If-Match": `"${client!.rowVersion}"` },
        body: JSON.stringify({ queueNames: selectedQueues }),
      },
    ),
    onSuccess: (updatedClient) => {
      queryClient.setQueryData<ApiClientSummary[]>(
        ["api-clients"],
        (current) => current?.map((item) =>
          item.clientId === updatedClient.clientId ? updatedClient : item),
      )
      toast.success("Allowed queues updated")
      onClose()
    },
    onError: (error: ApiError) => {
      if (error.status === 412) {
        toast.error("Permissions changed elsewhere. The client list has been refreshed.")
        void queryClient.invalidateQueries({ queryKey: ["api-clients"] })
        onClose()
        return
      }
      toast.error(error.message)
    },
  })

  return (
    <Dialog open={Boolean(client)} onOpenChange={(open) => { if (!open) onClose() }}>
      <DialogContent>
        <DialogTitle>Edit allowed queues</DialogTitle>
        <DialogDescription>
          Select the queues this API key may read from and enqueue into. Changes take effect immediately.
        </DialogDescription>
        {client && (
          <>
            <div className="mt-5 rounded-xl bg-slate-50 p-4 dark:bg-slate-950">
              <p className="font-semibold">{client.name}</p>
              <p className="mt-1 font-mono text-xs text-slate-400">
                nq_{client.keyPrefix}_••••••••
              </p>
            </div>
            <div className="mt-5">
              <QueuePermissionChecklist
                queues={queues}
                selected={selectedQueues}
                onChange={setSelectedQueues}
              />
              {selectedQueues.length === 0 && (
                <p role="alert" className="mt-2 text-xs font-medium text-rose-600">
                  Select at least one allowed queue.
                </p>
              )}
            </div>
            <p className="mt-4 text-xs leading-5 text-slate-400">
              The current API key remains valid. Rotate it separately only when the secret may be compromised.
            </p>
            <div className="mt-6 flex justify-end gap-2">
              <Button variant="secondary" onClick={onClose}>Cancel</Button>
              <Button
                disabled={selectedQueues.length === 0 || !hasChanges || update.isPending}
                onClick={() => update.mutate()}
              >
                {update.isPending && <Loader2 className="size-4 animate-spin" />}
                Save permissions
              </Button>
            </div>
          </>
        )}
      </DialogContent>
    </Dialog>
  )
}

function QueuePermissionChecklist({
  queues,
  selected,
  onChange,
}: {
  queues: QueueDefinition[]
  selected: string[]
  onChange: (queueNames: string[]) => void
}) {
  if (queues.length === 0)
    return <EmptyCopy>Create a queue before assigning API-client permissions.</EmptyCopy>

  return (
    <div className="max-h-64 overflow-y-auto rounded-xl border dark:border-slate-700">
      <div className="sticky top-0 z-10 flex items-center justify-between border-b bg-white px-3 py-2 text-xs text-slate-400 dark:border-slate-800 dark:bg-slate-900">
        <span>{selected.length} selected</span>
        <span>Maximum 100</span>
      </div>
      {queues.map((queue) => {
        const checked = selected.includes(queue.name)
        return (
          <label
            key={queue.name}
            className="flex cursor-pointer items-center gap-3 border-b p-3 last:border-b-0 hover:bg-slate-50 dark:border-slate-800 dark:hover:bg-slate-800/60"
          >
            <input
              type="checkbox"
              className="size-4 shrink-0 accent-indigo-600"
              checked={checked}
              disabled={!checked && selected.length >= 100}
              onChange={(event) => onChange(
                event.target.checked
                  ? [...selected, queue.name]
                  : selected.filter((name) => name !== queue.name),
              )}
            />
            <span className="min-w-0 flex-1">
              <span className="block font-mono text-xs font-semibold">{queue.name}</span>
              <span className="block truncate text-xs text-slate-400">{queue.displayName}</span>
            </span>
            {!queue.isEnabled && <Badge tone="warning">DISABLED</Badge>}
          </label>
        )
      })}
    </div>
  )
}

function LogPage({ kind }: { kind: "audit-logs" | "user-events" }) {
  const [selectedAuditId, setSelectedAuditId] = React.useState<number>()
  const audit = kind === "audit-logs"
  const logs = useQuery({
    queryKey: [kind],
    queryFn: (context) => api<LogEntry[]>(
      `/api/v1/admin/${kind}?take=100`,
      queryRequestOptions(context),
    ),
  })
  return (
    <>
      <PageHeader
        eyebrow="Govern"
        title={audit ? "Audit log" : "User events"}
        description={audit
          ? "Append-only records for security and configuration mutations."
          : "Authentication outcomes and important control-plane activity."}
      />
      <Card className="overflow-hidden">
        {logs.isLoading && <TableLoading />}
        {logs.isError && <ComponentError error={logs.error} retry={logs.refetch} className="min-h-48" />}
        {logs.data && (
          <div className="divide-y divide-slate-100 dark:divide-slate-800">
            {logs.data.map((entry, index) => (
              <div key={String(entry.id ?? index)} className="flex items-start gap-4 p-5">
                <div className={cn(
                  "mt-0.5 rounded-lg p-2",
                  audit
                    ? "bg-indigo-50 text-indigo-600 dark:bg-indigo-950"
                    : entry.isSuccessful
                      ? "bg-emerald-50 text-emerald-600 dark:bg-emerald-950"
                      : "bg-rose-50 text-rose-600 dark:bg-rose-950",
                )}>
                  {audit ? <ShieldCheck className="size-4" /> : <Activity className="size-4" />}
                </div>
                <div className="min-w-0 flex-1">
                  <div className="flex flex-wrap items-center gap-2">
                    <p className="font-semibold">{String(entry.action ?? entry.eventType)}</p>
                    {entry.entityType && <Badge>{String(entry.entityType)}</Badge>}
                    {entry.isSuccessful === false && <Badge tone="danger">FAILED</Badge>}
                  </div>
                  <p className="mt-1 text-xs text-slate-400">
                    {String(entry.actorName ?? entry.detail ?? "System event")} · {formatDate(String(entry.occurredAtUtc))}
                  </p>
                </div>
                <div className="flex shrink-0 items-center gap-3">
                  <p className="hidden font-mono text-xs text-slate-400 lg:block">
                    {String(entry.ipAddress ?? "—")}
                  </p>
                  {audit && (
                    <Button
                      size="sm"
                      variant="secondary"
                      aria-label={`View audit log ${entry.id} details`}
                      onClick={() => setSelectedAuditId(Number(entry.id))}
                    >
                      <Eye className="size-3.5" />View
                    </Button>
                  )}
                </div>
              </div>
            ))}
          </div>
        )}
        {logs.data?.length === 0 && (
          <EmptyState
            icon={audit ? ShieldCheck : Activity}
            title="No records yet"
            copy="Events appear here as operators use the system."
          />
        )}
      </Card>
      {audit && (
        <AuditLogDetailsDialog
          id={selectedAuditId}
          onClose={() => setSelectedAuditId(undefined)}
        />
      )}
    </>
  )
}

function AuditLogDetailsDialog({
  id,
  onClose,
}: {
  id?: number
  onClose: () => void
}) {
  const detail = useQuery({
    queryKey: ["audit-log", id],
    queryFn: (context) => api<AuditLogDetail>(
      `/api/v1/admin/audit-logs/${id}`,
      queryRequestOptions(context),
    ),
    enabled: id !== undefined,
  })
  const data = detail.data

  return (
    <Dialog open={id !== undefined} onOpenChange={(open) => { if (!open) onClose() }}>
      <DialogContent className="max-w-5xl">
        <DialogTitle>Audit log details</DialogTitle>
        <DialogDescription>
          Full immutable change context. Sensitive fields are redacted before the record is stored.
        </DialogDescription>
        {detail.isLoading && <TableLoading />}
        {detail.isError && <ErrorState error={detail.error} retry={detail.refetch} />}
        {data && (
          <>
            <div className="mt-5 flex flex-wrap items-start gap-2">
              <div className="mr-auto">
                <h2 className="text-lg font-bold">{data.action}</h2>
                <p className="mt-1 text-xs text-slate-400">
                  Audit #{data.id} · {formatDate(data.occurredAtUtc)}
                </p>
              </div>
              <Badge>{data.entityType}</Badge>
              {data.entityId && <Badge tone="neutral">{data.entityId}</Badge>}
            </div>
            <div className="mt-5 grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
              <DetailValue label="Actor" value={data.actorName} />
              <DetailValue label="User ID" value={data.userId || "System"} mono />
              <DetailValue label="IP address" value={data.ipAddress || "—"} mono />
              <DetailValue label="Entity type" value={data.entityType} mono />
              <DetailValue label="Entity ID" value={data.entityId || "—"} mono />
              <DetailValue label="Occurred" value={formatDate(data.occurredAtUtc)} />
            </div>
            <div className="mt-3 grid gap-3 sm:grid-cols-2">
              <DetailValue label="Correlation ID" value={data.correlationId || "—"} mono />
              <DetailValue label="Trace ID" value={data.traceId || "—"} mono />
            </div>
            <div className="mt-6 grid gap-4 lg:grid-cols-2">
              <AuditJsonPanel title="Before change" value={data.beforeJson} />
              <AuditJsonPanel title="After change" value={data.afterJson} />
            </div>
            <div className="mt-6 flex justify-end">
              <Button variant="secondary" onClick={onClose}>Close</Button>
            </div>
          </>
        )}
      </DialogContent>
    </Dialog>
  )
}

function AuditJsonPanel({ title, value }: { title: string; value?: string }) {
  return (
    <section className="min-w-0">
      <h3 className="text-sm font-bold">{title}</h3>
      {value ? (
        <pre className="mt-2 max-h-80 overflow-auto rounded-xl bg-slate-950 p-4 text-xs leading-5 text-slate-200">
          {formatJson(value)}
        </pre>
      ) : (
        <EmptyCopy>No values were recorded for this side of the change.</EmptyCopy>
      )}
    </section>
  )
}

function SettingsPage({ user }: { user: CurrentUser }) {
  const timezone = useQuery({
    queryKey: ["timezone"],
    queryFn: (context) => api<{
      windowsId: string
      ianaId: string
      currentUtc: string
    }>("/api/v1/system/time-zone", queryRequestOptions(context)),
    staleTime: Number.POSITIVE_INFINITY,
  })
  return <><PageHeader eyebrow="System" title="Settings" description="Runtime conventions and immutable platform defaults." /><div className="grid gap-4 md:grid-cols-2"><Card className="p-5"><h2 className="font-bold">Time convention</h2><dl className="mt-4 grid gap-3 text-sm"><div className="flex justify-between"><dt className="text-slate-400">Storage</dt><dd>UTC · datetime2(7)</dd></div><div className="flex justify-between"><dt className="text-slate-400">Windows ID</dt><dd>{timezone.data?.windowsId ?? "Bangladesh Standard Time"}</dd></div><div className="flex justify-between"><dt className="text-slate-400">IANA ID</dt><dd>{timezone.data?.ianaId ?? "Asia/Dhaka"}</dd></div></dl></Card><Card className="p-5"><h2 className="font-bold">Current session</h2><dl className="mt-4 grid gap-3 text-sm"><div className="flex justify-between"><dt className="text-slate-400">User</dt><dd>{user.email}</dd></div><div className="flex justify-between"><dt className="text-slate-400">Roles</dt><dd>{user.roles.join(", ")}</dd></div><div className="flex justify-between"><dt className="text-slate-400">Password state</dt><dd>{user.mustChangePassword ? "Change required" : "Current"}</dd></div></dl></Card></div></>
}

function StatusBadge({ status }: { status: QueueItem["status"] }) {
  const tone = status === "SUCCEEDED" ? "success" : status === "DEAD_LETTERED" ? "danger" : status === "PROCESSING" ? "warning" : status === "PENDING" ? "info" : "neutral"
  return <Badge tone={tone}>{statusLabel(status)}</Badge>
}

function Logo() {
  return <div className="relative grid size-9 place-items-center overflow-hidden rounded-xl bg-indigo-600 text-white shadow-lg shadow-indigo-600/20"><Blocks className="size-5" /><span className="absolute -right-1 -top-1 size-3 rounded-full bg-cyan-400" /></div>
}

function LoadingScreen() {
  return <div className="grid min-h-screen place-items-center"><div className="text-center"><Logo /><Spinner label="Loading operations plane…" showLabel className="mt-5" /></div></div>
}

function TableLoading() {
  return <Spinner label="Loading records…" showLabel className="justify-center p-10" />
}

function ErrorState({ error, retry }: { error: Error; retry: () => unknown }) {
  return <Card className="grid min-h-72 place-items-center p-8 text-center"><div><AlertTriangle className="mx-auto size-8 text-rose-500" /><h2 className="mt-3 font-bold">Unable to load this view</h2><p className="mt-1 text-sm text-slate-400">{error.message}</p><Button className="mt-4" variant="secondary" onClick={retry}><RefreshCw className="size-4" />Try again</Button></div></Card>
}

function ComponentError({
  error,
  retry,
  className,
}: {
  error: Error | null
  retry: () => unknown
  className?: string
}) {
  return (
    <div role="alert" className={cn("grid h-full place-items-center p-4 text-center", className)}>
      <div>
        <AlertTriangle className="mx-auto size-6 text-rose-500" />
        <p className="mt-2 text-sm font-semibold">Unable to load this panel</p>
        <p className="mt-1 max-w-sm text-xs text-slate-400">{error?.message ?? "The server returned no data."}</p>
        <Button className="mt-3" size="sm" variant="secondary" onClick={retry}>
          <RefreshCw className="size-3.5" />Try again
        </Button>
      </div>
    </div>
  )
}

const selectClassName = "h-10 w-full rounded-lg border border-slate-300 bg-white px-3 text-sm text-slate-950 outline-none focus:border-indigo-500 focus:ring-2 focus:ring-indigo-500/15 dark:border-slate-700 dark:bg-slate-950 dark:text-white"

function DetailValue({ label, value, mono = false }: { label: string; value: string; mono?: boolean }) {
  return (
    <div className="min-w-0 rounded-xl bg-slate-50 p-3 dark:bg-slate-950">
      <p className="text-[11px] font-semibold uppercase tracking-wide text-slate-400">{label}</p>
      <p className={cn("mt-1 break-words text-sm font-medium", mono && "font-mono text-xs")}>{value}</p>
    </div>
  )
}

function formatJson(value: string) {
  try {
    return JSON.stringify(JSON.parse(value), null, 2)
  } catch {
    return value
  }
}

function useDebouncedValue<T>(value: T, delayMilliseconds: number) {
  const [debouncedValue, setDebouncedValue] = React.useState(value)

  React.useEffect(() => {
    const timeout = window.setTimeout(
      () => setDebouncedValue(value),
      delayMilliseconds,
    )
    return () => window.clearTimeout(timeout)
  }, [delayMilliseconds, value])

  return debouncedValue
}

function EmptyState({ icon: Icon, title, copy }: { icon: React.ElementType; title: string; copy: string }) {
  return <div className="grid min-h-48 place-items-center p-8 text-center"><div><div className="mx-auto grid size-11 place-items-center rounded-xl bg-slate-100 text-slate-400 dark:bg-slate-800"><Icon className="size-5" /></div><p className="mt-3 font-semibold">{title}</p><p className="mt-1 max-w-sm text-xs leading-5 text-slate-400">{copy}</p></div></div>
}

function EmptyCopy({ children }: { children: React.ReactNode }) {
  return <p className="rounded-lg border border-dashed p-4 text-center text-xs text-slate-400">{children}</p>
}
