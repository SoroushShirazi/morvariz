// Error localization matrix (unit level): the SAME stable problem code must
// produce a DIFFERENT, fully translated message for each of the four product
// languages. The UI resolves copy from the dictionary by code — never from the
// backend's English diagnostic. This is the fast, exhaustive counterpart to
// the HTTP and browser matrices.

import { describe, expect, it } from 'vitest';
import { ApiError } from '../api/client';
import { interpretApiError } from './errors';
import { strings, type Lang } from './strings';

const LANGS: Lang[] = ['fa', 'en', 'ar', 'de', 'ru'];

const CODE_TO_KEY = {
  validation: 'errValidation',
  'not-found': 'errNotFound',
  conflict: 'errConflict',
  'authentication.failed': 'errAuth',
  'authentication.locked': 'errAuthLocked',
  'auth.reset-token-invalid': 'errResetToken',
  'auth.confirm-token-invalid': 'errConfirmTokenLink',
  forbidden: 'errForbidden',
  'dependency-unavailable': 'errDependency',
  'rate-limited': 'errRateLimited',
  unexpected: 'errUnexpected',
  timeout: 'errTimeout',
} as const;

const CODES = Object.keys(CODE_TO_KEY) as (keyof typeof CODE_TO_KEY)[];

describe('problem-code messages are localized per selected language', () => {
  for (const code of CODES) {
    it(`${code} has five distinct translations and never leaks the code`, () => {
      const messages = LANGS.map((lang) => {
        const problem = {
          code,
          title: 'backend title must never be rendered',
          status: 400,
          detail: 'backend english detail must never be rendered',
          locale: lang,
          correlationId: 'abc',
        };
        const interpreted = interpretApiError(new ApiError(problem), strings[lang]);
        expect(interpreted.verbatim, `${code}/${lang} must use dictionary copy`).toBe(false);
        expect(interpreted.message).toBe(strings[lang][CODE_TO_KEY[code]]);
        expect(interpreted.message).not.toBe(code);
        expect(interpreted.message).not.toContain('backend');
        expect(interpreted.reference).toBe('abc');
        return interpreted.message;
      });

      expect(new Set(messages).size, `translations for ${code}: ${messages.join(' | ')}`).toBe(5);
      for (const lang of ['fa', 'ar', 'de', 'ru'] as const) {
        expect(messages[LANGS.indexOf(lang)], `${code}/${lang} must not fall back to English`)
          .not.toBe(messages[LANGS.indexOf('en')]);
      }
    });
  }

  it('validation carries field ids but no backend prose', () => {
    const problem = {
      code: 'validation',
      title: 'Validation failed.',
      status: 422,
      detail: 'email: not an email',
      errors: { email: ['invalid'], password: ['too short'] },
    };
    const result = interpretApiError(new ApiError(problem), strings.fa);
    expect(result.message).toBe(strings.fa.errValidation);
    expect(result.fields).toEqual(['email', 'password']);
  });

  it('unknown code falls back by HTTP status in the selected language', () => {
    const result = interpretApiError(
      new ApiError({ code: 'made-up', title: 'x', status: 422 }),
      strings.de,
    );
    expect(result.message).toBe(strings.de.errValidation);

    const server = interpretApiError(
      new ApiError({ code: 'made-up', title: 'x', status: 500 }),
      strings.ar,
    );
    expect(server.message).toBe(strings.ar.errServer);
  });
});

describe('transport and authored failures stay localized', () => {
  it('network failures are localized in all four languages', () => {
    for (const lang of LANGS) {
      const result = interpretApiError(new TypeError('Failed to fetch'), strings[lang]);
      expect(result.message).toBe(strings[lang].errNetwork);
      expect(result.verbatim).toBe(false);
    }
  });

  it('timeouts are localized and never raw', () => {
    for (const lang of LANGS) {
      const result = interpretApiError(new DOMException('timed out', 'TimeoutError'), strings[lang]);
      expect(result.message).toBe(strings[lang].errTimeout);
    }
  });

  it('authored client-side messages remain verbatim (dictionary-backed)', () => {
    const authored = new Error(strings.fa.errConfirmToken);
    const result = interpretApiError(authored, strings.fa);
    expect(result.verbatim).toBe(true);
    expect(result.message).toBe(strings.fa.errConfirmToken);
  });
});
