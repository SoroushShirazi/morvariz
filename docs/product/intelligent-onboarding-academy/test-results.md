# Test Results (MP05)

Isolated Test stack (`:5199/:5190`); `frontend/` workdir.
- `npx tsc --noEmit` — clean.
- `npx vitest run src/components/academyLearn.test.ts` — **10/10** (registry integrity, check answers, progress lifecycle, stale flags, dismiss/reset, tour start/goto/end, visit journal incl. unknown-path rejection).
- Mocked `e2e-mock/mp05.spec.ts` — **6/6**: journey discover + lesson + check (wrong→retry→correct) + persist/resume reload; tour validates 3 real routes stepwise with panel surviving navigation; visit exercise disabled until shell-journaled visit then completes; first-run hint shows/starts/dismiss-persists; FA RTL mobile renders; module LearnLink → journey + palette academy command.
- Existing suites green: `e2e-mock/batch91.spec.ts` 2/2 (workforce untouched), real `e2e/academy.spec.ts` 2/2 (ran with `E2E_API_URL=http://127.0.0.1:5199/api/v1`).
- Not run: backend suites (shared-DB risk; no backend changes).
