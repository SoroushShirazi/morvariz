import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';
import tailwindcss from '@tailwindcss/vite';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const __dirname = path.dirname(fileURLToPath(import.meta.url));

// Dev proxy keeps the API base relative in code (no hardcoded host in production bundles:
// production uses VITE_API_URL at build time, same-origin '/api/v1' by default).
// Target is 127.0.0.1 (never 'localhost'): on machines where localhost resolves to ::1
// first, the proxy would otherwise fail to connect even with the API running, surfacing
// as an empty HTTP 500 that looks like an application failure (verified incident).
// A dead upstream now yields 503 problem+json instead of an empty 500, so outages are
// diagnosable rather than mistaken for auth defects.
// Batch73: both the listen port and the API target are env-overridable
// (E2E_WEB_PORT / E2E_API_URL) so the exact current worktree can be tested on
// foreign-conflict-free ports; defaults preserve the canonical 5173 → 5199 pair.
const API_TARGET = process.env.E2E_API_URL?.replace(/\/api\/v1\/?$/, '') ?? 'http://127.0.0.1:5199';
const WEB_PORT = Number(process.env.E2E_WEB_PORT ?? 5173);

export default defineConfig({
  plugins: [react(), tailwindcss()],
  resolve: {
    alias: {
      '@': path.resolve(__dirname, 'src'),
    },
  },
  build: {
    rollupOptions: {
      output: {
        // React and the router rarely change between releases; pinning them in
        // their own chunk keeps that vendor code cached while the app entry
        // (which carries the i18n dictionaries) is re-fetched on a deploy.
        // three.js is deliberately NOT pinned: it is only reached through the
        // Studio's dynamic import, so Vite already ships it as one lazy chunk.
        manualChunks(id: string) {
          if (!id.includes('node_modules')) return undefined;
          if (/[\\/]node_modules[\\/](react|react-dom|react-router|scheduler)[\\/]/.test(id))
            return 'vendor-react';
          return undefined;
        },
      },
    },
  },
  server: {
    // Explicit IPv4 loopback + strict port: `localhost` may resolve to a dead ::1 on
    // some hosts, which breaks both page loads and proxying with misleading errors.
    // Fail loudly on port conflicts instead of silently shifting ports.
    host: '127.0.0.1',
    port: WEB_PORT,
    strictPort: true,
    proxy: {
      '/api': {
        target: API_TARGET,
        changeOrigin: true,
        configure: (proxy) => {
          (proxy as unknown as { on: (event: string, handler: (...args: never[]) => void) => void }).on(
            'error',
            ((...args: never[]) => {
              // http-proxy may hand us a raw socket instead of a response object;
              // never let diagnostics break the dev server itself.
              try {
                const res = args[2] as unknown as {
                  writeHead?: (status: number, headers: Record<string, string>) => void;
                  end?: (body: string) => void;
                  headersSent?: boolean;
                };
                if (res && typeof res.writeHead === 'function' && !res.headersSent) {
                  res.writeHead(503, { 'Content-Type': 'application/problem+json' });
                  res.end?.(
                    JSON.stringify({
                      code: 'dependency-unavailable',
                      title: 'API upstream is unreachable. Start the backend first.',
                      status: 503,
                    }),
                  );
                }
              } catch {
                /* diagnostics must never crash the dev server */
              }
            }) as never,
          );
        },
      },
      '/health': API_TARGET,
    },
  },
});
