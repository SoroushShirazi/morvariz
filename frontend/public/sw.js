// Morvariz service worker (hand-written, no build plugin).
//
// Cache strategy (deliberate, security-reviewed):
// - SAME-ORIGIN static assets (JS/CSS/fonts/images/manifest/icons): cache-first,
//   populated at runtime. These are public, content-hashed build outputs.
// - Navigations (HTML): network-first, falling back to the cached app shell so a
//   dropped connection shows the product (which then reports its own API errors)
//   instead of the browser error page.
// - NEVER cached: /api/*, /health*, POST/PUT/PATCH/DELETE, cross-origin, or any
//   response carrying an Authorization-sensitive payload. Authenticated data must
//   never sit in CacheStorage where a shared device could expose it.
// - The app is ONLINE-ONLY for data: the worker provides asset resilience and a
//   graceful shell, not offline data entry (no sync/conflict layer exists).
//
// Bump CACHE_VERSION on every release to invalidate old assets.

const CACHE_VERSION = 'morvariz-v5';
const STATIC_CACHE = `${CACHE_VERSION}-static`;
const SHELL_CACHE = `${CACHE_VERSION}-shell`;

function isApiRequest(url) {
  return url.pathname.startsWith('/api/') || url.pathname.startsWith('/health');
}

function isHtml(response) {
  return response.ok && (response.headers.get('content-type') || '').includes('text/html');
}

self.addEventListener('install', (event) => {
  // Take over promptly so security fixes ship fast; in-flight API calls are
  // unaffected (they bypass the cache entirely — see fetch handler).
  // Precache the app shell so an offline reload has a real fallback even
  // before a navigation has been handled by this worker.
  event.waitUntil((async () => {
    await self.skipWaiting();
    try {
      const shell = await caches.open(SHELL_CACHE);
      const fresh = await fetch('/index.html', { cache: 'no-store' });
      if (isHtml(fresh)) await shell.put('/index.html', fresh);
    } catch {
      /* offline install: the first online navigation will populate the shell */
    }
  })());
});

self.addEventListener('activate', (event) => {
  event.waitUntil(
    (async () => {
      const keys = await caches.keys();
      await Promise.all(
        keys
          .filter((k) => k.startsWith('morvariz-') && k !== STATIC_CACHE && k !== SHELL_CACHE)
          .map((k) => caches.delete(k)),
      );
      await self.clients.claim();
    })(),
  );
});

self.addEventListener('fetch', (event) => {
  const { request } = event;
  if (request.method !== 'GET') return;
  const url = new URL(request.url);
  if (url.origin !== self.location.origin) return;
  if (isApiRequest(url)) return;

  if (request.mode === 'navigate') {
    event.respondWith(
      (async () => {
        try {
          const fresh = await fetch(request);
          // Never overwrite the shell with an error/redirect page.
          if (isHtml(fresh)) {
            const shell = await caches.open(SHELL_CACHE);
            await shell.put('/index.html', fresh.clone());
          }
          return fresh;
        } catch {
          const shell = await caches.open(SHELL_CACHE);
          const cached = await shell.match('/index.html');
          // No cached shell (first visit while offline): honest 503, not a lie.
          return (
            cached ??
            new Response('Morvariz needs a connection for the first load.', {
              status: 503,
              headers: { 'Content-Type': 'text/plain; charset=utf-8' },
            })
          );
        }
      })(),
    );
    return;
  }

  // Static assets: cache-first.
  event.respondWith(
    (async () => {
      const cache = await caches.open(STATIC_CACHE);
      const hit = await cache.match(request);
      if (hit) return hit;
      const fresh = await fetch(request);
      if (fresh.ok && fresh.status === 200 && fresh.type === 'basic') cache.put(request, fresh.clone());
      return fresh;
    })(),
  );
});
