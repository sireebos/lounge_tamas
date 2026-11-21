import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';
import tailwindcss from '@tailwindcss/vite';

export default defineConfig({
  plugins: [react(), tailwindcss()],
  server: {
    port: 5173,
    host: true,
    proxy: {
      '/api': 'http://localhost:4000',
      '/products': 'http://localhost:4000',
      '/assets': 'http://localhost:4000',
      '/uploads': 'http://localhost:4000',
    },
  },
});
