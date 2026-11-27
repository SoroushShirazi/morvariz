// Centralized API-error interpreter: every user-facing failure message in the app resolves
// through here, from the STABLE problem `code` (or HTTP status / failure kind) — never by
// translating raw backend English strings after the fact. Unknown codes fall back to a safe
// localized message; technical details (correlation id, field names) stay diagnostic-only
// and are never shown as the primary message. Single message per failure: callers render
// exactly what this returns, so duplicate notifications cannot arise from one error.

import { ApiError, type Problem } from '../api/client';
import type { Dict } from './strings';

/** Stable problem codes → dictionary keys. Backend titles are NOT displayed. */
const CODE_TO_KEY: Record<string, keyof Dict> = {
  validation: 'errValidation',
  'not-found': 'errNotFound',
  conflict: 'errConflict',
  'authentication.failed': 'errAuth',
  'authentication.locked': 'errAuthLocked',
  'auth.reset-token-invalid': 'errResetToken',
  'auth.confirm-token-invalid': 'errConfirmTokenLink',
  'email-not-confirmed': 'errEmailNotConfirmed',
  forbidden: 'errForbidden',
  'dependency-unavailable': 'errDependency',
  'rate-limited': 'errRateLimited',
  'ai-budget-exceeded': 'aiBudgetBody',
  'ai-provider-unavailable': 'aiProviderDownBody',
  'ai-provider-timeout': 'aiProviderTimeoutBody',
  'ai-knowledge-empty': 'aiKnowledgeEmptyBody',
  'ai-ungrounded-answer': 'aiUngroundedBody',
  'ai-consent-required': 'copConsentRequired',
  timeout: 'errTimeout',
  unexpected: 'errUnexpected',
};

function statusKey(status: number): keyof Dict {
  if (status === 401) return 'errSessionExpired';
  if (status === 403) return 'errForbidden';
  if (status === 404) return 'errNotFound';
  if (status === 409) return 'errConflict';
  if (status === 422) return 'errValidation';
  if (status === 429) return 'errRateLimited';
  if (status >= 500) return 'errServer';
  return 'errUnknown';
}

export interface InterpretedError {
  /** Localized user-facing message — the ONLY text callers render prominently. */
  message: string;
  /** Diagnostic reference for support (correlation id), shown muted when present. */
  reference?: string;
  /** Affected server field names for validation failures (technical ids, not sentences). */
  fields: string[];
  /** True only for authored client-side Errors (dictionary strings); transport failures and
   *  API errors always resolve to `message`, never to raw exception text. */
  verbatim: boolean;
}

const TRANSPORT_PATTERN = /timeout|timed out|abort|failed to fetch|networkerror|load failed|net::/i;

export function interpretApiError(error: unknown, t: Dict): InterpretedError {
  if (error instanceof ApiError) {
    const problem: Problem = error.problem;
    const key = CODE_TO_KEY[problem.code] ?? statusKey(problem.status);
    const fields =
      problem.errors && typeof problem.errors === 'object'
        ? Object.keys(problem.errors).filter((f) => f !== '_')
        : [];
    return { message: t[key], reference: problem.correlationId, fields, verbatim: false };
  }
  if (error instanceof DOMException && error.name === 'TimeoutError') {
    return { message: t.errTimeout, fields: [], verbatim: false };
  }
  if (error instanceof TypeError) {
    // fetch rejects with TypeError on DNS failure / refused connection / offline / CORS block.
    return { message: t.errNetwork, fields: [], verbatim: false };
  }
  if (error instanceof Error && TRANSPORT_PATTERN.test(error.message)) {
    // Chromium/Safari/Firefox surface transport loss as plain Errors
    // ("Failed to fetch", "Load failed", "NetworkError …") — never user prose.
    return {
      message: /timeout|timed out/i.test(error.message) ? t.errTimeout : t.errNetwork,
      fields: [],
      verbatim: false,
    };
  }
  if (error instanceof Error && error.message) {
    // Authored client-side message (audit enforces dictionary strings here).
    return { message: error.message, fields: [], verbatim: true };
  }
  return { message: t.errUnknown, fields: [], verbatim: false };
}

/** Field names from a problem payload without rendering any backend prose. */
export function problemFields(problem: Problem | null | undefined): string[] {
  if (!problem?.errors || typeof problem.errors !== 'object') return [];
  return Object.keys(problem.errors).filter((f) => f !== '_');
}
