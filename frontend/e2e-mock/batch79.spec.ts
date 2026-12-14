// Batch79 mocked-interaction coverage: import queue + preflight/provenance,
// collections/lock/multiselect, measure modes, viewpoints persistence,
// review export manifest. Auth + org are real (isolated Test API); the 3D
// viewport renders with software WebGL; models come from synthetic buffers.
import { expect, test } from '../e2e/error-telemetry';
import { seedOrg, loginUI } from './helpers';

function tetraStl(name: string): { name: string; mimeType: string; buffer: Buffer } {
  const text = `solid ${name}
facet normal 0 0 1
outer loop
vertex 0 0 0
vertex 10 0 0
vertex 0 10 0
endloop
endfacet
facet normal 0 1 0
outer loop
vertex 0 0 0
vertex 0 0 10
vertex 10 0 0
endloop
endfacet
facet normal 1 0 0
outer loop
vertex 0 0 0
vertex 0 10 0
vertex 0 0 10
endloop
endfacet
facet normal -0.57 -0.57 -0.57
outer loop
vertex 10 0 0
vertex 0 0 10
vertex 0 10 0
endloop
endfacet
endsolid ${name}`;
  return { name, mimeType: 'model/stl', buffer: Buffer.from(text, 'utf8') };
}

test.describe('batch79 digital studio (mocked API)', () => {
  test('import queue ingests files with per-file results and provenance', async ({ page, request }) => {
    const org = await seedOrg(request, 'b79imp');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/studio`);

    const input = page.locator('input[type="file"]');
    await input.setInputFiles([tetraStl('jaw-a.stl'), tetraStl('jaw-b.stl')]);
    const queue = page.getByLabel('Import queue');
    await expect(queue.getByText('jaw-a.stl')).toBeVisible({ timeout: 30000 });
    await expect(queue.getByText('jaw-b.stl')).toBeVisible({ timeout: 30000 });
    await expect(queue.getByText('Imported', { exact: true }).first()).toBeVisible({ timeout: 30000 });

    // Both models land in the scene with format + provenance.
    await expect(page.getByText('jaw-a.stl').first()).toBeVisible();
    await expect(page.getByText('SHA-256').first()).toBeVisible();
    // Duplicate import of the same file is refused with an explanation.
    await input.setInputFiles([tetraStl('jaw-a.stl')]);
    await expect(page.getByText('Already queued or loaded', { exact: false })).toBeVisible({ timeout: 15000 });
  });

  test('collections organize, lock protects, bulk hides', async ({ page, request }) => {
    const org = await seedOrg(request, 'b79org');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/studio`);

    const input = page.locator('input[type="file"]');
    await input.setInputFiles([tetraStl('molar.stl')]);
    const modelsGroup = page.locator('aside#studio-tools > div', { has: page.getByRole('heading', { name: 'Models' }) });
    await expect(modelsGroup.getByText('molar.stl').first()).toBeVisible({ timeout: 30000 });

    // Collection lifecycle: create, move, collapse.
    const modelsPanel = page.locator('aside#studio-tools > div').first();
    await modelsPanel.getByLabel('New collection…').fill('Upper');
    await modelsPanel.getByRole('button', { name: 'Add', exact: true }).click();
    await expect(page.getByText('Upper (0)')).toBeVisible();
    await modelsGroup.getByText('molar.stl').first().click();
    const card = modelsGroup.locator('li', { has: page.getByText('molar.stl') }).first();
    await card.getByLabel('Collection').selectOption({ label: 'Upper' });
    await expect(page.getByText('Upper (1)')).toBeVisible();
    await modelsGroup.getByRole('button', { name: /Upper \(1\)/ }).click();
    await expect(modelsGroup.getByText('molar.stl')).toHaveCount(0);
    await modelsGroup.getByRole('button', { name: /Upper \(1\)/ }).click();
    await expect(modelsGroup.getByText('molar.stl').first()).toBeVisible();

    // Lock blocks transform handles with an explanation.
    await page.getByRole('button', { name: 'Lock' }).click();
    await expect(page.getByText('Locked against accidental moves').first()).toBeVisible();

    // Multi-select bulk hide isolates visibility.
    await card.getByLabel('Bulk actions: molar.stl').check();
    await page.getByRole('button', { name: 'Hide all' }).click();
    await expect(card.getByRole('button', { name: 'Show', exact: true })).toBeVisible();
  });

  test('measure modes arm, viewpoints persist, export downloads a manifest', async ({ page, request }) => {
    const org = await seedOrg(request, 'b79rev');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/studio`);

    const input = page.locator('input[type="file"]');
    await input.setInputFiles([tetraStl('crown.stl')]);
    await expect(page.getByText('crown.stl').first()).toBeVisible({ timeout: 30000 });

    // Circle + probe + area modes arm with honest hints.
    await page.getByRole('button', { name: 'Circle', exact: true }).click();
    await expect(page.getByText(/three surface points/)).toBeVisible();
    await page.getByRole('button', { name: 'Probe', exact: true }).click();
    await expect(page.getByText(/Hover the surface/)).toBeVisible();
    await page.getByRole('button', { name: 'Area', exact: true }).click();
    await expect(page.getByText(/Click triangles/)).toBeVisible();

    // Viewpoint persists across reload (browser-local, labeled).
    await page.getByLabel('View name…').fill('Buccal');
    await page.getByRole('button', { name: 'Save view' }).click();
    await expect(page.getByRole('button', { name: 'Buccal' }).first()).toBeVisible();
    await page.reload();
    await expect(page.getByRole('button', { name: 'Buccal' }).first()).toBeVisible({ timeout: 15000 });

    // Export manifest downloads JSON describing the visible scene.
    const [download] = await Promise.all([
      page.waitForEvent('download', { timeout: 15000 }),
      page.getByRole('button', { name: 'Manifest (JSON)' }).click(),
    ]);
    const path = await download.path();
    expect(path).toBeTruthy();
  });
});
