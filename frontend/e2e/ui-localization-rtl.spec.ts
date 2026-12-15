// Phase 2 visual-audit regressions: Persian workspace must never show the
// server's English caveat sentences, and RTL segmented tabs must place the
// sliding indicator over the selected tab (not at the empty opposite edge).
import { expect, test } from './error-telemetry';
import { loginUI, seedOrg } from './helpers';

test.beforeEach(async ({ page }) => {
  await page.addInitScript(() => {
    localStorage.setItem('dl.lang', 'fa');
    localStorage.setItem('dl.theme', 'light');
  });
});

test('Persian workspace renders localized caveats instead of English server notes', async ({ page, request }) => {
  const seed = await seedOrg(request, `uiloc-${Date.now()}`);
  await loginUI(page, seed.email, seed.password);
  const base = `/org/${seed.orgId}`;
  const main = page.locator('main');
  const expectNoEnglish = async (...phrases: string[]) => {
    for (const phrase of phrases) await expect(main).not.toContainText(phrase);
  };

  await page.goto(`${base}/equipment-center`);
  await expect(page.getByRole('heading', { name: 'محدودیت‌های داده' })).toBeVisible({ timeout: 20000 });
  await expect(main).toContainText('گواهی ایمنی یا کالیبراسیون نیست');
  await expectNoEnglish('Availability is derived from persisted status', 'Actual equipment usage is not recorded');

  await page.goto(`${base}/customer-success`);
  await expect(page.getByText('مقایسه تاریخ واقعی تکمیل/تحویل با تاریخ سررسید پرونده؛ روز تقویمی.')).toBeVisible({ timeout: 20000 });
  await expect(main).toContainText('همه زمان‌ها UTC؛ زمان تقویمی سپری‌شده');
  await expectNoEnglish('On-time compares actual', 'All times UTC; calendar elapsed');

  await page.goto(`${base}/ops`);
  await expect(page.getByRole('heading', { name: 'پایداری و بازیابی' })).toBeVisible({ timeout: 20000 });
  await expect(main).toContainText('اعمال‌شده');
  await expectNoEnglish('Live per-organization depths', 'Live bytes from stored file metadata', 'No backup mechanism exists yet');

  await page.goto(`${base}/analytics`);
  await expect(page.getByRole('heading', { name: 'تحلیل‌ها' })).toBeVisible({ timeout: 20000 });
  await expect(main).toContainText('پرونده‌های فعال');
  await expect(main).toContainText('هر عدد به یک تعریف شاخص متصل است');
  await expectNoEnglish('Recent inspections (30d)', 'Shipments in transit', 'Every figure traces to a metric definition');

  await page.goto(`${base}/enterprise`);
  await expect(page.getByRole('heading', { name: 'سازمان' })).toBeVisible({ timeout: 20000 });
  await expect(main).toContainText('بر اساس شعبهٔ پردازش پرونده و ارز فاکتور گروه‌بندی شده');
  await expectNoEnglish('Grouped by the case', 'Branches capped at 10');

  await page.goto(`${base}/release`);
  await expect(page.getByRole('heading', { name: 'انتشار و پشتیبانی' })).toBeVisible({ timeout: 20000 });
  await expect(main).toContainText('اعمال‌شده');
  await expectNoEnglish('applied, 0 pending', 'applied,');

  await page.goto(`${base}/inventory-center`);
  await expect(page.getByRole('heading', { name: 'انبار هوشمند و ردیابی مواد' })).toBeVisible({ timeout: 20000 });
  await expect(main).toContainText('هیچ ماندهٔ ذخیره‌شده‌ای افشا نمی‌شود');
  await expectNoEnglish('On-hand and available quantities are derived', 'Historical movements with a free-text lot');

  await page.goto(`${base}/execution-center`);
  await expect(page.getByRole('heading', { name: /اجرای یکپارچه/ })).toBeVisible({ timeout: 20000 });
  await expect(main).toContainText('شمارش‌ها بر اساس ۵۰ کار باز/در حال انجام نخست است');
  await expectNoEnglish('Counts are based on the first 50', 'Blockers are current source-domain facts', 'No OEE, throughput');

  await page.goto(`${base}/records`);
  await expect(page.getByRole('heading', { name: /سوابق حکمرانی/ })).toBeVisible({ timeout: 20000 });
  await expect(main).toContainText('اسناد کنترل‌شده (منتشرشده)');
  await expectNoEnglish('Controlled documents (Released)', 'Changes under review', 'Open internal reviews');

  await page.goto(`${base}/tooth-map`);
  await expect(main).toContainText('انتخاب به معنای درمان نیست', { timeout: 20000 });
  await expectNoEnglish('Selection is not treatment', '3D selection is model-level');

  await page.goto(`${base}/automations`);
  await expect(page.getByRole('heading', { name: 'اتوماسیون‌ها', level: 1 })).toBeVisible({ timeout: 20000 });
  await expect(main).toContainText('اعلان پروندهٔ جدید');
  await expectNoEnglish('When a case is created, notify', 'Follow up an accepted case', 'Creates a task only');

  await page.goto(`${base}/branding`);
  await expect(page.getByRole('heading', { name: 'هویت بصری سازمان' })).toBeVisible({ timeout: 20000 });
  await expect(main).toContainText('دعوت به', { timeout: 20000 });
  await expectNoEnglish('Invitation to ');
});

async function indicatorOffset(page: import('@playwright/test').Page): Promise<number> {
  return page.evaluate(() => {
    const track = document.querySelector('[role="tablist"]');
    const active = track?.querySelector('[aria-selected="true"]');
    const indicator = track?.querySelector(':scope > span[aria-hidden]');
    if (!track || !active || !indicator) return 999;
    const a = active.getBoundingClientRect();
    const i = indicator.getBoundingClientRect();
    return Math.max(Math.abs(a.left - i.left), Math.abs(a.width - i.width));
  });
}

test('RTL segmented tabs align the sliding indicator with the selected tab', async ({ page, request }) => {
  const seed = await seedOrg(request, `uiltab-${Date.now()}`);
  await loginUI(page, seed.email, seed.password);
  for (const route of ['quality-intelligence', 'quality-center']) {
    await page.goto(`/org/${seed.orgId}/${route}`);
    const tablist = page.getByRole('tablist');
    await expect(tablist).toBeVisible({ timeout: 20000 });
    await expect.poll(() => indicatorOffset(page)).toBeLessThanOrEqual(1.5);
    // Moving selection by keyboard must move the indicator to the new tab.
    const first = tablist.getByRole('tab').first();
    await first.focus();
    await page.keyboard.press('ArrowLeft');
    await expect.poll(() => indicatorOffset(page)).toBeLessThanOrEqual(1.5);
    await expect(tablist.locator('[role="tab"][aria-selected="true"]')).not.toHaveText('نمای کلی');
  }
});
