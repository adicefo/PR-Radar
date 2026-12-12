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
  server: {
    proxy: {
      '/api': {
        // PrRadar.Api "http" launch profile
        target: 'http://localhost:5164',
        // Keep Host as localhost:5173 so the API builds the GitHub callback URL and post-login redirect
        // on the web app's address. The string shorthand sets changeOrigin: true, which sends users to 5164.
        changeOrigin: false,
      },
    },
  },
})
