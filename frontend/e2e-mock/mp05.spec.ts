// MP05 mocked: academy Learn tab — discover, start, lesson, tour with route
// validation, knowledge check, persistence across reload, contextual entry.
import { expect, test } from '../e2e/error-telemetry';
import { loginUI, seedOrg } from './helpers';

async function openLearn(page: any, orgId: string) {
  await page.goto(`/org/${orgId}/academy?tab=learn`);
  await expect(page.getByRole('tablist').first()).toBeVisible({ timeout: 20000 });
  await expect(page.locator('[data-journey="start"]')).toBeVisible({ timeout: 20000 });
}

test.describe('mp05 onboarding academy (mocked API + real Test backend)', () => {
  test('discovers journeys, completes a lesson with knowledge check, resumes after reload', async ({ page, request }) => {
    const org = await seedOrg(request, 'mp05l');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await page.setViewportSize({ width: 1440, height: 900 });
    await loginUI(page, org.email, org.password);
    await openLearn(page, org.orgId);
    // Journey cards render with progress counts.
    await expect(page.locator('[data-journey="start"]')).toBeVisible({ timeout: 15000 });
    await page.locator('[data-journey="start"]').getByRole('button', { name: /Start|Resume/ }).click();
    await expect(page.locator('[data-lesson="command-center"]')).toBeVisible({ timeout: 15000 });
    await page.locator('[data-lesson="command-center"]').click();
    // Knowledge check: wrong answer first, then correct.
    await page.getByRole('radio', { name: 'Ctrl+S' }).check();
    await page.getByRole('button', { name: 'Knowledge check', exact: true }).click();
    await expect(page.getByText('Not correct')).toBeVisible({ timeout: 15000 });
    await page.getByRole('button', { name: 'Try again' }).click();
    await page.getByRole('radio', { name: 'Ctrl+K' }).check();
    await page.getByRole('button', { name: 'Knowledge check', exact: true }).click();
    await expect(page.getByText('Correct.')).toBeVisible({ timeout: 15000 });
    await page.getByRole('button', { name: 'Complete lesson' }).click();
    await expect(page.getByText('Completed', { exact: true }).first()).toBeVisible({ timeout: 15000 });
    // Reload: progress persists (resume path).
    await page.reload();
    await expect(page.locator('aside')).toBeVisible({ timeout: 20000 });
    await openLearn(page, org.orgId);
    await expect(page.locator('[data-journey="start"]')).toContainText('1/3');
  });

  test('guided tour validates real routes step by step', async ({ page, request }) => {
    const org = await seedOrg(request, 'mp05t');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await page.setViewportSize({ width: 1440, height: 900 });
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/academy?tab=learn&journey=start&lesson=welcome-tour`);
    await expect(page.getByRole('button', { name: 'Start guided tour' }).first()).toBeVisible({ timeout: 20000 });
    await page.getByRole('button', { name: 'Start guided tour' }).first().click();
    // Shell-level panel appears and survives navigation.
    const panel = page.locator('[data-tour-panel]');
    await expect(panel).toBeVisible({ timeout: 15000 });
    await expect(panel).toContainText('1/3');
    // Step 0 is the academy itself: already here → advance.
    await panel.getByRole('button', { name: 'Next step' }).click();
    await expect(panel).toContainText('2/3');
    // Not on /cases → Next disabled; follow the stop link (panel persists).
    await expect(panel.getByRole('button', { name: 'Next step' })).toBeDisabled();
    await panel.getByRole('link', { name: '/cases' }).click();
    await expect(page).toHaveURL(new RegExp(`/org/${org.orgId}/cases`));
    await expect(panel).toBeVisible();
    await expect(panel.getByRole('button', { name: 'Next step' })).toBeEnabled({ timeout: 15000 });
    await panel.getByRole('button', { name: 'Next step' }).click();
    await expect(panel).toContainText('3/3');
    await panel.getByRole('link', { name: '/queue' }).click();
    await expect(page).toHaveURL(new RegExp(`/org/${org.orgId}/queue`));
    await panel.getByRole('button', { name: 'Complete lesson' }).click();
    await expect(panel).toHaveCount(0);
  });

  test('visit exercise verifies the real route before completion', async ({ page, request }) => {
    const org = await seedOrg(request, 'mp05v');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await page.setViewportSize({ width: 1440, height: 900 });
    await loginUI(page, org.email, org.password);
    // (Single navigation: consecutive full-page loads can race the boot
    // silent-refresh single-flight and drop the session.)
    await page.goto(`/org/${org.orgId}/academy?tab=learn&journey=cases&lesson=open-case`);
    await expect(page.getByText('Practical exercise')).toBeVisible({ timeout: 20000 });
    // Verify disabled until on the target route.
    await expect(page.getByRole('button', { name: 'Verify visit' })).toBeDisabled();
    await page.getByRole('link', { name: 'Cases list reached' }).click();
    await expect(page).toHaveURL(new RegExp(`/org/${org.orgId}/cases`));
    // Wait for the shell visit journal (the verification source) — the URL
    // alone can match before the shell effect records the visit. All
    // academy keys are checked: user-scoped wins for reads.
    await expect(async () => {
      const dump: string = await page.evaluate(() => {
        const out: string[] = [];
        for (let i = 0; i < localStorage.length; i++) {
          const k = localStorage.key(i) ?? '';
          if (k.includes('academy')) out.push(localStorage.getItem(k) || '');
        }
        return out.join(' ');
      });
      expect(dump).toContain(':cases');
    }).toPass({ timeout: 15000 });
    await page.goBack();
    await expect(page.getByRole('button', { name: 'Verify visit' })).toBeEnabled({ timeout: 15000 });
    await page.getByRole('button', { name: 'Verify visit' }).click();
    await expect(page.getByText('Visit verified')).toBeVisible({ timeout: 15000 });
    await page.getByRole('button', { name: 'Complete lesson' }).click();
    await expect(page.getByText('Completed', { exact: true }).first()).toBeVisible({ timeout: 15000 });
  });

  test('first-run hint appears, starts learning, dismiss persists', async ({ page, request }) => {
    const org = await seedOrg(request, 'mp05h');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await page.setViewportSize({ width: 1440, height: 900 });
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/home`);
    await expect(page.locator('aside')).toBeVisible({ timeout: 20000 });
    const hint = page.locator('section', { has: page.getByText('Where should I begin?') });
    await expect(hint).toBeVisible({ timeout: 20000 });
    await hint.getByRole('link', { name: 'Start', exact: true }).click();
    await expect(page).toHaveURL(new RegExp(`/org/${org.orgId}/academy\\?tab=learn`));
    await page.goto(`/org/${org.orgId}/home`);
    await expect(page.locator('aside')).toBeVisible({ timeout: 20000 });
    // Starting nothing yet — hint still there until dismissed or a journey starts.
    await expect(page.locator('section', { has: page.getByText('Where should I begin?') })).toBeVisible({ timeout: 15000 });
    await page.getByRole('button', { name: 'Dismiss' }).first().click();
    await expect(page.locator('section', { has: page.getByText('Where should I begin?') })).toHaveCount(0);
    await page.reload();
    await expect(page.locator('aside')).toBeVisible({ timeout: 20000 });
    await expect(page.locator('section', { has: page.getByText('Where should I begin?') })).toHaveCount(0);
  });

  test('mobile + RTL render the Learn tab correctly', async ({ page, request }) => {
    const org = await seedOrg(request, 'mp05m');
    await page.addInitScript(() => { localStorage.setItem('dl.lang', 'fa'); localStorage.setItem('dl.theme', 'light'); });
    await page.setViewportSize({ width: 390, height: 844 });
    await loginUI(page, org.email, org.password);
    await openLearn(page, org.orgId);
    await expect(page.locator('[data-journey="start"]')).toBeVisible({ timeout: 15000 });
    await expect(page.locator('html')).toHaveAttribute('dir', 'rtl');
  });

  test('module pages link into the matching journey; palette opens the academy', async ({ page, request }) => {
    const org = await seedOrg(request, 'mp05x');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await page.setViewportSize({ width: 1440, height: 900 });
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/cases`);
    await expect(page.locator('aside')).toBeVisible({ timeout: 20000 });
    await page.getByRole('link', { name: 'Product learning' }).first().click();
    await expect(page).toHaveURL(new RegExp(`/org/${org.orgId}/academy\\?tab=learn&journey=cases`));
    await expect(page.locator('[data-lesson="case-lifecycle"]')).toBeVisible({ timeout: 15000 });
    await expect(page.locator('aside')).toBeVisible({ timeout: 20000 });
    await page.keyboard.press('ControlOrMeta+k');
    await expect(page.getByPlaceholder(/Search modules and records/)).toBeVisible({ timeout: 15000 });
    await page.getByPlaceholder(/Search modules and records/).fill('Product learning');
    await expect(page.locator('[role="dialog"]').getByText('Commands', { exact: false }).first()).toBeVisible({ timeout: 15000 });
  });
});
