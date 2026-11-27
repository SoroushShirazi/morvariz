// Logs every non-2xx response and console error while signing in and opening a
// handful of routes. Used to attribute 404s to a real backend endpoint instead
// of guessing from a generic "Failed to load resource" console line.
//
// Usage: node tools/ui-net-probe.mjs <webUrl> <user> <pass> [routes...]
import { chromium } from 'playwright';

const web = process.argv[2] ?? 'http://127.0.0.1:5540';
const user = process.argv[3] ?? 'owner';
const pass = process.argv[4] ?? '';
const extra = process.argv.slice(5);

const browser = await chromium.launch({ channel: 'chrome' });
const ctx = await browser.newContext({ viewport: { width: 1280, height: 800 } });
const page = await ctx.newPage();

const bad = [];
const consoleErrors = [];
page.on('response', (r) => {
  if (r.status() >= 400) bad.push({ status: r.status(), url: r.url(), method: r.request().method() });
});
page.on('console', (m) => {
  if (m.type() === 'error') consoleErrors.push(m.text().slice(0, 220));
});
page.on('requestfailed', (r) => bad.push({ status: 0, url: r.url(), method: r.request().method(), error: r.failure()?.errorText }));

const mark = (label) => console.log(`\n--- ${label} ---`);

mark('login');
await page.goto(`${web}/login`, { waitUntil: 'domcontentloaded' });
await page.locator('form input[autocomplete="username"]').fill(user);
await page.locator('form input[type="password"]').fill(pass);
await page.locator('form', { has: page.locator('input[type="password"]') }).locator('button[type="submit"]').click();
await page.waitForURL(/\/org\/[0-9a-f-]{36}/, { timeout: 60000 });
await page.waitForLoadState('networkidle', { timeout: 20000 }).catch(() => {});
const org = /\/org\/([0-9a-f-]{36})/.exec(page.url())[1];
console.log('org', org);

for (const route of ['', '/cases', ...extra]) {
  mark(`route ${route || '/'}`);
  await page.goto(`${web}/org/${org}${route}`, { waitUntil: 'domcontentloaded' });
  await page.waitForLoadState('networkidle', { timeout: 20000 }).catch(() => {});
}

mark('non-2xx responses');
for (const b of bad) console.log(`${b.status} ${b.method} ${b.url}${b.error ? ' ' + b.error : ''}`);
mark('console errors');
for (const e of consoleErrors) console.log(e);

await browser.close();
