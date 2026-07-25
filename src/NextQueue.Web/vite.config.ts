import { defineConfig } from "vite"
import react from "@vitejs/plugin-react"
import tailwindcss from "@tailwindcss/vite"

function vendorChunk(id: string) {
  if (!id.includes("node_modules")) return
  if (id.includes("@microsoft/signalr")) return "signalr"
  if (
    id.includes("/react/") ||
    id.includes("/react-dom/") ||
    id.includes("/scheduler/")
  ) return "react-vendor"
  if (id.includes("@tanstack/react-query")) return "query-vendor"
  if (id.includes("react-hook-form") || id.includes("/zod/"))
    return "forms-vendor"
  if (
    id.includes("@radix-ui/") ||
    id.includes("class-variance-authority") ||
    id.includes("/clsx/") ||
    id.includes("/lucide-react/") ||
    id.includes("/sonner/") ||
    id.includes("/tailwind-merge/")
  ) return "ui-vendor"
}

export default defineConfig({
  plugins: [react(), tailwindcss()],
  build: {
    outDir: "../NextQueue.Api/wwwroot",
    emptyOutDir: true,
    chunkSizeWarningLimit: 600,
    rollupOptions: {
      output: { manualChunks: vendorChunk },
    },
  },
  server: {
    port: 5173,
    proxy: {
      "/api": {
        target: "https://localhost:7147",
        changeOrigin: true,
        secure: false,
      },
      "/hubs": {
        target: "https://localhost:7147",
        changeOrigin: true,
        secure: false,
        ws: true,
      },
    },
  },
})
