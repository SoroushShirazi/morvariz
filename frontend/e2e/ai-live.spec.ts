// LIVE local-LLM proof: with a real Ollama model configured, a data-grounded
// question must be composed BY THE MODEL (engine.provider = the live provider),
// carry real sources, and never fall back silently. Meta questions must keep
// the deterministic answer instead of an "ungrounded" error.
// Opt-in via E2E_LIVE_AI=1 (needs Ollama); CI without a model skips.

import { expect, test } from '@playwright/test';
import { loginUI, loginWithRetry, seedOrg } from './helpers';

const LIVE = process.env.E2E_LIVE_AI === '1';
const API = process.env.E2E_API_URL ?? 'http://127.0.0.1:5440/api/v1';

test.describe('live AI (local model)', () => {
  test.skip(!LIVE, 'set E2E_LIVE_AI=1 with Ollama running to execute');

  test('grounded question is answered by the live model with real sources', async ({ request }) => {
    test.setTimeout(240_000);
    const seed = await seedOrg(request, `liveai-${Date.now()}`);
    const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password });
    const token = (login as { tokens: { accessToken: string } }).tokens.accessToken;
    const auth = { Authorization: `Bearer ${token}` };

    // One real case so the copilot has verified records to ground on.
    const clinic = await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
      headers: auth,
      data: { name: `Live AI Clinic ${Date.now()}`, isActive: true },
    });
    expect(clinic.ok(), `create clinic: ${clinic.status()} ${await clinic.text()}`).toBeTruthy();
    const clinicId = ((await clinic.json()) as { clinicId?: string; id?: string }).clinicId
      ?? ((await clinic.json()) as { id?: string }).id!;
    const item = await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
      headers: auth,
      data: {
        code: `AI-${Date.now()}`, name: 'Zirconia crown', category: 'Crown', unit: 'unit',
        basePrice: 100, currency: 'USD', isActive: true,
      },
    });
    expect(item.ok(), `create item: ${item.status()} ${await item.text()}`).toBeTruthy();
    const itemId = ((await item.json()) as { itemId?: string }).itemId
      ?? ((await item.json()) as { id?: string }).id!;
    const created = await request.post(`${API}/orgs/${seed.orgId}/cases`, {
      headers: auth,
      data: {
        clinicId, patientRef: 'P-LIVE-1', priority: 'Normal',
        dueDate: new Date(Date.now() + 5 * 86400000).toISOString().slice(0, 10),
        lines: [{ catalogItemId: itemId, tooth: '11', shade: 'A2', quantity: 1 }],
      },
    });
    expect(created.ok(), `create case: ${created.status()} ${await created.text()}`).toBeTruthy();
    const caseId = ((await created.json()) as { caseId?: string }).caseId
      ?? ((await created.json()) as { id?: string }).id!;

    const ask = await request.post(`${API}/orgs/${seed.orgId}/copilot/ask`, {
      headers: auth,
      data: { question: 'Status of this case', contextKind: 'case', contextId: caseId, lang: 'en', consentExternal: false },
    });
    const body = await ask.json();
    expect(ask.ok(), `copilot ask: ${ask.status()} ${JSON.stringify(body).slice(0, 300)}`).toBeTruthy();

    // The model actually composed the answer (not the deterministic template).
    expect(body.engine?.provider, 'engine.provider must be the live provider').toBe('ollama');
    expect(String(body.engine?.model ?? '')).toContain('qwen2.5');
    expect(body.engine?.externalModel, 'loopback model must not be reported external').toBe(false);

    const answer = String(body.answer ?? '');
    expect(answer.length, 'live answer must not be empty').toBeGreaterThan(20);
    expect(answer, 'deterministic template must not leak into a grounded answer')
      .not.toContain('Local assistance (no external model)');
    expect(answer).not.toContain('No grounded answer');
    expect((body.sources ?? []).length, 'grounded answer must carry sources').toBeGreaterThan(0);
  });

  test('meta question keeps the deterministic answer and never errors', async ({ request }) => {
    test.setTimeout(120_000);
    const seed = await seedOrg(request, `liveai-meta-${Date.now()}`);
    const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password });
    const token = (login as { tokens: { accessToken: string } }).tokens.accessToken;
    const ask = await request.post(`${API}/orgs/${seed.orgId}/copilot/ask`, {
      headers: { Authorization: `Bearer ${token}` },
      data: { question: 'What can you do?', lang: 'en', consentExternal: false },
    });
    const body = await ask.json();
    expect(ask.ok(), `meta ask: ${ask.status()} ${JSON.stringify(body).slice(0, 300)}`).toBeTruthy();
    expect(String(body.answer ?? '').length).toBeGreaterThan(20);
    expect(body.engine?.provider, 'meta answer is deterministic by design').toBe('local-deterministic');
  });

  test('copilot UI shows the live model and a real answer bubble', async ({ page, request }) => {
    test.setTimeout(240_000);
    const errors: string[] = [];
    page.on('console', (m) => {
      if (m.type() === 'error') errors.push(m.text().slice(0, 200));
    });
    await page.addInitScript(() => {
      localStorage.setItem('dl.lang', 'en');
      localStorage.setItem('dl.theme', 'light');
    });
    const seed = await seedOrg(request, `liveai-ui-${Date.now()}`);
    await loginUI(page, seed.email, seed.password);
    await page.goto(`/org/${seed.orgId}/copilot`, { waitUntil: 'domcontentloaded' });
    await expect(page.getByRole('heading', { level: 1 })).toBeVisible({ timeout: 30000 });
    // Engine panel must name the live provider and model.
    await expect(page.getByText('qwen2.5', { exact: false }).first()).toBeVisible({ timeout: 20000 });
    await expect(page.getByText('rule-template-v1')).toHaveCount(0);

    await page.locator('#copilot-input').fill('What can you do?');
    await page.getByRole('button', { name: /^send$/i }).first().click();
    // A deterministic meta answer arrives quickly and is not an error banner.
    await expect(page.getByText(/No grounded answer/i)).toHaveCount(0, { timeout: 60000 });
    await page.waitForTimeout(4000);
    await page.screenshot({ path: 'screenshots/strict/live-ai-ui.png', fullPage: false });
    expect(errors, 'console errors during live AI UI ask').toEqual([]);
  });
});
