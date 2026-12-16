# 12 — P1-8: vendor chunking, three.js claim, overview fan-out

## A. Vendor chunk split

### Defect

Every dependency lived in one entry chunk, so any application deploy
invalidated the React runtime in the browser cache — the most cacheable bytes in
the app were re-downloaded on every release.

### Change

`frontend/vite.config.ts` — one `manualChunks` rule for the React runtime:

```ts
manualChunks(id: string) {
  if (!id.includes('node_modules')) return undefined;
  if (/[\\/]node_modules[\\/](react|react-dom|react-router|scheduler)[\\/]/.test(id))
    return 'vendor-react';
  return undefined;
}
```

three.js is deliberately **not** pinned: it is only reached through the Studio's
dynamic import, so Vite already ships it as one lazy chunk.

### Measured delta (same source, only the rule toggled)

| Chunk | Without split | With split |
|---|---|---|
| `index` | 2,079.64 kB / 631.00 gzip | **1,817.41 kB / 547.16 gzip** |
| `vendor-react` | — | **262.33 kB / 83.50 gzip** |
| `ModelViewport` (three.js) | 692.89 kB / 176.66 gzip | 692.93 kB / 176.68 gzip |

Entry payload drops by 262.23 kB (83.84 kB gzip), and the React runtime is now
a stable, independently cached chunk across app deploys.

Command: `npx vite build` from `frontend/` (twice, rule off then on). The final
build reproduces the same hashes as `npm run verify`
(`vendor-react-DSWFm6zg.js`, `index-Bm7fPIi5.js`).

## B. "three.js is duplicated" claim — disproved

The audit suspected two copies of three.js. The build shows exactly **one**
three.js chunk (`ModelViewport`, 692.93 kB) plus the `3MFLoader` helper
(83.40 kB) that three's 3MF path imports. Both totals are unchanged by the
vendor split, and `npm ls three` resolves a single version. No dependency
change was made: forcing one chunk would have loaded three.js on every page
instead of only the Studio route.

## C. Overview 9-request fan-out

`OverviewCards.tsx` issues 9 parallel `pageSize=1` list reads for server-side
totals (4 case counts, 5 task counts). An aggregate endpoint was considered and
rejected on evidence.

Measurement against the isolated stack (`:5499`), warm, 3 runs, all 200:

```text
run 1: sequential=155ms per=[17,16,34,17,12,11,17,14,16] parallel=59ms
run 2: sequential=239ms per=[15,107,16,16,18,15,18,19,16] parallel=63ms
run 3: sequential=286ms per=[48,37,88,28,16,9,23,17,20] parallel=54ms
```

The browser already runs them in parallel: total wall time is ~54–63 ms. An
aggregate endpoint could save at most ~40 ms of scheduling overhead while adding
a new permission-sensitive surface whose counts must stay identical to the five
filtered links. Not justified; documented instead.

## Status

* Vendor split: **FIXED**, measured before/after.
* three.js duplication: **DISPROVED** (single 692.93 kB lazy chunk).
* Overview fan-out: **VERIFIED ACCEPTABLE** (≤63 ms parallel).
* Residual: the `index` chunk is still 1,817 kB. Route-level code splitting is
  the real lever, but it is a structural change outside this mission's defect
  list and was not attempted.
