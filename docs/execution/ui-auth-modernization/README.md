# UI / Auth Modernization — execution record

This folder records what was **actually implemented and verified** in the
Morvariz modernization pass, with commands and evidence per item. It is not
a plan written ahead of the work: every `VERIFIED` row was reproduced in this
repository.

Start here:

| File | Purpose |
| --- | --- |
| [EXECUTION_PLAN.md](./EXECUTION_PLAN.md) | scope, waves, ownership used for this pass |
| [BUG_REGISTER.md](./BUG_REGISTER.md) | the real defects found, with IDs and status |
| [AUTH_SECURITY_AUDIT.md](./AUTH_SECURITY_AUDIT.md) | authentication/security facts verified in code |
| [TEST_MATRIX.md](./TEST_MATRIX.md) | every gate that was run, with the exact result |
| [IMPLEMENTATION_LOG.md](./IMPLEMENTATION_LOG.md) | what changed, in order |
| [FINAL_REPORT.md](./FINAL_REPORT.md) | status matrix, remaining gaps, how to re-verify |

## Ground rules used

- The existing application was kept: one frontend, one backend, one auth system.
- Nothing was committed, reset, stashed or cleaned. The working tree stays dirty
  and owned by the user.
- Every change was validated with `tsc`, `check:i18n`, `check:encoding`,
  `vite build`, and where possible a real browser session.

## Quick verification

```powershell
cd frontend
npm run verify        # encoding + i18n parity + typecheck
npm run build         # the same gates, then the production bundle

# backend
dotnet build src/DentalLab.Api -c Debug --nologo -v q

# run
npm run dev                                   # http://127.0.0.1:5173
dotnet run --project src/DentalLab.Api --urls http://127.0.0.1:5199
```
