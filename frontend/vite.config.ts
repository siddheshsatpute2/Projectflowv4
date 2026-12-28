import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';

// VITE_BASE_PATH is set by the GitHub Pages workflow (e.g. "/ProjectFlowv4/").
// __BUILD_STAMP__ is shown in the UI footer so a stale build is easy to spot.
export default defineConfig({
  base: process.env.VITE_BASE_PATH ?? '/',
  define: {
    __BUILD_STAMP__: JSON.stringify(new Date().toISOString())
  },
  plugins: [react()],
  server: { port: 5173 }
});
