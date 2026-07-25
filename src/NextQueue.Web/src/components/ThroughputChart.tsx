import * as React from "react"
import type { Dashboard } from "../lib/api"

const WIDTH = 720
const HEIGHT = 280
const PADDING = { top: 18, right: 18, bottom: 34, left: 46 }
const PLOT_WIDTH = WIDTH - PADDING.left - PADDING.right
const PLOT_HEIGHT = HEIGHT - PADDING.top - PADDING.bottom
const timeFormatter = new Intl.DateTimeFormat("en-BD", {
  hour: "2-digit",
  minute: "2-digit",
  timeZone: "Asia/Dhaka",
})
const numberFormatter = new Intl.NumberFormat("en-US", { notation: "compact" })

type ThroughputPoint = Dashboard["throughput"][number]

function createLinePath(
  data: ThroughputPoint[],
  value: (point: ThroughputPoint) => number,
  maximum: number,
) {
  return data.map((point, index) => {
    const x = pointX(index, data.length)
    const y = pointY(value(point), maximum)
    return `${index === 0 ? "M" : "L"} ${x.toFixed(2)} ${y.toFixed(2)}`
  }).join(" ")
}

function pointX(index: number, count: number) {
  if (count <= 1) return PADDING.left + PLOT_WIDTH / 2
  return PADDING.left + (index / (count - 1)) * PLOT_WIDTH
}

function pointY(value: number, maximum: number) {
  return PADDING.top + PLOT_HEIGHT - (value / maximum) * PLOT_HEIGHT
}

function ThroughputChart({ data }: { data: Dashboard["throughput"] }) {
  const [activeIndex, setActiveIndex] = React.useState<number>()
  const gradientId = React.useId().replaceAll(":", "")
  const chart = React.useMemo(() => {
    const maximum = Math.max(1, ...data.flatMap((point) => [point.succeeded, point.failed]))
    const succeededPath = createLinePath(data, (point) => point.succeeded, maximum)
    const failedPath = createLinePath(data, (point) => point.failed, maximum)
    const baseline = PADDING.top + PLOT_HEIGHT
    const areaPath = data.length === 0
      ? ""
      : `${succeededPath} L ${pointX(data.length - 1, data.length).toFixed(2)} ${baseline} L ${pointX(0, data.length).toFixed(2)} ${baseline} Z`
    const xTickIndexes = Array.from(new Set(
      [0, 0.33, 0.66, 1].map((position) =>
        Math.round(position * Math.max(0, data.length - 1))),
    ))
    const yTicks = [0, 0.25, 0.5, 0.75, 1].map((ratio) => ({
      value: maximum * ratio,
      y: pointY(maximum * ratio, maximum),
    }))
    return { maximum, succeededPath, failedPath, areaPath, xTickIndexes, yTicks }
  }, [data])

  if (data.length === 0) {
    return (
      <div className="grid h-full place-items-center text-sm text-slate-400">
        No throughput samples yet.
      </div>
    )
  }

  const active = activeIndex == null ? undefined : data[activeIndex]
  const activeX = activeIndex == null ? 0 : pointX(activeIndex, data.length)
  const tooltipWidth = 158
  const tooltipX = Math.min(
    WIDTH - PADDING.right - tooltipWidth,
    Math.max(PADDING.left, activeX - tooltipWidth / 2),
  )

  return (
    <svg
      viewBox={`0 0 ${WIDTH} ${HEIGHT}`}
      className="h-full w-full touch-none"
      role="img"
      aria-label="Succeeded and failed queue-item throughput over the last twelve hours"
      onPointerMove={(event) => {
        const rect = event.currentTarget.getBoundingClientRect()
        const viewX = ((event.clientX - rect.left) / rect.width) * WIDTH
        const ratio = Math.min(1, Math.max(0, (viewX - PADDING.left) / PLOT_WIDTH))
        const nextIndex = Math.round(ratio * Math.max(0, data.length - 1))
        setActiveIndex((current) => current === nextIndex ? current : nextIndex)
      }}
      onPointerLeave={() => setActiveIndex(undefined)}
    >
      <title>Queue throughput: succeeded and failed items</title>
      <defs>
        <linearGradient id={gradientId} x1="0" y1="0" x2="0" y2="1">
          <stop offset="0%" stopColor="#6366f1" stopOpacity="0.32" />
          <stop offset="100%" stopColor="#6366f1" stopOpacity="0.02" />
        </linearGradient>
      </defs>

      {chart.yTicks.map((tick) => (
        <g key={tick.y}>
          <line
            x1={PADDING.left}
            x2={WIDTH - PADDING.right}
            y1={tick.y}
            y2={tick.y}
            stroke="currentColor"
            className="text-slate-200 dark:text-slate-800"
          />
          <text
            x={PADDING.left - 9}
            y={tick.y + 4}
            textAnchor="end"
            className="fill-slate-400 text-[11px]"
          >
            {numberFormatter.format(tick.value)}
          </text>
        </g>
      ))}

      {chart.xTickIndexes.map((index) => (
        <text
          key={index}
          x={pointX(index, data.length)}
          y={HEIGHT - 9}
          textAnchor={index === 0 ? "start" : index === data.length - 1 ? "end" : "middle"}
          className="fill-slate-400 text-[11px]"
        >
          {timeFormatter.format(new Date(data[index].bucketStartUtc))}
        </text>
      ))}

      <path d={chart.areaPath} fill={`url(#${gradientId})`} />
      <path
        d={chart.succeededPath}
        fill="none"
        stroke="#6366f1"
        strokeWidth="2.5"
        vectorEffect="non-scaling-stroke"
      />
      <path
        d={chart.failedPath}
        fill="none"
        stroke="#f43f5e"
        strokeWidth="1.75"
        vectorEffect="non-scaling-stroke"
      />

      {active && (
        <g aria-hidden="true">
          <line
            x1={activeX}
            x2={activeX}
            y1={PADDING.top}
            y2={PADDING.top + PLOT_HEIGHT}
            stroke="#94a3b8"
            strokeDasharray="4 4"
          />
          <circle
            cx={activeX}
            cy={pointY(active.succeeded, chart.maximum)}
            r="4"
            fill="#6366f1"
            stroke="white"
            strokeWidth="2"
          />
          <circle
            cx={activeX}
            cy={pointY(active.failed, chart.maximum)}
            r="3.5"
            fill="#f43f5e"
            stroke="white"
            strokeWidth="2"
          />
          <g transform={`translate(${tooltipX} ${PADDING.top + 8})`}>
            <rect
              width={tooltipWidth}
              height="68"
              rx="9"
              fill="#0f172a"
              fillOpacity="0.94"
            />
            <text x="12" y="19" className="fill-slate-300 text-[10px]">
              {timeFormatter.format(new Date(active.bucketStartUtc))}
            </text>
            <circle cx="14" cy="37" r="3" fill="#818cf8" />
            <text x="23" y="41" className="fill-white text-[11px]">
              Succeeded {numberFormatter.format(active.succeeded)}
            </text>
            <circle cx="14" cy="55" r="3" fill="#fb7185" />
            <text x="23" y="59" className="fill-white text-[11px]">
              Failed {numberFormatter.format(active.failed)}
            </text>
          </g>
        </g>
      )}
    </svg>
  )
}

export default React.memo(ThroughputChart)
