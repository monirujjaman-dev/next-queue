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
