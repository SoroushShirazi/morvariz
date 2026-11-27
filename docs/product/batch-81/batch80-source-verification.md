# Batch81 — Batch80 Source Verification (independent)

Re-checked every Batch80 completion-matrix claim against source and
re-executed where the environment allows. Verdict scale: Verified /
Verified with limitations / Partially implemented / UI-only /
Backend-only / Failed / Blocked / Not implemented.

| Batch80 claim | Verdict | Source | Batch81 evidence |
|---|---|---|---|
| DS-WF-01 Assets → Studio links | Verified | `Assets.tsx:452,567,654` per-row + grid-card + detail links; `isParsableModel` gate | mocked href + click-through 1/1; real grid→studio v1/v2 loaded |
| DS-WF-02 Import → review coherence | Verified | `Studio.tsx` queue + preflight + review panel; `formats.ts` sniff | mocked 2-file + junk; real junk + truncated GLB rejections |
| DS-WF-03 Case360 → Studio + back nav | Verified | `JobPack.tsx` guarded links; `Studio.tsx` context bar `backToCase` | mocked unknown-asset error + back href; real back-nav URL+content |
| DS-WF-04 Version comparison `compareId` | Verified | `Studio.tsx` split-view compare slots; Kabsch in `alignment.ts` | mocked slot values; real v1/v2 superseded split |
| DS-WF-05 Review package manifest | Verified with limitations | client-side manifest builder + org/case context | mocked JSON download; no server PDF (documented, not claimed) |
| P0-auth measurement matrix | Verified | `StudioEndpoints.cs` + `ProductionService`/`StudioService` guards | `StudioEndpointsTests` 3/3 + Batch81 foreign-GET 404 addition |
| P1-nav back navigation | Verified | context bar links with `orgId` route param | mocked + real navigations |
| P1-guard non-parsable guard | Verified | `isParsableModel` in Assets + JobPack `notAModel` | mocked + code path |
| P1-notice local-only notice | Verified | banner + panel copy (corrective action included) | mocked file-upload session test |
| P2-notes review panel | Verified | `CaseNoteService` reuse; Message/Decision + replyTo + append-only | mocked post+reply; real post+reload |
| P2-export manifest context | Verified | manifest carries orgId/caseId/caseNumber | mocked download assertion |
| P2-i18n layer key | Verified | `t.defaultLayer` ×4 | source + RTL test locale load |
| 15 required docs | Verified | `docs/product/batch-80/` 15 files present | listed in baseline audit |

No Failed claims. No Blocked claims except the pre-existing
contour/profile blocker (correctly absent, documented in
`known-limitations.md`). No invented policies found in Batch80 deltas.
One Batch81 correction to a Batch80-adjacent area: grid-card nested
`<Link>` inside `<button>` (B81-04, fixed sibling layout).
