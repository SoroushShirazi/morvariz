// PWA verification against a PRODUCTION build served by `vite preview`
// (default dev suite has no service worker by design — see main.tsx).
// Run: npm run build, then `npx vite preview --port 4173 --strictPort
// --host 127.0.0.1` (from frontend/), then this spec. Every test skips
// honestly when the preview server is not running.

import { expect, test } from './error-telemetry';

const PREVIEW = 'http://127.0.0.1:4173';
let previewUp = false;

test.beforeAll(async ({ request }) => {
  try {
    const res = await request.get(`${PREVIEW}/manifest.webmanifest`);
    previewUp = res.ok();
  } catch {
    previewUp = false;
  }
});

function needPreview() {
  test.skip(!previewUp, 'production preview (:4173) is not running');
}

test('manifest is valid and installable-shaped', async ({ request }) => {
  needPreview();
  const res = await request.get(`${PREVIEW}/manifest.webmanifest`);
  expect(res.status()).toBe(200);
  const manifest = (await res.json()) as {
    name: string;
    short_name: string;
    start_url: string;
    display: string;
    theme_color: string;
    background_color: string;
    icons: { src: string; sizes: string; type: string; purpose?: string }[];
  };
  expect(manifest.name).toBeTruthy();
  expect(manifest.short_name).toBeTruthy();
  expect(manifest.display).toBe('standalone');
  const sizes = manifest.icons.map((i) => `${i.sizes}:${i.purpose ?? 'any'}`);
  expect(sizes).toContain('192x192:any');
  expect(sizes).toContain('512x512:any');
  expect(sizes).toContain('192x192:maskable');
  expect(sizes).toContain('512x512:maskable');
  for (const icon of manifest.icons) {
    const iconRes = await request.get(`${PREVIEW}${icon.src}`);
    expect(iconRes.status(), icon.src).toBe(200);
    expect(iconRes.headers()['content-type'], icon.src).toContain('image/png');
  }
});

test('shell wires manifest, theme color, and touch icon', async ({ request }) => {
  needPreview();
  const res = await request.get(`${PREVIEW}/`);
  expect(res.status()).toBe(200);
  const html = await res.text();
  expect(html).toContain('rel="manifest"');
  expect(html).toContain('name="theme-color"');
  expect(html).toContain('apple-touch-icon');
  const touch = await request.get(`${PREVIEW}/icons/apple-touch-icon.png`);
  expect(touch.status()).toBe(200);
});

test('service worker ships with an API bypass and versioned caches', async ({
  request,
}) => {
  needPreview();
  const res = await request.get(`${PREVIEW}/sw.js`);
  expect(res.status()).toBe(200);
  const body = await res.text();
  // Static guard: API/health traffic must never enter CacheStorage.
  expect(body).toContain('/api/');
  expect(body).toContain('skipWaiting');
  // Branded, release-bumped cache namespace. The exact number changes every
  // release, so assert the contract (brand + monotonic suffix) and that both
  // caches derive from it — never a stale literal from a previous rename.
  const version = /const CACHE_VERSION = '([^']+)'/.exec(body)?.[1] ?? '';
  expect(version).toMatch(/^morvariz-v\d+$/);
  expect(body).toContain('${CACHE_VERSION}-static');
  expect(body).toContain('${CACHE_VERSION}-shell');
});

test('offline reload serves the cached shell, API is never served stale', async ({
  page,
  context,
}) => {
  needPreview();
  await page.goto(`${PREVIEW}/login`);
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible({ timeout: 15000 });
  // The first load installs the worker but is not worker-controlled yet: wait for
  // control, then reload once ONLINE so navigation + assets actually prime the caches.
  await page.evaluate(() => navigator.serviceWorker.ready.then(() => undefined));
  await page.waitForFunction(() => navigator.serviceWorker.controller !== null);
  await page.reload();
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible({ timeout: 15000 });
  await page.waitForTimeout(1000);

  await context.setOffline(true);
  try {
    await page.reload();
    // Cached shell boots the product (login form), not the browser error page.
    await expect(page.getByRole('heading', { level: 1 })).toBeVisible({ timeout: 15000 });
    // API traffic bypasses the cache: it fails honestly instead of replaying data.
    const apiProbe = await page.evaluate(async () => {
      try {
        const res = await fetch('/api/v1/auth/login', { method: 'POST' });
        return `status:${res.status}`;
      } catch {
        return 'network-error';
      }
    });
    expect(apiProbe).toBe('network-error');
  } finally {
    await context.setOffline(false);
  }
});
