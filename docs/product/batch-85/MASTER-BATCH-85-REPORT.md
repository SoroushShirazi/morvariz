# MASTER-BATCH-85-REPORT — Dental Intelligence & Knowledge Platform 6.0

## A. Execution Baseline

- Start HEAD `bacb410` (detached) / end HEAD `bacb410` (detached). No
  commits, pushes, resets, cleans, restores, or checkouts.
- Git status: 277 → 288 dirty entries (Batch85 additions: 6 domain
  files, 4 services, ports, 6 EF configs/stores, DI, M78, endpoints,
  DTOs/validators, Program, Knowledge.tsx, App/layout/strings,
  Inventory/Equipment contextual panels, 19 docs, 3 test files,
  2 scoped test-only edits in older specs). Zero user-work deletions.
- Processes: foreign `:5173` (17168, calm-wolf) verified by command
  line, never touched. Own servers reaped at end (`:5199` 20288,
  `:5190` 19056, `:5299` 3052, `:5290` 6760 — all command-line
  verified proud-wolf). Final state: only `:5173` listens.
- Databases: Dev read-only always; Test auto-migrated (incl. M78);
  Test_E2E via approved `setup-e2e-db.ps1` (required once for M78).
  No Dev/Prod contact. Synthetic data only.
- Active duration ~5h of executed verification + implementation.

## B. Knowledge Domain Audit

Source-verified: **no knowledge domain existed** (class/filename grep
for Document/Article/Wiki/Manual/Help/Faq/Knowledge/Training/
Procedure/Guidance/Handbook/Library: zero hits). Reused instead:
`DigitalAsset` file store (hash/version/soft-delete), equipment
registry, Batch84 inventory identity, catalog master, copilot
deterministic-assistant precedent, `perm:` policies, audit,
suspend-guard, RowVersion, blind-404s. Map: Manufacturer →
KnowledgeProduct (→ inventory) → TechDocument → Revision (→ asset
or URL-ref) → Steps → Links (inventory/equipment/catalog/
procedure-doc). No duplicate entities, no second search/storage.

## C. Manufacturer / Product Directory

Org-curated verbatim identity records; UX org+name / org+mfg+name;
`InternalItemId` preserves external↔internal mapping without merging.
`knowledge.manage` writes, `knowledge.read` reads. No invented
manufacturers (no seeds/imports), no supplier conflation.

## D. Document Lifecycle & Provenance

Status Draft → InReview → Approved → Released → Superseded/Archived;
revisions append-only (`rN`, supersedes chain, reason); upload ≠
verification (starts `Unverified`); `knowledge.verify` decides once;
approve/release (`knowledge.approve`) require a verified current
revision; new revisions reopen frozen docs to Draft; steps editable
only in Draft/InReview; links existence-validated same-org.
Provenance per revision (source type, URL, retrieval time, language,
license). URLs reference-only, never fetched — no scraping, no
redistribution. Restricted docs blind-404 for read-only members.

## E. Procedures / Materials / Equipment / Search / Context

Procedures are typed docs with per-revision steps under the same
lifecycle (no parallel engine; no acknowledgment/HR tracking —
deferred honestly). Materials/equipment connect via links rendered
by `LinkedDocs` (Released+Verified first, gap notes, source refs).
Search is server-side bounded deterministic permission-aware
(25/25/50 caps; tenant-scoped; metadata only). Advisor is
deterministic (search + context, every statement cited, gaps stated).

## F. Security

4 new `knowledge.*` perms; dynamic `perm:` policies; Administrator
seeded; dentist ceiling untouched; portal boundary untouched; member
defaults unchanged. Matrix: anon 401; cross-org blind 404 (makers,
products, docs, revisions, verify, links); forged targets 404;
suspended writes blocked; Restricted invisible to readers; downloads
only via existing asset endpoints. 15 service facts + 2 HTTP facts.

## G. Tests

- `dotnet test IntegrationTests` → **467/467** (452 + 15), 0 failed.
- Units 77/77, Arch 8/8, geometry 27/27 (Batch84 scope, intact),
  `tsc` clean, `vite build` success.
- Mocked full → **72/72** (70 + 2 batch85, telemetry green).
- Real `:5299/:5290`: knowledge 2/2 (directory → lifecycle →
  search → inventory context; equipment manual context),
  inventory + equipment 7/7.
- Scoped test-only edits (no product change): equipment75 +
  equipment real `getByText('Documents')` exact-scoping (new
  `Knowledge documents` panel collides by substring).
- Blocked: full 47-spec gate, devices, parallel-race proof,
  vendor/DICOM doubles (correctly not faked), FA/AR/DE review.

## H. Database

One migration `M78_KnowledgePlatform`: 6 tables (`knowledge`
schema) + 14 indexes; no FKs (ADR-0008); no data changes; snapshot
consistent (generated, unedited). Test + Test_E2E verified;
Dev/Prod untouched.

## I. Remaining Work

- P0: none. P1: none blocking (all acceptance items evidenced).
- P2: cursor pagination past caps; step-set concurrency; calibration
  SOP; portal progress projection (Batch84 carry).
- P3: training acknowledgment (human decision); FA/AR/DE review;
  device pass; QR design; vendor contact log.
- External: vendor SDKs/licenses/hardware; ISO schema access.

## J. Readiness Assessment

**Internal-review candidate** (held). The knowledge layer is real,
additive, and tested end-to-end (directory → document → revision →
verify → approve → release → contextual use), and honest about its
boundaries. Not pilot: device coverage, linguistic review, and
human/operational sign-offs remain. No clinical, regulatory, or
interoperability conformity is claimed anywhere.

## K. Next 15 Prioritized Engineering Actions

1. Cursor pagination for knowledge lists (value: large-org safety;
   modules: TechDocService/stores; verify: isolated-stack timing).
2. Physical-device pass (Knowledge Center, LinkedDocs panels).
3. FA/AR/DE review of ~70 new keys.
4. Human decision: training acknowledgment records (verify: decision
   record, then model + tests).
5. Human decision: CAPA workflow (Batch84 carry).
6. Human decision: calibration SOP + enforcement.
7. Vendor contact log (exocad/3Shape/scanners) — external.
8. QR label design (privacy-reviewed payload + hardware) — external.
9. Parallel-race tests (docs/steps/links).
10. Step-set optimistic concurrency (RowVersion or etag).
11. Restricted-reader role refinement (R3).
12. Newer-version badge on linked docs (data exists).
13. R-shell stall repro (pre-existing, shell-owned).
14. Large-model Studio + tooth measurement timing (Batch84 carry).
15. Pilot-readiness checklist with human sign-offs (environment, ops,
    training, clinical-oversight statement).
