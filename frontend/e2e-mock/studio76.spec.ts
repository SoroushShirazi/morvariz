// Batch76 Pillar B: 3D studio mobile + interaction proofs (mocked API).
// WebGL runs for real (system Chrome); page data is mocked where needed.
// Auth + org are real (isolated Test API).
import { expect, test } from '../e2e/error-telemetry';
import { seedOrg, loginUI } from './helpers';

test.describe('studio mobile workspace (mocked API)', () => {
  test.describe('phone layout', () => {
    test.use({ viewport: { width: 390, height: 844 } });

    test('tools drawer collapses on phones, fullscreen control exists', async ({ page, request }) => {
    const org = await seedOrg(request, 'm76studio');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/studio`);

    const toggle = page.getByRole('button', { name: 'Hide tools' });
    await expect(toggle).toBeVisible();
    await toggle.click();
    await expect(page.getByRole('button', { name: 'Show tools' })).toBeVisible();
    await expect(page.getByRole('button', { name: 'Fullscreen' })).toBeVisible();
  });
  });

  test('canvas owns touch gestures and presets report state', async ({ page, request }) => {
    const org = await seedOrg(request, 'm76touch');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/studio`);

    const canvas = page.locator('canvas').first();
    await page.getByTestId('studio-empty').getByRole('button', { name: 'Load sample' }).click();
    await expect(canvas).toBeVisible({ timeout: 30000 });
    expect(await canvas.evaluate((el) => getComputedStyle(el).touchAction)).toBe('none');
    await expect(canvas).toHaveAttribute('tabindex', '0');
    await page.getByRole('button', { name: 'Iso', exact: true }).click();
    await expect(page.getByRole('button', { name: 'Iso', exact: true })).toHaveAttribute('aria-pressed', 'true');
  });

  test('large synthetic model parses with real stats (no invented figures)', async ({ page, request }) => {
    const org = await seedOrg(request, 'm76big');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/studio`);

    // 20k-triangle synthetic binary STL (~1 MiB): generated in-test, never stored.
    const count = 20000;
    const buf = Buffer.alloc(84 + count * 50);
    buf.writeUInt32LE(count, 80);
    for (let i = 0; i < count; i++) {
      const o = 84 + i * 50;
      buf.writeFloatLE(0, o); buf.writeFloatLE(0, o + 4); buf.writeFloatLE(1, o + 8);
      buf.writeFloatLE(i % 97, o + 12); buf.writeFloatLE((i * 7) % 89, o + 16); buf.writeFloatLE((i * 13) % 83, o + 20);
      buf.writeFloatLE(i % 91, o + 24); buf.writeFloatLE((i * 3) % 79, o + 28); buf.writeFloatLE((i * 5) % 71, o + 32);
      buf.writeFloatLE(i % 101, o + 36); buf.writeFloatLE((i * 11) % 97, o + 40); buf.writeFloatLE((i * 17) % 93, o + 44);
      buf.writeUInt16LE(0, o + 48);
    }
    const started = Date.now();
    await page.locator('input[type="file"]').first().setInputFiles({
      name: 'big-synthetic.stl', mimeType: 'model/stl', buffer: buf,
    });
    await expect(page.getByText('Triangles', { exact: true }).first()).toBeVisible({ timeout: 60000 });
    // eslint-disable-next-line no-console
    console.log(`PERF76 synthetic STL: ${count} tris, ${(buf.length / 1048576).toFixed(2)} MiB, wall ${(Date.now() - started) / 1000}s to first stats paint`);
    await expect(page.getByText('20,000', { exact: false }).first()).toBeVisible({ timeout: 30000 });
  });
});
