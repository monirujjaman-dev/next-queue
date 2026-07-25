import {
  Area,
  AreaChart,
  CartesianGrid,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis,
} from "recharts"
import type { Dashboard } from "../lib/api"

export default function ThroughputChart({ data }: { data: Dashboard["throughput"] }) {
  return (
    <ResponsiveContainer width="100%" height="100%">
      <AreaChart data={data}>
        <defs>
          <linearGradient id="succeeded" x1="0" y1="0" x2="0" y2="1">
            <stop offset="0%" stopColor="#6366f1" stopOpacity={0.35} />
            <stop offset="100%" stopColor="#6366f1" stopOpacity={0} />
          </linearGradient>
        </defs>
        <CartesianGrid vertical={false} stroke="#94a3b826" />
        <XAxis
          dataKey="bucketStartUtc"
          tickFormatter={(value) => new Date(value).toLocaleTimeString("en-BD", {
            hour: "2-digit",
            minute: "2-digit",
            timeZone: "Asia/Dhaka",
          })}
          tick={{ fontSize: 11, fill: "#94a3b8" }}
          axisLine={false}
          tickLine={false}
        />
        <YAxis
          tick={{ fontSize: 11, fill: "#94a3b8" }}
          axisLine={false}
          tickLine={false}
          width={38}
        />
        <Tooltip contentStyle={{ borderRadius: 10, borderColor: "#cbd5e1", fontSize: 12 }} />
        <Area type="monotone" dataKey="succeeded" stroke="#6366f1" strokeWidth={2} fill="url(#succeeded)" />
        <Area type="monotone" dataKey="failed" stroke="#f43f5e" strokeWidth={1.5} fill="transparent" />
      </AreaChart>
    </ResponsiveContainer>
  )
}
