# Home Dashboard Restoration (Batch108)

## The reported symptom
Screenshot in the Batch107 prompt: full-page `A required service is temporarily unavailable. Try again shortly.` (`errDependency` ← problem code `dependency-unavailable`).

## Investigation
- The code is produced in exactly two situations: (a) the vite `/api` proxy has no upstream (returns 503 problem+json with this code — `frontend/vite.config.ts`), or (b) the backend explicitly reports it.
- `Home.tsx` shows the FULL-page error only when a core `all[]` query fails before data lands (`failed && !ready`); metric queries degrade inline otherwise (em-dash placeholders + per-section retry). Navigation and all other routes stay usable — verified: nav shell renders independently of dashboard data.
- The screenshot was taken against `:5173` (foreign worktree dev server) whose API upstream was down → every dashboard query 503'd → full ErrorBox. **Environment artifact, not a product bug.**

## Verification on Demo
- Dashboard specs on the live Demo stack: **28/28 passed** (`dashboard.spec.ts` + panels + blocked), including restricted-technician view and QC sections.
- Demo evidence `demo-en-dashboard.png`: real counts (2 members, 0 pending invites, 3 clinics, 6 catalog, 1 branch, 72 events) — zero hardcoding; each card links to its module.
- Retry works (`refreshAll` re-fires all queries). No fix to product code required; no message was hidden.
