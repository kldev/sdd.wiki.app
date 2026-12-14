import path from 'node:path'
import tailwindcss from '@tailwindcss/vite'
import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// https://vite.dev/config/
export default defineConfig({
  plugins: [react(), tailwindcss()],
  resolve: {
    alias: {
      '@': path.resolve(import.meta.dirname, './src'),
    },
  },
  // The production build goes straight into the Api's wwwroot: one host serves the API and the SPA.
  build: {
    outDir: '../src/SddWiki.Api/wwwroot',
    emptyOutDir: true,
  },
  server: {
    // In development Vite serves the front and passes the API to SddWiki.Api (dotnet run, port 5180) - no CORS.
    proxy: {
      '/api': 'http://localhost:5180',
      // the MCP server for agents: the token dialog shows this origin's /mcp
      '/mcp': 'http://localhost:5180',
      '/health': 'http://localhost:5180',
      '/openapi': 'http://localhost:5180',
    },
  },
})
