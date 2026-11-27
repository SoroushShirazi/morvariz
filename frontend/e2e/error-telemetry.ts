// Global browser-error telemetry: every spec imports { test, expect } from here
// instead of '@playwright/test'. An auto fixture attaches pageerror / console-error /
// requestfailed collectors to each page; pageerrors ALWAYS fail the test (a real crash
// is never noise). Console errors and failed localhost requests are attached to the
// report for triage; specs opt into strict assertions where their paths are clean.

import { test as base, expect } from '@playwright/test';
import type { Page } from '@playwright/test';

export interface PageErrorSummary {
  pageerrors: string[];
  consoleErrors: string[];
  failedRequests: { url: string; method: string; failure: string }[];
}

const summaries = new Map<string, PageErrorSummary>();

export function summaryFor(testId: string): PageErrorSummary {
  return summaries.get(testId) ?? { pageerrors: [], consoleErrors: [], failedRequests: [] };
}

type TelemetryFixtures = {
  telemetry: PageErrorSummary;
};

export const test = base.extend<TelemetryFixtures>({
  telemetry: [async ({ page }: { page: Page }, use, testInfo) => {
    const summary: PageErrorSummary = { pageerrors: [], consoleErrors: [], failedRequests: [] };
    const key = `${testInfo.file}::${testInfo.title}`;
    summaries.set(key, summary);

    page.on('pageerror', (err) => {
      summary.pageerrors.push(String(err?.stack ?? err));
    });
    page.on('console', (msg) => {
      if (msg.type() === 'error') summary.consoleErrors.push(msg.text().slice(0, 500));
    });
    page.on('requestfailed', (req) => {
      // Local API/dev traffic only: external CDN fetches are known-offline by design
      // (see playwright.config.ts channel:chrome comment) and must not fail suites.
      const url = req.url();
      if (url.startsWith('http://127.0.0.1')) {
        summary.failedRequests.push({
          url: url.slice(0, 200),
          method: req.method(),
          failure: req.failure()?.errorText ?? 'unknown',
        });
      }
    });

    await use(summary);

    // Hard gate: uncaught page exceptions are real crashes, never acceptable noise.
    // Known/expected cases must be allowlisted per-spec with a reason, never globally muted.
    expect(
      summary.pageerrors,
      `uncaught pageerrors:\n${summary.pageerrors.join('\n---\n')}`,
    ).toEqual([]);
  }, { auto: true }],
});

export { expect };
