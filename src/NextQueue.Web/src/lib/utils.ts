import { clsx, type ClassValue } from "clsx"
import { twMerge } from "tailwind-merge"

export function cn(...inputs: ClassValue[]) {
  return twMerge(clsx(inputs))
}

export function formatNumber(value: number | undefined) {
  return new Intl.NumberFormat("en-US", { notation: value && value > 9999 ? "compact" : "standard" })
    .format(value ?? 0)
}

export function formatDate(value?: string | null) {
  if (!value) return "—"
  return new Intl.DateTimeFormat("en-BD", {
    dateStyle: "medium",
    timeStyle: "medium",
    timeZone: "Asia/Dhaka",
  }).format(new Date(value))
}

export function statusLabel(value: string) {
  return value.replaceAll("_", " ")
}

export function dhakaInputFromUtc(value: string) {
  const parts = new Intl.DateTimeFormat("en-CA", {
    year: "numeric",
    month: "2-digit",
    day: "2-digit",
    hour: "2-digit",
    minute: "2-digit",
    second: "2-digit",
    hourCycle: "h23",
    timeZone: "Asia/Dhaka",
  }).formatToParts(new Date(value))
  const part = (type: Intl.DateTimeFormatPartTypes) =>
    parts.find((entry) => entry.type === type)?.value ?? ""
  return `${part("year")}-${part("month")}-${part("day")}T${part("hour")}:${part("minute")}:${part("second")}`
}

export function dhakaInputToUtc(value: string) {
  const normalized = value.length === 16 ? `${value}:00` : value
  const date = new Date(`${normalized}+06:00`)
  if (Number.isNaN(date.getTime())) throw new Error("Enter a valid Bangladesh date and time.")
  return date.toISOString()
}
