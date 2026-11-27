// MP26 evidence: deterministic quality patterns over an isolated synthetic
// organization. All source records are created through the real API; only
// non-API stock movement rows and backdated timestamps use the isolated Test DB.

import { expect, test } from './error-telemetry';
import { execFileSync } from 'node:child_process';
import { mkdirSync } from 'node:fs';
import { loginUI, loginWithRetry, seedOrg } from './helpers';

const API = process.env.E2E_API_URL;
const DB = process.env.E2E_DB_NAME;
const EVIDENCE = '../docs/evidence/quality-intelligence';

// Isolation guard: this spec seeds cases, inspections and NCRs through the API
// and backdates rows directly in SQL. Both targets must therefore be stated
// explicitly, and the database must not be the Development database.
if (!API || !DB) {
  throw new Error(
    'Set E2E_API_URL and E2E_DB_NAME to an isolated API and test database before running MP26 evidence.');
}
if (!/test/i.test(DB)) {
  throw new Error(`Refusing to run MP26 evidence against non-test database '${DB}'.`);
}

async function shot(page: import('@playwright/test').Page, file: string) {
  await page.mouse.move(720, 520);
  await page.waitForTimeout(250);
  await page.screenshot({ path: `${EVIDENCE}/${file}` });
}

async function shotCard(page: import('@playwright/test').Page, file: string, title: string) {
  const section = page.locator('section')
    .filter({ has: page.getByRole('heading', { name: title, exact: true }) })
    .first();
  await section.scrollIntoViewIfNeeded();
  await page.waitForTimeout(200);
  await section.screenshot({ path: `${EVIDENCE}/${file}` });
}

function sql(statement: string) {
  execFileSync('sqlcmd', ['-S', 'localhost', '-E', '-d', DB, '-b', '-Q',
    `SET QUOTED_IDENTIFIER ON; ${statement}`], {
    stdio: 'pipe', encoding: 'utf8',
  });
}

test.skip(({ viewport }) => (viewport?.width ?? 0) < 640,
  'Quality evidence is captured on desktop with an explicit mobile/RTL pass.');
test.setTimeout(900_000);

test('mp26 evidence: quality patterns, evidence, review, trends, mobile and RTL', async ({ page, request }) => {
  mkdirSync(EVIDENCE, { recursive: true });
  const tag = `${Date.now()}`;
  const seed = await seedOrg(request, `mp26-${tag}`);
  const login = await loginWithRetry(request, {
    userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId,
  });
  const body = await login.json() as {
    tokens: { accessToken: string };
    memberships: { membershipId: string }[];
  };
  const auth = { Authorization: `Bearer ${body.tokens.accessToken}` };
  const membershipId = body.memberships[0].membershipId;

  async function api<T>(method: string, url: string, data?: unknown): Promise<T> {
    const response = await request.fetch(`${API}${url}`, {
      method,
      headers: { ...auth, 'Content-Type': 'application/json' },
      data: data === undefined ? undefined : JSON.stringify(data),
    });
    const text = await response.text();
    if (!response.ok()) throw new Error(`${method} ${url} -> ${response.status()}: ${text.slice(0, 300)}`);
    return (text ? JSON.parse(text) : {}) as T;
  }

  const clinic = await api<{ clinicId: string }>('POST', `/orgs/${seed.orgId}/clinics`, {
    name: `Quality Clinic ${tag}`, contactName: null, email: null, phone: null,
    address: null, preferences: null, contactConsent: true, preferredChannel: null,
  });
  const item = await api<{ itemId: string }>('POST', `/orgs/${seed.orgId}/catalog/items`, {
    code: `Q${tag.slice(-6)}`, name: 'Zirconia Crown', category: 'Crown',
    unit: 'unit', basePrice: 150, currency: 'USD', description: null,
  });
  const equipment = await api<{ equipmentId: string }>('POST', `/orgs/${seed.orgId}/equipment`, {
    name: 'Milling Unit Q', model: 'Q-1', serial: `SN-Q-${tag}`, location: 'Room Q',
  });
  const workcell = await api<{ workcellId: string }>('POST', `/orgs/${seed.orgId}/enterprise/workcells`, {
    name: 'Milling Cell Q', code: `MCQ${tag.slice(-5)}`, category: 'Milling', branchId: null,
  });
  await api('POST', `/enterprise/workcells/${workcell.workcellId}/equipment`, {
    equipmentId: equipment.equipmentId,
  });

  const template = await api<{ templateId: string }>('POST', `/orgs/${seed.orgId}/quality/templates`, {
    title: `Crown QC ${tag.slice(-5)}`, category: 'Crown', stage: 'Production',
  });
  await api('POST', `/quality/templates/${template.templateId}/revisions`, {
    title: 'Revision 1',
    itemsJson: JSON.stringify([{ text: 'Margin', requiresEvidence: false }]),
  });
  await api('POST', `/quality/templates/${template.templateId}/submit`);
  await api('POST', `/quality/templates/${template.templateId}/approve`);
  await api('POST', `/quality/templates/${template.templateId}/release`);

  const movementId = crypto.randomUUID();
  sql(`INSERT INTO inventory.StockMovements
 (MovementId,OrgId,ItemId,LocationId,Type,Quantity,Unit,CaseId,TaskId,ReservationId,TransferId,
  Lot,ExpiryDate,UnitCost,Currency,Reason,Reference,OpKey,ActorMembershipId,CreatedAtUtc)
 VALUES ('${movementId}','${seed.orgId}','${item.itemId}',NULL,'Consume',-1,'pc',NULL,NULL,NULL,NULL,
  'LOT-Q-${tag.slice(-5)}',NULL,NULL,NULL,NULL,NULL,NULL,'${membershipId}',SYSDATETIMEOFFSET());`);

  const cases: { caseId: string; taskId: string; operationId: string; inspectionId: string }[] = [];
  const failures = 7;
  for (let i = 0; i < 12; i++) {
    const kase = await api<{ caseId: string }>('POST', `/orgs/${seed.orgId}/cases`, {
      clinicId: clinic.clinicId, dentistId: null, patientRef: `P-Q-${tag}-${i}`,
      priority: 'Normal', dueDate: null, notes: 'Quality fixture',
      lines: [{ catalogItemId: item.itemId, tooth: '16', shade: 'A2', material: 'Zirconia', quantity: 1, notes: null }],
    });
    await api('POST', `/cases/${kase.caseId}/submit`);
    await api('POST', `/cases/${kase.caseId}/accept`);
    const task = await api<{ taskId: string }>('POST', `/cases/${kase.caseId}/tasks`, {
      title: `QC task ${i}`, notes: null, assignedMembershipId: membershipId, dueDate: null,
      requiredSkillId: null, priority: 'Normal',
    });
    const op = await api<{ operationId: string }>(
      'POST', `/cases/${kase.caseId}/tasks/${task.taskId}/operations`, {
        type: 'Mill', equipmentId: equipment.equipmentId,
      });
    const inspection = await api<{ inspectionId: string }>('POST', `/cases/${kase.caseId}/inspections`, {
      taskId: task.taskId,
      verdict: i < failures ? 'Fail' : 'Pass',
      reason: i < failures ? 'Margin open' : null,
      templateId: template.templateId, templateRevisionNumber: 1,
    });
    await api('POST', `/cases/${kase.caseId}/inspections/${inspection.inspectionId}/observations`, {
      item: 'Margin', observedValue: i < failures ? 'open' : 'closed', unit: 'state',
      reference: null, result: i < failures ? 'Fail' : 'Pass', evidenceAssetId: null,
    });
    cases.push({ caseId: kase.caseId, taskId: task.taskId, operationId: op.operationId, inspectionId: inspection.inspectionId });
  }

  const ncrIds: string[] = [];
  for (let i = 0; i < failures; i++) {
    const c = cases[i];
    const ncr = await api<{ ncrId: string }>('POST', `/cases/${c.caseId}/ncrs`, {
      inspectionId: c.inspectionId, category: 'Seal', title: `Seal issue ${i}`,
      description: 'Recorded seal finding', evidenceAssetId: null,
      taskId: c.taskId, operationId: i === 0 ? c.operationId : null,
      equipmentId: i === 0 ? equipment.equipmentId : null,
      materialMovementId: i === 1 ? movementId : null, opKey: null,
    });
    ncrIds.push(ncr.ncrId);
    const rework = await api<{ taskId: string }>(
      'POST', `/cases/${c.caseId}/inspections/${c.inspectionId}/rework`, {
        title: `Rework seal ${i}`, notes: null, assignedMembershipId: membershipId,
        dueDate: null, requiredSkillId: null, priority: 'Normal',
      });
    await api('POST', `/quality/ncrs/${ncr.ncrId}/rework-link`, { reworkTaskId: rework.taskId });
  }

  await api('POST', `/orgs/${seed.orgId}/quality/holds`, {
    scopeKind: 'Case', scopeId: cases[0].caseId, reason: 'Awaiting seal review',
  });
  await api('POST', `/quality/ncrs/${ncrIds[0]}/transitions`, {
    toStatus: 'UnderInvestigation', ownerId: membershipId, resolutionNote: null,
  });
  const investigation = await api<{ investigationId: string }>(
    'POST', `/quality/ncrs/${ncrIds[0]}/investigation`, { ownerId: membershipId });
  await api('POST', `/quality/investigations/${investigation.investigationId}/actions`, {
    title: 'Review seal process', responsibleId: membershipId, dueDate: null,
  });

  // Spread inspections across twelve UTC weeks for a meaningful trend while
  // keeping the P-chart explicitly ineligible (one inspection per week).
  for (let i = 0; i < cases.length; i++) {
    const when = `DATEADD(day,-${i * 7},SYSDATETIMEOFFSET())`;
    sql(`UPDATE cases.QualityInspections SET CreatedAtUtc=${when} WHERE InspectionId='${cases[i].inspectionId}';
UPDATE cases.InspectionObservations SET CreatedAtUtc=${when} WHERE InspectionId='${cases[i].inspectionId}';
UPDATE quality.Nonconformances SET CreatedAtUtc=${when} WHERE InspectionId='${cases[i].inspectionId}';`);
  }

  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  await loginUI(page, seed.email, seed.password);
  await page.waitForURL(new RegExp(`/org/${seed.orgId}`));
  await page.goto(`/org/${seed.orgId}/quality-intelligence`);
  await expect(page.getByRole('heading', { level: 1, name: 'Quality intelligence' }))
    .toBeVisible({ timeout: 20000 });
  await expect(page.getByText('Read-only analytical view.', { exact: false })).toBeVisible({ timeout: 20000 });
  await shot(page, 'qi-overview-en.png');

  const nav = page.getByRole('link', { name: 'Quality intelligence', exact: true }).last();
  await nav.scrollIntoViewIfNeeded();
  await expect(nav).toBeVisible();
  await shot(page, 'qi-nav-en.png');

  await page.getByRole('tab', { name: 'Patterns' }).click();
  await expect(page.getByText('Inspect').first()).toBeVisible({ timeout: 20000 });
  await shot(page, 'qi-patterns-en.png');

  await page.getByRole('tab', { name: 'Inspections' }).click();
  await expect(page.getByText('Inspection item patterns')).toBeVisible();
  await shot(page, 'qi-inspections-en.png');

  await page.getByRole('tab', { name: 'Nonconformances' }).click();
  await expect(page.getByText('Nonconformance recurrence')).toBeVisible();
  await shot(page, 'qi-ncrs-en.png');

  await page.getByRole('tab', { name: 'Rework' }).click();
  await expect(page.getByText('Rework patterns')).toBeVisible();
  await shot(page, 'qi-rework-en.png');

  await page.getByRole('tab', { name: 'Relationships' }).click();
  await expect(page.getByText('Workcell-associated findings')).toBeVisible();
  await shotCard(page, 'qi-workcells-en.png', 'Workcell-associated findings');
  await shotCard(page, 'qi-equipment-en.png', 'Equipment-associated findings');
  await shotCard(page, 'qi-materials-en.png', 'Material-lot associations');

  await page.getByRole('tab', { name: 'Trends and variation' }).click();
  await expect(page.getByText('This dataset is not eligible for a P-chart.')).toBeVisible();
  await expect(page.getByText('Weekly trend')).toBeVisible();
  await shot(page, 'qi-trends-en.png');

  await page.getByRole('tab', { name: 'Investigation' }).click();
  await expect(page.getByText('Human review')).toBeVisible({ timeout: 20000 });
  await shot(page, 'qi-insight-en.png');
  await page.getByText('Human review').scrollIntoViewIfNeeded();
  await page.getByLabel('Review state').selectOption('Reviewed');
  const note = page.getByLabel('Review note');
  await note.fill('Reviewed with quality lead');
  await page.getByRole('button', { name: 'Save review' }).click();
  await expect(page.getByText('Review saved.')).toBeVisible({ timeout: 20000 });
  await shotCard(page, 'qi-insight-review-en.png', 'Human review');

  await page.getByRole('tab', { name: 'Data quality' }).click();
  await expect(page.getByText('Data coverage')).toBeVisible();
  await shot(page, 'qi-dataquality-en.png');

  // No quality source record changed by the review.
  const inspections = await api<{ inspectionId: string; verdict: string }[]>(
    'GET', `/cases/${cases[0].caseId}/inspections`);
  expect(inspections.find((x) => x.inspectionId === cases[0].inspectionId)?.verdict).toBe('Fail');
  const holds = await api<{ holdId: string; status: string }[]>('GET', `/orgs/${seed.orgId}/quality/holds`);
  expect(holds.some((h) => h.status === 'Active')).toBe(true);

  // Empty organization: explicit not-instrumented state, not fabricated zero.
  const empty = await seedOrg(request, `mp26-empty-${Date.now()}`);
  const emptyLogin = await loginWithRetry(request, {
    userOrEmail: empty.email, password: empty.password, organizationId: empty.orgId,
  });
  const emptyAuth = { Authorization: `Bearer ${(await emptyLogin.json()).tokens.accessToken as string}` };
  const emptyReport = await request.get(
    `${API}/orgs/${empty.orgId}/quality-intelligence/report?days=90`, { headers: emptyAuth });
  expect(emptyReport.status()).toBe(200);
  const emptyBody = await emptyReport.json() as { overview: { inspections: number }; insights: unknown[] };
  expect(emptyBody.overview.inspections).toBe(0);
  expect(emptyBody.insights.length).toBe(0);

  // Cross-tenant insight review is denied.
  const report = await api<{ insights: { insightKey: string }[] }>(
    'GET', `/orgs/${seed.orgId}/quality-intelligence/report?days=90`);
  const cross = await request.post(
    `${API}/orgs/${empty.orgId}/quality-intelligence/insights/review`,
    { headers: { ...emptyAuth, 'Content-Type': 'application/json' },
      data: JSON.stringify({ insightKey: report.insights[0].insightKey, state: 'Reviewed', note: null }) });
  expect([403, 409]).toContain(cross.status());

  await page.setViewportSize({ width: 390, height: 844 });
  await page.goto(`/org/${seed.orgId}/quality-intelligence`);
  await expect(page.getByRole('heading', { level: 1, name: 'Quality intelligence' }))
    .toBeVisible({ timeout: 20000 });
  await expect(page.getByRole('heading', { name: 'Period comparison' }))
    .toBeVisible({ timeout: 30000 });
  await page.getByRole('heading', { name: 'Period comparison' }).scrollIntoViewIfNeeded();
  await page.evaluate(() => window.scrollBy(0, -150));
  await page.waitForTimeout(250);
  await shot(page, 'qi-mobile-en.png');

  await page.setViewportSize({ width: 1280, height: 900 });
  await page.goto(`/org/${seed.orgId}/quality-intelligence`);
  await page.getByRole('button', { name: 'Language' }).click();
  await page.getByRole('menuitemradio', { name: 'فارسی' }).click();
  await page.reload();
  await expect(page.getByRole('heading', { level: 1, name: /هوش کیفیت/ }))
    .toBeVisible({ timeout: 20000 });
  await shot(page, 'qi-rtl-fa.png');
});
