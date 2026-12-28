import react from '@vitejs/plugin-react'
import { defineConfig } from 'vitest/config'

export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    // The API allows only this page address, so another port would not work
    strictPort: true,
  },
  test: {
    environment: 'jsdom',
    setupFiles: './src/testSetup.ts',
    // Without this, a test that reads a CSS file gets empty text
    css: true,
  },
})
