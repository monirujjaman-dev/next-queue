import { defineConfig } from "vite"
import react from "@vitejs/plugin-react"
import tailwindcss from "@tailwindcss/vite"

export default defineConfig({
  plugins: [react(), tailwindcss()],
  build: {
    outDir: "../NextQueue.Api/wwwroot",
    emptyOutDir: true,
    chunkSizeWarningLimit: 600,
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
