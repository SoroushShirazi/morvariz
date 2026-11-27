# Feature Claim Registry — Morvariz public site

Source-of-truth order: implementation + tests > domain/authz rules > accepted requirements > fresh evidence > old docs > marketing copy. Last re-verified: 2026-10-24 (tree HEAD 3854028 + local changes noted).

Statuses: `VERIFIED_LIVE` | `PARTIAL` | `LOCAL_ONLY` | `PLANNED` | `BLOCKED` | `NOT_SUPPORTED`.

## Identity, access, tenancy

| ID | Claim (public wording) | Evidence | Status | May say publicly |
|---|---|---|---|---|
| C-AUTH-01 | Sign up, email confirmation, sign in/out, password reset work | `AuthEndpoints.cs`, auth.spec.ts E2E | VERIFIED_LIVE | Yes |
| C-AUTH-02 | Roles/permissions enforced server-side; tenant isolation; blind 404 cross-org | Permission policies, clinic isolation + case assignment negative tests, files tenant isolation (files.spec, studio.spec) | VERIFIED_LIVE | Yes, without naming mechanisms as guarantees |
| C-AUTH-03 | Rate limiting on auth paths | `RequireRateLimiting` in code (audited, not load-tested) | PARTIAL | May mention "abuse protection on login" only; no numbers |
| C-PORTAL-01 | Dedicated dentist portal | G06 design doc exists, no implementation | PLANNED | Only as "planned", never as available |

## Cases, workflow, files, 3D

| ID | Claim | Evidence | Status | May say publicly |
|---|---|---|---|---|
| C-CASE-01 | Intake wizard with validation naming exactly what is missing | cases.spec.ts (16/16 incl. validation errors) | VERIFIED_LIVE | Yes |
| C-CASE-02 | Case history/timeline, revisions preserve prior snapshots | CaseDetail timeline, revision tests, preflight.spec | VERIFIED_LIVE | Yes |
| C-FILE-01 | STL/OBJ attach to a case, validated server-side, downloaded authorized, versioned | files.spec.ts, M07AssetTests, LocalFileStore sniff tests | VERIFIED_LIVE | Yes |
| C-FILE-02 | PLY attaches to a case, validated, viewable | FileStorageOptions allowlist + SniffPly + M10StudioTests PLY test; PLYLoader parse in Studio | VERIFIED_LIVE | Yes (NEW 2026-10-24; was LOCAL_ONLY) |
| C-FILE-03 | PLY vertex colors render where present | Studio vertexColors branch + browser proof (RGB triangle, 2026-10-24) | VERIFIED_LIVE | Yes, as viewer capability |
| C-GLB-01 | GLB/glTF support, CAD/CAM connectors, full CAD, tooth segmentation, occlusion analysis | No loader / no algorithm / no tests | NOT_SUPPORTED | Never imply; FAQ explicitly denies |
| C-STU-01 | Studio loads the selected case's real asset; empty state otherwise; no cross-case leak; measurements persist per case+asset, server-recomputed | studio.spec.ts (both viewports), M10StudioTests | VERIFIED_LIVE | Yes |
| C-STU-02 | Sample geometry is illustrative, never patient data | `sampleNote` + credit + isolated loader paths; landing.spec asserts disclaimer | VERIFIED_LIVE | Yes (mandatory label) |
| C-STU-03 | Units: model units until operator asserts millimetres | Studio scale radio + unitNote; server recomputes distance | VERIFIED_LIVE | Yes, with the stated limit |

## Production, quality, inventory, finance, shipping, approvals

| ID | Claim | Evidence | Status | May say publicly |
|---|---|---|---|---|
| C-PROD-01 | Task lifecycle, dependencies, skill guards, QC pass/fail + rework with reason/history | production.spec.ts, TaskDependencyTests, TaskSkillGuardTests | VERIFIED_LIVE | Yes |
| C-INV-01 | Stock ledger, reservations, procurement receipt matching | specs + service tests per TEST_EVIDENCE | VERIFIED_LIVE | Yes |
| C-FIN-01 | Cash forecast from live receivables with drill-down; limits note (no outflows) | finance forecast endpoint + UI limits copy | VERIFIED_LIVE | Yes, with limits note |
| C-SHIP-01 | Manual tracking + POD | Shipments UI + tests | VERIFIED_LIVE | Yes as manual only |
| C-SHIP-02 | Live carrier integration/tracking | No provider, no tests | NOT_SUPPORTED | Never imply |
| C-APR-01 | Design approvals bind exact versions; revision requests; pinned approval | design.spec.ts, approval tests | VERIFIED_LIVE | Yes |
| C-NOTIF-01 | Email/SMS delivery | Logging/manual sender only | NOT_SUPPORTED | Never claim sending |

## AI, analytics, SaaS, compliance

| ID | Claim | Evidence | Status | May say publicly |
|---|---|---|---|---|
| C-AI-01 | Rule-based preflight findings | detector tests + UI | VERIFIED_LIVE | Yes, explicitly "rule-based, not a language model" |
| C-AI-02 | Copilot / document intelligence / predictions | No provider, no implementation | NOT_SUPPORTED (G16/G17 BLOCKED) | Concept labels only |
| C-ANL-01 | Forecasts/KPIs beyond live receivables | Not implemented | NOT_SUPPORTED | Never show |
| C-SaaS-01 | Public plans/pricing/trials | No definitions exist; Pricing.tsx is internal | NOT_SUPPORTED | Never show prices; CTA = register |
| C-SEC-01 | AuthN/Z, tenant isolation, private file storage, audit events | Tests listed above | VERIFIED_LIVE | Yes, specific controls only |
| C-SEC-02 | Certifications (ISO/SOC/HIPAA/GDPR/bank-grade), pentest, SLA, guarantees | No evidence | NOT_SUPPORTED | Forbidden to claim |

## Phrases banned from public copy

"AI-powered", "seamless", "all-in-one", "revolutionary", "next-generation" (without immediate concrete meaning), any percentage/ROI, "zero lost cases", "99.9% uptime", "bank-/military-grade", "real-time" (for non-realtime flows), "automatic" (for manual steps), "store"/"portal" for dentists, "CAD", "segmentation", "occlusion", "certified", "guaranteed".
