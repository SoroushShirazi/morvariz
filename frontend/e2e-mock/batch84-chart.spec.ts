// Batch84 deep-link: full-page dental chart per case (mocked API).
// MP12: payload matches the real CaseChart contract (52 teeth, notation,
// case-level assets). Proves full chart renders, notation/dentition/table
// switching keeps canonical FDI identity, and the detail panel is honest.
import { expect, test } from '../e2e/error-telemetry';
import { seedOrg, loginUI } from './helpers';

const CASE = {
  caseId: 'case-9', caseNumber: 'C-9001', status: 'Draft', clinicId: 'c-1',
  clinicName: 'Mock Clinic', dentistId: null, dentistName: null, patientRef: 'P-9',
  priority: 'Normal', dueDate: null, notes: null, assignedMembershipId: null,
  workflowVersion: 1, hasSnapshot: false, createdAtUtc: '2026-10-01T10:00:00Z',
  lineCount: 1, revisionCount: 0,
};

function tooth(code: string, dentition: string, arch: string, quadrant: number, position: number, kind: string, universal: string, palmer: string, lines: unknown[] = []) {
  return { code, dentition, arch, quadrant, position, kind, universal, palmer, lines };
}

// Minimal but contract-complete chart: one recorded permanent tooth (11),
// one recorded deciduous tooth (51), the rest empty. Kind keys are lowercase
// wire keys; statuses are Active/Cancelled; assets are case-level.
const TEETH = [
  tooth('11', 'permanent', 'maxilla', 1, 1, 'incisor', '8', '1┘', [
    { lineId: 'l-1', catalogCode: 'CR', catalogName: 'E2E Crown', shade: 'A2', shadeSystem: null, material: 'Zirconia', implantSystem: null, implantComponentRef: null, prosthesisGroupId: null, unitRole: null, quantity: 1, status: 'Active', notes: null, catalogCategory: 'Crown', catalogIsActive: true },
  ]),
  tooth('12', 'permanent', 'maxilla', 1, 2, 'incisor', '7', '2┘'),
  tooth('13', 'permanent', 'maxilla', 1, 3, 'canine', '6', '3┘'),
  tooth('14', 'permanent', 'maxilla', 1, 4, 'premolar', '5', '4┘'),
  tooth('15', 'permanent', 'maxilla', 1, 5, 'premolar', '4', '5┘'),
  tooth('16', 'permanent', 'maxilla', 1, 6, 'molar', '3', '6┘'),
  tooth('17', 'permanent', 'maxilla', 1, 7, 'molar', '2', '7┘'),
  tooth('18', 'permanent', 'maxilla', 1, 8, 'molar', '1', '8┘'),
  tooth('21', 'permanent', 'maxilla', 2, 1, 'incisor', '9', '└1'),
  tooth('22', 'permanent', 'maxilla', 2, 2, 'incisor', '10', '└2'),
  tooth('23', 'permanent', 'maxilla', 2, 3, 'canine', '11', '└3'),
  tooth('24', 'permanent', 'maxilla', 2, 4, 'premolar', '12', '└4'),
  tooth('25', 'permanent', 'maxilla', 2, 5, 'premolar', '13', '└5'),
  tooth('26', 'permanent', 'maxilla', 2, 6, 'molar', '14', '└6'),
  tooth('27', 'permanent', 'maxilla', 2, 7, 'molar', '15', '└7'),
  tooth('28', 'permanent', 'maxilla', 2, 8, 'molar', '16', '└8'),
  tooth('31', 'permanent', 'mandible', 3, 1, 'incisor', '24', '┌1'),
  tooth('32', 'permanent', 'mandible', 3, 2, 'incisor', '23', '┌2'),
  tooth('33', 'permanent', 'mandible', 3, 3, 'canine', '22', '┌3'),
  tooth('34', 'permanent', 'mandible', 3, 4, 'premolar', '21', '┌4'),
  tooth('35', 'permanent', 'mandible', 3, 5, 'premolar', '20', '┌5'),
  tooth('36', 'permanent', 'mandible', 3, 6, 'molar', '19', '┌6'),
  tooth('37', 'permanent', 'mandible', 3, 7, 'molar', '18', '┌7'),
  tooth('38', 'permanent', 'mandible', 3, 8, 'molar', '17', '┌8'),
  tooth('41', 'permanent', 'mandible', 4, 1, 'incisor', '32', '1┐'),
  tooth('42', 'permanent', 'mandible', 4, 2, 'incisor', '31', '2┐'),
  tooth('43', 'permanent', 'mandible', 4, 3, 'canine', '30', '3┐'),
  tooth('44', 'permanent', 'mandible', 4, 4, 'premolar', '29', '4┐'),
  tooth('45', 'permanent', 'mandible', 4, 5, 'premolar', '28', '5┐'),
  tooth('46', 'permanent', 'mandible', 4, 6, 'molar', '27', '6┐'),
  tooth('47', 'permanent', 'mandible', 4, 7, 'molar', '26', '7┐'),
  tooth('48', 'permanent', 'mandible', 4, 8, 'molar', '25', '8┐'),
  tooth('51', 'deciduous', 'maxilla', 5, 1, 'incisor', 'E', 'A┘', [
    { lineId: 'l-2', catalogCode: 'DC', catalogName: 'Deciduous Crown', shade: 'A1', shadeSystem: null, material: null, implantSystem: null, implantComponentRef: null, prosthesisGroupId: null, unitRole: null, quantity: 1, status: 'Active', notes: null, catalogCategory: 'Crown', catalogIsActive: true },
  ]),
  tooth('52', 'deciduous', 'maxilla', 5, 2, 'incisor', 'D', 'B┘'),
  tooth('53', 'deciduous', 'maxilla', 5, 3, 'canine', 'C', 'C┘'),
  tooth('54', 'deciduous', 'maxilla', 5, 4, 'molar', 'B', 'D┘'),
  tooth('55', 'deciduous', 'maxilla', 5, 5, 'molar', 'A', 'E┘'),
  tooth('61', 'deciduous', 'maxilla', 6, 1, 'incisor', 'F', '└A'),
  tooth('62', 'deciduous', 'maxilla', 6, 2, 'incisor', 'G', '└B'),
  tooth('63', 'deciduous', 'maxilla', 6, 3, 'canine', 'H', '└C'),
  tooth('64', 'deciduous', 'maxilla', 6, 4, 'molar', 'I', '└D'),
  tooth('65', 'deciduous', 'maxilla', 6, 5, 'molar', 'J', '└E'),
  tooth('71', 'deciduous', 'mandible', 7, 1, 'incisor', 'O', '┌A'),
  tooth('72', 'deciduous', 'mandible', 7, 2, 'incisor', 'N', '┌B'),
  tooth('73', 'deciduous', 'mandible', 7, 3, 'canine', 'M', '┌C'),
  tooth('74', 'deciduous', 'mandible', 7, 4, 'molar', 'L', '┌D'),
  tooth('75', 'deciduous', 'mandible', 7, 5, 'molar', 'K', '┌E'),
  tooth('81', 'deciduous', 'mandible', 8, 1, 'incisor', 'P', 'A┐'),
  tooth('82', 'deciduous', 'mandible', 8, 2, 'incisor', 'Q', 'B┐'),
  tooth('83', 'deciduous', 'mandible', 8, 3, 'canine', 'R', 'C┐'),
  tooth('84', 'deciduous', 'mandible', 8, 4, 'molar', 'S', 'D┐'),
  tooth('85', 'deciduous', 'mandible', 8, 5, 'molar', 'T', 'E┐'),
];

const CHART = {
  caseId: 'case-9', caseNumber: 'C-9001', numberingSystem: 'FDI',
  permanentToothCount: 32, deciduousToothCount: 20,
  teeth: TEETH,
  unmappedLines: [], lineCount: 2, teethWithLines: 2, caseStatus: 'Draft',
  activeLines: 2, cancelledLines: 0, canAddItems: true, assets: [],
};

async function mockChart(page: import('@playwright/test').Page) {
  await page.route('**/api/v1/cases/case-9', (route) => route.fulfill({ json: CASE }));
  await page.route('**/api/v1/cases/case-9/chart*', (route) => route.fulfill({ json: CHART }));
}

test.describe('batch84 chart deep-link (mocked API)', () => {
  test('full chart renders per-case with a back link', async ({ page, request }) => {
    const org = await seedOrg(request, 'b84c');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await mockChart(page);
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/cases/case-9/chart`);
    await expect(page.getByRole('heading', { name: 'Dental chart' })).toBeVisible({ timeout: 15000 });
    await expect(page.getByText('FDI').first()).toBeVisible();
    await expect(page.getByRole('button', { name: /FDI 11/ })).toBeVisible();
    const back = page.getByRole('link', { name: 'Back to case' });
    await expect(back).toBeVisible();
    await expect(back).toHaveAttribute('href', `/org/${org.orgId}/cases/case-9`);
  });

  test('notation and dentition switching keeps canonical identity', async ({ page, request }) => {
    const org = await seedOrg(request, 'b84n');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await mockChart(page);
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/cases/case-9/chart`);
    await expect(page.getByRole('button', { name: /FDI 11/ })).toBeVisible({ timeout: 15000 });

    // Universal display: same tooth, derived label 8.
    await page.getByRole('tab', { name: 'Universal' }).click();
    await expect(page.getByRole('button', { name: /Universal 8/ })).toBeVisible();
    // Palmer display: same tooth, derived label 1┘.
    await page.getByRole('tab', { name: 'Palmer' }).click();
    await expect(page.getByRole('button', { name: /Palmer 1┘/ })).toBeVisible();
    // Back to FDI.
    await page.getByRole('tab', { name: 'FDI' }).click();
    await expect(page.getByRole('button', { name: /FDI 11/ })).toBeVisible();

    // Deciduous dentition: recorded tooth 51 with derived Universal E.
    await page.getByRole('tab', { name: 'Deciduous teeth' }).click();
    await expect(page.getByRole('button', { name: /FDI 51/ })).toBeVisible();
    await page.getByRole('button', { name: /FDI 51/ }).click();
    await expect(page.getByText('Deciduous Crown')).toBeVisible();
  });

  test('table view and tooth details are accessible alternatives', async ({ page, request }) => {
    const org = await seedOrg(request, 'b84t');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await mockChart(page);
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/cases/case-9/chart`);
    await expect(page.getByRole('button', { name: /FDI 11/ })).toBeVisible({ timeout: 15000 });

    await page.getByRole('tab', { name: 'Table' }).click();
    await expect(page.getByRole('table')).toBeVisible();
    await expect(page.getByRole('columnheader', { name: /Tooth/ })).toBeVisible();
    // Selecting from the table updates the shared detail panel.
    await page.getByRole('button', { name: /FDI 11.*Incisor/ }).first().click();
    await expect(page.getByText('E2E Crown')).toBeVisible();
    await expect(page.getByText('Files belong to the whole case')).toBeVisible();
  });
});
