import * as React from "react"
import { useForm } from "react-hook-form"
import { z } from "zod"
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query"
import { HubConnectionBuilder } from "@microsoft/signalr"
import {
  Activity, AlertTriangle, Archive, Blocks, Boxes, CheckCircle2, ChevronRight,
  CircleGauge, Clock3, Command, Cpu, FileClock, KeyRound, ListFilter, Loader2,
  LogOut, Menu, Moon, Pause, Play, Plus, RefreshCw, Search, Server, Settings,
  ShieldCheck, Sun, Users, Workflow, XCircle,
} from "lucide-react"
import { toast } from "sonner"
import { useTheme } from "./components/ThemeProvider"
import {
  Badge, Button, Card, Dialog, DialogContent, DialogDescription, DialogTitle,
  DialogTrigger, Field, Input, Textarea,
} from "./components/ui"
import {
  ApiError, api, resetAntiforgeryToken, type ApiClientSummary, type CurrentUser, type Dashboard, type QueueDefinition,
  type QueueItem, type Worker,
} from "./lib/api"
import { cn, formatDate, formatNumber, statusLabel } from "./lib/utils"

type Page =
  | "overview" | "queues" | "items" | "dead-letters" | "schedules"
  | "workers" | "users" | "api-clients" | "audit" | "events" | "settings"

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
    queryFn: () => api<CurrentUser>("/api/v1/auth/me"),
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
  const visibleNav = nav.filter((item) => canOpenPage(item.page, user))

  React.useEffect(() => {
    if (!canOpenPage(page, user)) setPageState("overview")
  }, [page, user])

  const setPage = (value: Page) => {
    setPageState(value)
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
    const connection = new HubConnectionBuilder()
      .withUrl("/hubs/operations")
      .withAutomaticReconnect()
      .build()
    connection.on("operations-summary", (summary: Dashboard) => {
      queryClient.setQueryData(["dashboard"], summary)
    })
    connection.start().catch(() => undefined)
    return () => { void connection.stop() }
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
              {user.displayName.split(" ").map((x) => x[0]).slice(0, 2).join("").toUpperCase()}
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
    case "items": return <ItemsPage />
    case "dead-letters": return <ItemsPage deadLetters />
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
  const dashboard = useQuery({ queryKey: ["dashboard"], queryFn: () => api<Dashboard>("/api/v1/dashboard"), refetchInterval: 15_000 })
  if (dashboard.isLoading) return <PageSkeleton />
  if (dashboard.isError || !dashboard.data) return <ErrorState error={dashboard.error ?? new Error("Dashboard returned no data.")} retry={dashboard.refetch} />
  const data = dashboard.data
  const metrics = [
    ["Backlog", data.pending, "Waiting across all active queues", Boxes, "info"],
    ["Processing", data.processing, "Currently leased to workers", Activity, "warning"],
    ["Succeeded", data.succeededLast24Hours, "Completed in the last 24 hours", CheckCircle2, "success"],
    ["Dead letters", data.deadLettered, "Requires operator attention", XCircle, "danger"],
  ] as const

  return (
    <>
      <PageHeader eyebrow="Operate" title="System overview" description="Live queue health, throughput, and worker capacity. All times display in Bangladesh Standard Time." actions={<Button variant="secondary" size="sm" onClick={() => dashboard.refetch()}><RefreshCw className="size-3.5" />Refresh</Button>} />
      <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
        {metrics.map(([label, value, copy, Icon, tone]) => (
          <Card key={label} className="p-5">
            <div className="flex items-start justify-between"><div><p className="text-xs font-semibold text-slate-500">{label}</p><p className="mt-2 text-3xl font-bold tracking-tight">{formatNumber(value)}</p></div><div className={cn("rounded-lg p-2", tone === "danger" ? "bg-rose-50 text-rose-600 dark:bg-rose-950" : tone === "success" ? "bg-emerald-50 text-emerald-600 dark:bg-emerald-950" : tone === "warning" ? "bg-amber-50 text-amber-600 dark:bg-amber-950" : "bg-indigo-50 text-indigo-600 dark:bg-indigo-950")}><Icon className="size-4" /></div></div>
            <p className="mt-3 text-xs text-slate-400">{copy}</p>
          </Card>
        ))}
      </div>
      <div className="mt-4 grid gap-4 xl:grid-cols-[1.5fr_1fr]">
        <Card className="p-5">
          <div className="mb-5 flex items-center justify-between"><div><h2 className="font-bold">Throughput</h2><p className="text-xs text-slate-400">Twelve-hour item flow</p></div><Badge tone="info">5s live</Badge></div>
          <div className="h-72">
            <React.Suspense fallback={<div className="h-full animate-pulse rounded-lg bg-slate-100 dark:bg-slate-800" />}>
              <ThroughputChart data={data.throughput} />
            </React.Suspense>
          </div>
        </Card>
        <Card className="p-5">
          <div className="flex items-center justify-between"><div><h2 className="font-bold">Worker fleet</h2><p className="text-xs text-slate-400">Heartbeat within 30 seconds</p></div><Server className="size-4 text-slate-400" /></div>
          <div className="mt-6 grid grid-cols-2 gap-3">
            <div className="rounded-xl bg-emerald-50 p-4 dark:bg-emerald-950/40"><p className="text-2xl font-bold text-emerald-700 dark:text-emerald-300">{data.healthyWorkers}</p><p className="text-xs text-emerald-600">Healthy</p></div>
            <div className="rounded-xl bg-rose-50 p-4 dark:bg-rose-950/40"><p className="text-2xl font-bold text-rose-700 dark:text-rose-300">{data.staleWorkers}</p><p className="text-xs text-rose-600">Stale</p></div>
          </div>
          <div className="mt-5 space-y-3">
            {data.queues.slice(0, 5).map((queue) => (
              <div key={queue.name} className="flex items-center gap-3"><span className={cn("size-2 rounded-full", queue.isPaused ? "bg-amber-500" : "bg-emerald-500")} /><span className="min-w-0 flex-1 truncate text-sm font-medium">{queue.name}</span><span className="text-xs text-slate-400">{formatNumber(queue.processing)} active</span></div>
            ))}
            {data.queues.length === 0 && <EmptyCopy>No queues have been created.</EmptyCopy>}
          </div>
        </Card>
      </div>
    </>
  )
}

function QueuesPage({ user }: { user: CurrentUser }) {
  const queryClient = useQueryClient()
  const queues = useQuery({ queryKey: ["queues"], queryFn: () => api<QueueDefinition[]>("/api/v1/queues") })
  const canAdmin = user.roles.includes("ADMIN")
  const pause = useMutation({
    mutationFn: ({ queue, paused }: { queue: string; paused: boolean }) => api<void>(`/api/v1/queues/${queue}/${paused ? "pause" : "resume"}`, { method: "POST", mutation: true }),
    onSuccess: () => { toast.success("Queue state updated"); void queryClient.invalidateQueries({ queryKey: ["queues"] }) },
    onError: (error: Error) => toast.error(error.message),
  })

  return (
    <>
      <PageHeader eyebrow="Operate" title="Named queues" description="Configure concurrency, leases, retries, retention, and processing guarantees per workload." actions={canAdmin && <CreateQueueDialog />} />
      <Card className="overflow-hidden">
        <div className="overflow-x-auto">
          <table className="w-full min-w-[900px] text-left text-sm">
            <thead className="border-b bg-slate-50 text-[11px] uppercase tracking-wider text-slate-500 dark:border-slate-800 dark:bg-slate-950"><tr><th className="px-5 py-3">Queue</th><th>Mode</th><th>Concurrency</th><th>Lease</th><th>Retries</th><th>Retention</th><th>Status</th><th className="pr-5 text-right">Action</th></tr></thead>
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
                  <td className="pr-5 text-right"><Button size="sm" variant="secondary" disabled={pause.isPending} onClick={() => pause.mutate({ queue: queue.name, paused: !queue.isPaused })}>{queue.isPaused ? <Play className="size-3.5" /> : <Pause className="size-3.5" />}{queue.isPaused ? "Resume" : "Pause"}</Button></td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
        {queues.isLoading && <TableLoading />}
        {queues.data?.length === 0 && <EmptyState icon={Workflow} title="Create your first named queue" copy="Each queue gets independent concurrency, lease, retry, and retention controls." />}
      </Card>
    </>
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

function ItemsPage({ deadLetters = false }: { deadLetters?: boolean }) {
  const [search, setSearch] = React.useState("")
  const url = `/api/v1/items?take=100${deadLetters ? "&status=4" : ""}${search ? `&correlationId=${encodeURIComponent(search)}` : ""}`
  const items = useQuery({ queryKey: ["items", deadLetters, search], queryFn: () => api<{ items: QueueItem[]; nextCursor?: number }>(url) })
  return (
    <>
      <PageHeader eyebrow="Inspect" title={deadLetters ? "Dead letters" : "Queue items"} description={deadLetters ? "Inspect exhausted and permanent failures, then replay only after correcting the cause." : "Search recent items by queue, status, message type, correlation ID, and time."} actions={<Button variant="secondary" size="sm" onClick={() => items.refetch()}><RefreshCw className="size-3.5" />Refresh</Button>} />
      <Card>
        <div className="flex flex-col gap-3 border-b p-4 dark:border-slate-800 sm:flex-row">
          <div className="relative max-w-md flex-1"><Search className="absolute left-3 top-3 size-4 text-slate-400" /><Input className="pl-9" value={search} onChange={(event) => setSearch(event.target.value)} placeholder="Exact correlation ID…" /></div>
          <Button variant="secondary"><ListFilter className="size-4" />Filters</Button>
        </div>
        <div className="overflow-x-auto">
          <table className="w-full min-w-[900px] text-left text-sm"><thead className="border-b bg-slate-50 text-[11px] uppercase tracking-wider text-slate-500 dark:border-slate-800 dark:bg-slate-950"><tr><th className="px-5 py-3">Item</th><th>Queue</th><th>Status</th><th>Attempts</th><th>Priority</th><th>Enqueued</th><th className="pr-5">Correlation</th></tr></thead>
            <tbody className="divide-y divide-slate-100 dark:divide-slate-800">{items.data?.items.map((item) => <tr key={item.publicId} className="hover:bg-slate-50/60 dark:hover:bg-slate-800/30"><td className="px-5 py-4"><p className="font-medium">{item.messageType}</p><p className="font-mono text-[10px] text-slate-400">{item.publicId}</p></td><td><Badge>{item.queueName}</Badge></td><td><StatusBadge status={item.status} /></td><td>{item.attemptCount}</td><td>{item.priority}</td><td>{formatDate(item.enqueuedAtUtc)}</td><td className="max-w-48 truncate pr-5 font-mono text-xs text-slate-500">{item.correlationId ?? "—"}</td></tr>)}</tbody>
          </table>
        </div>
        {items.isLoading && <TableLoading />}
        {items.data?.items.length === 0 && <EmptyState icon={deadLetters ? CheckCircle2 : Archive} title={deadLetters ? "No dead letters" : "No queue items found"} copy={deadLetters ? "All workloads are currently within their retry policy." : "Items will appear here after producers enqueue work."} />}
      </Card>
    </>
  )
}

function WorkersPage() {
  const workers = useQuery({ queryKey: ["workers"], queryFn: () => api<Worker[]>("/api/v1/workers"), refetchInterval: 10_000 })
  return (
    <><PageHeader eyebrow="Capacity" title="Worker fleet" description="Each worker reports capacity and active leases every ten seconds." />
      <div className="grid gap-4 md:grid-cols-2 xl:grid-cols-3">{workers.data?.map((worker) => <Card key={worker.id} className="p-5"><div className="flex items-start justify-between"><div className="flex items-center gap-3"><div className="rounded-lg bg-indigo-50 p-2 text-indigo-600 dark:bg-indigo-950"><Cpu className="size-5" /></div><div><h2 className="font-bold">{worker.name}</h2><p className="text-xs text-slate-400">{worker.machineName}</p></div></div><Badge tone={worker.isStale ? "danger" : "success"}>{worker.isStale ? "STALE" : "HEALTHY"}</Badge></div><div className="mt-5 grid grid-cols-2 gap-3 text-sm"><div className="rounded-lg bg-slate-50 p-3 dark:bg-slate-950"><p className="text-xs text-slate-400">Active</p><p className="mt-1 font-bold">{worker.activeCount} / {worker.maxConcurrency}</p></div><div className="rounded-lg bg-slate-50 p-3 dark:bg-slate-950"><p className="text-xs text-slate-400">Version</p><p className="mt-1 font-mono text-xs">{worker.version}</p></div></div><p className="mt-4 text-xs text-slate-400">Last heartbeat {formatDate(worker.lastHeartbeatAtUtc)}</p></Card>)}</div>
      {workers.data?.length === 0 && <Card><EmptyState icon={Server} title="No workers online" copy="Start the NextQueue.Worker service after deploying the database scripts." /></Card>}
    </>
  )
}

function SchedulesPage() {
  const schedules = useQuery({ queryKey: ["schedules"], queryFn: () => api<Array<{ name: string; cron: string; enabled: boolean; owner: string }>>("/api/v1/schedules") })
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
  const users = useQuery({ queryKey: ["users"], queryFn: () => api<AdminUser[]>("/api/v1/admin/users") })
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
    temporaryPassword: z.string().min(12, "Use at least 12 characters."),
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
  const queues = useQuery({ queryKey: ["queues"], queryFn: () => api<QueueDefinition[]>("/api/v1/queues") })
  const clients = useQuery({ queryKey: ["api-clients"], queryFn: () => api<ApiClientSummary[]>("/api/v1/admin/api-clients") })
  const [credential, setCredential] = React.useState<string>()
  const [name, setName] = React.useState("")
  const [selected, setSelected] = React.useState<string[]>([])
  const create = useMutation({
    mutationFn: () => api<{ apiKey: string }>("/api/v1/admin/api-clients", { method: "POST", mutation: true, body: JSON.stringify({ name, queueNames: selected, expiresAtUtc: null }) }),
    onSuccess: (result) => {
      setCredential(result.apiKey)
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
  return <><PageHeader eyebrow="Integrate" title="API clients" description="Issue queue-scoped, revocable producer credentials. Secrets are displayed only once." /><div className="grid gap-4 lg:grid-cols-[1fr_.8fr]"><Card className="p-5"><h2 className="font-bold">Create producer credential</h2><p className="mt-1 text-xs text-slate-400">The backend stores only the SHA-256 hash of a 256-bit random secret.</p><div className="mt-5 grid gap-4"><Field label="Client name"><Input value={name} onChange={(event) => setName(event.target.value)} placeholder="Order service production" /></Field><Field label="Allowed queues"><div className="grid gap-2 rounded-lg border p-3">{queues.data?.map((queue) => <label key={queue.name} className="flex items-center gap-2 text-sm"><input type="checkbox" className="accent-indigo-600" checked={selected.includes(queue.name)} onChange={(event) => setSelected((current) => event.target.checked ? [...current, queue.name] : current.filter((x) => x !== queue.name))} />{queue.name}</label>)}{queues.data?.length === 0 && <span className="text-xs text-slate-400">Create a queue first.</span>}</div></Field><Button disabled={!name || selected.length === 0 || create.isPending} onClick={() => create.mutate()}><KeyRound className="size-4" />Issue API key</Button></div></Card><Card className="p-5"><h2 className="font-bold">One-time secret</h2>{credential ? <><p className="mt-2 text-sm text-amber-600">Copy this value now. It cannot be recovered.</p><pre className="mt-4 overflow-x-auto rounded-lg bg-slate-950 p-4 text-xs text-emerald-300">{credential}</pre><Button className="mt-3" variant="secondary" onClick={() => { void navigator.clipboard.writeText(credential); toast.success("Copied") }}>Copy key</Button></> : <EmptyState icon={KeyRound} title="No key issued in this session" copy="Create or rotate a client to reveal its credential once." />}</Card></div><Card className="mt-4 overflow-hidden"><div className="divide-y divide-slate-100 dark:divide-slate-800">{clients.data?.map((client) => <div key={client.clientId} className="flex flex-col gap-3 p-5 lg:flex-row lg:items-center"><div className="min-w-0 flex-1"><div className="flex items-center gap-2"><p className="font-semibold">{client.name}</p><Badge tone={client.isEnabled ? "success" : "danger"}>{client.isEnabled ? "ACTIVE" : "DISABLED"}</Badge></div><p className="mt-1 font-mono text-xs text-slate-400">nq_{client.keyPrefix}_••••••••</p><p className="mt-2 text-xs text-slate-400">{client.queueNames.join(", ")} · Last used {formatDate(client.lastUsedAtUtc)}</p></div><div className="flex gap-2"><Button size="sm" variant="secondary" disabled={!client.isEnabled || rotate.isPending} onClick={() => { if (window.confirm("Rotate this credential and immediately disable its current key?")) rotate.mutate(client.clientId) }}><RefreshCw className="size-3.5" />Rotate</Button><Button size="sm" variant="danger" disabled={!client.isEnabled || disable.isPending} onClick={() => { if (window.confirm("Disable this API client? Producers using it will be rejected.")) disable.mutate(client.clientId) }}>Disable</Button></div></div>)}</div>{clients.data?.length === 0 && <EmptyState icon={KeyRound} title="No API clients" copy="Issue a queue-scoped credential for a producer." />}</Card></>
}

function LogPage({ kind }: { kind: "audit-logs" | "user-events" }) {
  const logs = useQuery({ queryKey: [kind], queryFn: () => api<Array<Record<string, string | boolean | number | null>>>(`/api/v1/admin/${kind}?take=100`) })
  const audit = kind === "audit-logs"
  return <><PageHeader eyebrow="Govern" title={audit ? "Audit log" : "User events"} description={audit ? "Append-only records for security and configuration mutations." : "Authentication outcomes and important control-plane activity."} /><Card className="overflow-hidden"><div className="divide-y divide-slate-100 dark:divide-slate-800">{logs.data?.map((entry, index) => <div key={String(entry.id ?? index)} className="flex gap-4 p-5"><div className={cn("mt-0.5 rounded-lg p-2", audit ? "bg-indigo-50 text-indigo-600 dark:bg-indigo-950" : entry.isSuccessful ? "bg-emerald-50 text-emerald-600 dark:bg-emerald-950" : "bg-rose-50 text-rose-600 dark:bg-rose-950")}>{audit ? <ShieldCheck className="size-4" /> : <Activity className="size-4" />}</div><div className="min-w-0 flex-1"><div className="flex flex-wrap items-center gap-2"><p className="font-semibold">{String(entry.action ?? entry.eventType)}</p>{entry.entityType && <Badge>{String(entry.entityType)}</Badge>}{entry.isSuccessful === false && <Badge tone="danger">FAILED</Badge>}</div><p className="mt-1 text-xs text-slate-400">{String(entry.actorName ?? entry.detail ?? "System event")} · {formatDate(String(entry.occurredAtUtc))}</p></div><p className="hidden font-mono text-xs text-slate-400 md:block">{String(entry.ipAddress ?? "—")}</p></div>)}</div>{logs.data?.length === 0 && <EmptyState icon={audit ? ShieldCheck : Activity} title="No records yet" copy="Events appear here as operators use the system." />}</Card></>
}

function SettingsPage({ user }: { user: CurrentUser }) {
  const timezone = useQuery({ queryKey: ["timezone"], queryFn: () => api<{ windowsId: string; ianaId: string; currentUtc: string }>("/api/v1/system/time-zone") })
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
  return <div className="grid min-h-screen place-items-center"><div className="text-center"><Logo /><Loader2 className="mx-auto mt-5 size-5 animate-spin text-indigo-500" /><p className="mt-2 text-sm text-slate-400">Loading operations plane…</p></div></div>
}

function PageSkeleton() {
  return <div className="animate-pulse"><div className="h-5 w-32 rounded bg-slate-200 dark:bg-slate-800" /><div className="mt-3 h-8 w-64 rounded bg-slate-200 dark:bg-slate-800" /><div className="mt-8 grid grid-cols-4 gap-4">{Array.from({ length: 4 }).map((_, index) => <div key={index} className="h-32 rounded-xl bg-slate-200 dark:bg-slate-800" />)}</div></div>
}

function TableLoading() {
  return <div className="flex items-center justify-center gap-2 p-10 text-sm text-slate-400"><Loader2 className="size-4 animate-spin" />Loading records…</div>
}

function ErrorState({ error, retry }: { error: Error; retry: () => unknown }) {
  return <Card className="grid min-h-72 place-items-center p-8 text-center"><div><AlertTriangle className="mx-auto size-8 text-rose-500" /><h2 className="mt-3 font-bold">Unable to load this view</h2><p className="mt-1 text-sm text-slate-400">{error.message}</p><Button className="mt-4" variant="secondary" onClick={retry}><RefreshCw className="size-4" />Try again</Button></div></Card>
}

function EmptyState({ icon: Icon, title, copy }: { icon: React.ElementType; title: string; copy: string }) {
  return <div className="grid min-h-48 place-items-center p-8 text-center"><div><div className="mx-auto grid size-11 place-items-center rounded-xl bg-slate-100 text-slate-400 dark:bg-slate-800"><Icon className="size-5" /></div><p className="mt-3 font-semibold">{title}</p><p className="mt-1 max-w-sm text-xs leading-5 text-slate-400">{copy}</p></div></div>
}

function EmptyCopy({ children }: { children: React.ReactNode }) {
  return <p className="rounded-lg border border-dashed p-4 text-center text-xs text-slate-400">{children}</p>
}
