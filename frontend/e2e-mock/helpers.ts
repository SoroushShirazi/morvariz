// Batch67 mocked-interaction helpers: real auth + org on the isolated Test API,
// deterministic fixture data everywhere else via route interception. No dev-inbox
// reads here: confirmation tokens are redeemed out-of-band by the test server's
// own dev endpoint is NOT used; instead register -> confirm needs the token...
// Simpler and honest: the API under test writes dev-inbox files (gitignored build
// output), and these helpers read the token exactly like frontend/e2e/helpers.ts.

import { readdir, readFile } from 'node:fs/promises';
import path from 'node:path';
import type { APIRequestContext, Page } from '@playwright/test';

export const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');

const INBOX = path.resolve(
  import.meta.dirname,
  '..',
  '..',
  'src',
  'DentalLab.Api',
  'bin',
  'Debug',
  'net10.0',
  'dev-inbox',
);

export async function apiPost(request: APIRequestContext, url: string, body: unknown): Promise<any> {
  const response = await request.post(`${API}${url}`, { data: body });
  if (!response.ok()) {
    throw new Error(`POST ${url} -> ${response.status()}: ${(await response.text()).slice(0, 300)}`);
  }
  const text = await response.text();
  return text ? JSON.parse(text) : {};
}

async function tokenFromInbox(prefix: string): Promise<string> {
  const files = (await readdir(INBOX)).filter((f) => f.startsWith(prefix)).sort();
  if (files.length === 0) throw new Error(`No dev-inbox file for ${prefix} in ${INBOX}`);
  const text = await readFile(path.join(INBOX, files[files.length - 1]), 'utf8');
  const match = /Token: (\S+)/.exec(text);
  if (!match) throw new Error(`No token in ${files[files.length - 1]}`);
  return match[1];
}

export interface SeededOrg {
  email: string;
  password: string;
  orgId: string;
  userId: string;
}

let counter = 0;

export async function seedOrg(request: APIRequestContext, tag: string): Promise<SeededOrg> {
  counter += 1;
  // Batch73 T1: run-tag namespacing (E2E_RUN_TAG from run-e2e.ps1 -Tag).
  // Appended (never prepended) so existing username-prefix matches keep working.
  const runTag = process.env.E2E_RUN_TAG;
  const suffix = runTag ? `${tag}-${runTag}-${Date.now()}-${counter}` : `${tag}-${Date.now()}-${counter}`;
  const user = `mock-${suffix}`;
  const email = `mock-${suffix}@lab.test`;
  const password = 'E2eStr0ngPass1!';
  const registered: any = await apiPost(request, '/auth/register', { userName: user, email, password });
  const userId = registered.userId as string;
  const token = await tokenFromInbox(`confirm-${userId.replace(/-/g, '')}`);
  await apiPost(request, '/auth/email/confirm', { userId, token });
  const login: any = await apiPost(request, '/auth/login', { userOrEmail: user, password });
  const memberless = login.tokens.accessToken as string;
  const created: any = await (await request.post(`${API}/orgs`, {
    data: { legalName: `Mock Lab ${suffix}`, timeZone: 'UTC' },
    headers: { Authorization: `Bearer ${memberless}` },
  })).json();
  return { email, password, orgId: created.orgId as string, userId };
}

export async function loginUI(page: Page, email: string, password: string): Promise<void> {
  await page.goto('/login');
  await page.locator('form input[autocomplete="username"]').fill(email);
  await page.locator('form input[type="password"]').fill(password);
  await page
    .locator('form', { has: page.locator('input[type="password"]') })
    .locator('button[type="submit"]')
    .click();
  await page.waitForURL(/\/(orgs\/new|gate|org\/|portal)/, { timeout: 20000 });
}
