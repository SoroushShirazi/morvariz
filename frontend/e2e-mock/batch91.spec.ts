// Batch91 mocked: academy skills, courses, requirements, team.
import { expect, test } from '../e2e/error-telemetry';
import { seedOrg, loginUI } from './helpers';

async function mockAcademy(page: import('@playwright/test').Page) {
  await page.route('**/api/v1/orgs/*/skills*', (route) => route.fulfill({
    json: [{ skillId: 'sk-1', name: 'Milling' }],
  }));
  await page.route('**/api/v1/workforce/courses', async (route) => {
    if (route.request().method() === 'POST') {
      await route.fulfill({ json: { courseId: 'c-9', title: 'Mill Basics', status: 'Draft', currentRevision: 1 }, status: 201 });
      return;
    }
    await route.fulfill({ json: [{ courseId: 'c-1', title: 'Mill Basics', status: 'Published', currentRevision: 2 }] });
  });
  await page.route('**/api/v1/workforce/courses/*/status', (route) => route.fulfill({ json: {} }));
  await page.route('**/api/v1/workforce/requirements', async (route) => {
    if (route.request().method() === 'POST') {
      await route.fulfill({ json: { requirementId: 'r-9' }, status: 201 });
      return;
    }
    await route.fulfill({ json: [{ requirementId: 'r-1', source: 'Organization', isMandatory: true, reason: 'Mill safety' }] });
  });
  await page.route('**/api/v1/workforce/team*', (route) => route.fulfill({
    json: [{ membershipId: 'm-1', displayName: 'tech-1', verifiedSkills: 1, activeAuthorizations: 0, pendingAssessments: 0, missingAcks: 1 }],
  }));
}

test.describe('batch91 academy (mocked API)', () => {
  test('skills show provenance and courses pin revisions', async ({ page, request }) => {
    const org = await seedOrg(request, 'b91s');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await mockAcademy(page);
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/academy`);
    await expect(page.getByText('Declared vs verified').first()).toBeVisible({ timeout: 15000 });
    await page.getByRole('tab', { name: 'Courses' }).click();
    await expect(page.getByText('Mill Basics').first()).toBeVisible({ timeout: 15000 });
    await page.getByRole('tab', { name: 'Assessments' }).click();
    await expect(page.getByText('Mill safety').first()).toBeVisible({ timeout: 15000 });
  });

  test('team view counts without rankings', async ({ page, request }) => {
    const org = await seedOrg(request, 'b91t');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await mockAcademy(page);
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/academy`);
    await page.getByRole('tab', { name: 'Team' }).click();
    await expect(page.getByText('tech-1').first()).toBeVisible({ timeout: 15000 });
  });
});
