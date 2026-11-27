// Reproduces the intake wizard submit and reports exactly what the page shows
// afterwards, so a missing confirmation can be attributed instead of guessed.
import { chromium } from 'playwright';

const web = process.env.WEB ?? 'http://127.0.0.1:5541';
const user = process.env.USER_NAME ?? 'owner';
const pass = process.env.USER_PASS ?? '';
const lang = process.env.LANG_CODE ?? 'en';

const browser = await chromium.launch({ channel: 'chrome' });
const page = await (await browser.newContext({ viewport: { width: 1280, height: 900 } })).newPage();
page.on('console', (m) => { if (m.type() === 'error') console.log('CONSOLE', m.text().slice(0, 200)); });
page.on('response', async (r) => {
  if (r.url().includes('/cases') && r.request().method() === 'POST') {
    console.log('POST', r.status(), (await r.text().catch(() => '')).slice(0, 200));
  }
});

await page.goto(`${web}/login`, { waitUntil: 'domcontentloaded' });
await page.evaluate((l) => localStorage.setItem('dl.lang', l), lang);
await page.reload({ waitUntil: 'domcontentloaded' });
if (!/\/org\/[0-9a-f-]{36}/.test(page.url())) {
  await page.locator('form input[autocomplete="username"]').fill(user);
  await page.locator('form input[type="password"]').fill(pass);
  await page.locator('form', { has: page.locator('input[type="password"]') }).locator('button[type="submit"]').click();
  await page.waitForURL(/\/org\/[0-9a-f-]{36}/, { timeout: 60000 });
}
const org = /\/org\/([0-9a-f-]{36})/.exec(page.url())[1];
await page.goto(`${web}/org/${org}/cases`, { waitUntil: 'domcontentloaded' });
await page.waitForLoadState('networkidle', { timeout: 20000 }).catch(() => {});

await page.getByRole('button', { name: /new case/i }).first().click();
const clinic = page.getByRole('combobox', { name: 'Clinic', exact: true });
await clinic.selectOption({ index: 1 });
const patient = `PROBE-${Date.now().toString().slice(-6)}`;
await page.getByRole('textbox', { name: /patient ref/i }).fill(patient);
await page.getByRole('button', { name: /continue/i }).first().click();
await page.locator('input[placeholder="11"]').fill('11');
await page.locator('input[placeholder="A2"]').fill('A2');
for (let i = 0, n = await page.locator('select').count(); i < n; i++) {
  const sel = page.locator('select').nth(i);
  if ((await sel.locator('option').count()) > 2) { await sel.selectOption({ index: 1 }); break; }
}
await page.getByRole('button', { name: /continue/i }).first().click();
await page.locator('input[type="date"]').first().fill(new Date(Date.now() + 4 * 86400000).toISOString().slice(0, 10));
await page.getByRole('button', { name: /continue/i }).first().click();
await page.getByRole('button', { name: /submit case|create case/i }).first().click();

await page.waitForTimeout(4000);
const statuses = await page.locator('[role="status"]').allInnerTexts();
console.log('statuses:', JSON.stringify(statuses.slice(0, 8)));
const main = await page.locator('main').innerText();
console.log('mentions patient:', main.includes(patient));
console.log('mentions created:', /created/i.test(main));
console.log('wizard step:', (await page.getByRole('heading', { level: 3 }).first().innerText().catch(() => 'n/a')));
const banner = page.locator('[role="status"]').filter({ hasText: new RegExp(patient) });
console.log('banner with patient?', await banner.count());
await browser.close();
