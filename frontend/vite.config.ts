import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'
import DevTools from 'vite-plugin-devtools'

// https://vite.dev/config/
export default defineConfig({
    plugins: [react(), DevTools()],
})
