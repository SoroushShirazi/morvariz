# Batch80 — Baseline & Reality Audit (Phase 0)

## Starting state

HEAD `bacb410` (detached), 238 dirty entries. Only foreign `:5173`
(PID 17168, calm-wolf) occupied. `docs/product/batch-79/` exists
(17 files). No Batch80 code yet.

## Reality audit method

Two read-only subagent audits (backend endpoints + frontend workflow
integration) plus direct source verification. Findings:

## Backend (strong, verified)

- Measurements (`StudioEndpoints.cs`): `design.read` list / `design.upload`
  mutate; blind-404 case + asset-must-belong-to-case; finite + ±1e6
  coordinates; label trim/80; server-recomputed Euclidean distance;
  degenerate rejected; history + audit events; suspended writes blocked,
  reads preserved. Covered at service level (`M10StudioTests`).
  **Gap: no HTTP-level auth matrix for these routes.**
- Files (`AssetEndpoints.cs` + `DigitalAssetService` + `LocalFileStore`):
  allowlist + content sniffing (STL/OBJ/PLY/GLB + images/pdf/zip/txt),
  200MB cap, opaque storage keys, traversal-proof resolve, sanitized
  filenames, version chains with guards + no auto-attach, soft delete,
  blind-404s, portal clinic scoping. **Covered extensively.**
- No Batch80 migration expected (no new domain planned unless review
  comments require it — decision below).

## Frontend gaps confirmed (Batch80 work)

1. Studio has no `orgId` (no `useParams`) → **no back-navigation** to
   case/assets anywhere; case context bar has no return link.
2. Deep link with unknown `assetId` is **silently ignored** (empty state,
   no error).
3. Assets page links to Studio only from the detail drawer; list/grid
   rows have none; bare `/studio` (no context) when `caseIds` empty.
4. JobPack files list links non-parsable assets to Studio (ignored
   silently there).
5. No version-compare deep link (`?compareId=` unsupported) — split
   compare requires manual slot picking.
6. Local models are session-only with no notice (annotations persist,
   models don't — silent partial loss on reload).
7. Layer name `Default` hardcoded in English.
8. Review comments: no asset/version-scoped review thread exists
   (case notes + task comments exist separately — decision needed).

## Batch79 reconciliation (3D-01..40 vs source)

All 40 verified present in `Studio.tsx`/`ModelViewport.tsx`/
`alignment.ts`/`meshAnalysis.ts` as documented in batch-79 docs, except:
- 3D-18/20 blocked (no contour code — confirmed absent, correctly).
- 3D-37 arrows cut (lines only — confirmed).
- 3D-35 is a disclosed vertex-sampled approximation (confirmed labeled).
- Viewport `webglAvailable()` per-render probe + missing
  `forceContextLoss()` caused context exhaustion — **fixed in Batch79
  close-out** (cached probe + forced release on unmount).
- Distance labels carried chain `i/N` suffixes (pre-existing worktree
  breakage) — **fixed** (suffix only when pairs > 1).
