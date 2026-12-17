# Feature 03 — Smart Prescription Builder

**Status:** `COMPLETE` (acceptance gate passed 2026-12-18)
**Module:** 03 of 20 — Smart Prescription Builder
**Migration:** `20261217213124_M141_SmartPrescriptionBuilder`
**Schema:** `prescription`
**Routes:** staff `/api/v1/orgs/{orgId}/prescriptions/*` and clinic `/api/v1/portal/prescriptions/*`

## 1. Discovery summary

Module 02 was accepted at `88e90b66` with Module 01 accepted at `dd6ccd39`.
Discovery for Module 03 identified these existing reusable capabilities:

- **Authorization:** `MembershipContext` (fresh membership + tenant checks),
  `cases.read`, `cases.update`, `portal.read`, `portal.orders.create`, and
  existing `catalog.manage` for template and lookup administration (owner
  bypass; no new permission scopes were added, so the 148-scope catalog stays
  stable).
- **Case creation/revision:** `CaseService.CreateAsync`, `SubmitAsync`,
  `ReviseAsync`, `CorrectSubmittedIntakeAsync` and the existing case line
  validators (`CaseLineInput` already requires canonical FDI tooth, shade and
  catalog item).
- **Tooth identity:** `DentalLab.Domain.Cases.ToothNumbering` (52 positions,
  FDI canonical + Universal/Palmer derivations) and the frontend
  `ToothSelection` `fdi.ts` mirror / `ToothArchMap` / `ToothButton`.
- **Products/materials:** `ICatalogStore`, `IInventoryItemStore` via existing
  Catalog/Inventory data; no duplicate product or material records.
- **Files:** hardened `DigitalAssetService` + `IFileStore` (allowlist, magic-byte
  sniffing, org ownership, unlinked staging, safe download); `CaseAssetLink`
  for linking uploaded prescription files to the real case.
- **Notifications/audit:** `NotificationService` idempotent creates,
  `PortalUpdates`, `IAuditWriter` same-unit-of-work outbox.
- **UI foundations:** `ui.tsx`, `useApi`, `useLang` + `strings.ts` satellites,
  `PortalShell`, staff `AppShell` navigation, `CaseDetail`.

**Real gaps addressed:** no declarative prescription template/schema storage;
no immutable published template versions or compare; no clinic template
discovery/drafts/resume; no server-side schema/value validation or conditional
logic; no prescription-specific staged upload/link flow; no real-case creation
from prescriptions; no snapshot history or controlled lab revision request /
clinic amendment rework; no admin builder or mobile-first clinic fill UI;
no dedicated localization/accessibility/security tests.

## 2. Domain model and database

All tables live in schema `prescription`; FKs stay inside the schema and
cross-domain references (OrgId, ClinicId, CaseId, TemplateId, AssetId,
MembershipId) are validated in services (ADR-0008). Fail-closed tenant query
filters were added in `OperationsDbContext` for every new row type.

| Table | Purpose / key constraints |
|---|---|
| `prescription.Templates` | Org-scoped template header (`Code` unique per org, status Draft/Published/Archived, current published version id, draft version id, category, default/supported languages) |
| `prescription.TemplateVersions` | Immutable schema snapshots per version (`VersionNumber` unique per template, `SchemaJson`, `SchemaHash`, status Draft/Published/Archived/Historical, one Published per template via filtered unique index, notes, published actor/time) |
| `prescription.LookupOptions` | Org-configurable shade systems/values (`Kind`, `Code`, `Name`, `ParentCode`, sort, active; unique kind/code per org) |
| `prescription.Drafts` | Clinic/creator-owned drafts (`TemplateVersionId`, values JSON, status Draft/Submitted/Discarded, stale detection, row version, idempotency key unique per creator/clinic) |
| `prescription.Submissions` | Immutable submitted snapshot (`CaseId`, template/version snapshot, revision number unique per case, parent submission for amendments, values JSON + display values, patient/priority/due, idempotency key unique) |
| `prescription.SubmissionValues` | Normalized per-field stored values for audit/query history |
| `prescription.SubmissionAttachments` | Links submission fields to existing `DigitalAsset` + snapshot metadata (asset bytes not duplicated) |
| `prescription.AmendmentRequests` | Lab-initiated revision request with reason, actor, status Open/Resolved/Cancelled; one Open per submission via filtered unique index |

## 3. Declarative template schema and validation engine

- **Data only:** `PrescriptionTemplateSchema` holds metadata/translations,
  ordered sections and fields, rules. No JavaScript/eval/SQL/regex execution.
- **Field types (19):** text, textarea, integer, decimal, number, date,
  datetime, boolean, select, multiselect, radio, checkboxGroup, email, phone,
  toothSelector, materialSelector, shadeSelector, catalogItem, attachment.
- **Closed condition AST:** `equals`, `notEquals`, `in`, `notIn`, `exists`,
  `notExists`, `greaterThan`, `lessThan`, combined with `and`/`or` groups.
  Visibility and requiredWhen conditions share the same evaluator; cycles are
  rejected. Hidden field values are handled as server-side effective values and
  dropped from normalized output.
- **Bindings:** mandatory publish bindings `patientRef`, `catalogItem`, `tooth`,
  `shade`; optional `shadeSystem`, `material`, `quantity`, `priority`,
  `dueDate`, `notes`, `implantSystem`, `implantComponentRef`. Binding/type
  compatibility is enforced. Each selected FDI tooth becomes one real
  `CaseLineInput` using the product, shade, optional material, quantity,
  implant data and notes.
- **Strict publication validation:** required sections/fields, key format and
  uniqueness, supported-language translations, static option rules, priority
  Normal/Rush options, shade-system reference integrity, attachment allowlist
  and limits, rule shape (non-empty, no required/forbidden contradiction),
  limits, and lookup existence (catalog/material/shade/teeth) against a live
  snapshot. Draft validation is non-strict; publish uses strict rules.
- **Structured results:** backend outcome carries field-key/path/code/message
  validation issues; API maps them to HTTP 422 problem-details `errors` map.
- **Version diff:** added/removed fields/sections/rules, changed fields
  (including labels/type/required/validation changes) and compatibility notes
  (`historical_values_unmapped`, `type_changed`, etc.); historical submissions
  are never migrated.
- **Snapshots:** every submission stores the exact template version and schema
  snapshot. Display labels and field definitions always resolve from that
  snapshot, not the current published template version.

## 4. API surface

Staff (staff membership, org match):
- `GET/POST /api/v1/orgs/{orgId}/prescriptions/templates`
- `GET /templates/{templateId}`, `PUT /templates/{templateId}/draft`
- `POST /templates/{templateId}/validate`, `/preview`, `/publish`, `/archive`, `/duplicate`
- `GET /templates/{templateId}/versions`, `/versions/{versionId}`, `/compare?from=&to=`
- `GET /lookups`, `POST /lookups/options`, `PUT /lookups/options/{optionId}`
- `GET /cases/{caseId}/prescriptions`, `GET /submissions/{submissionId}` (snapshot)
- `POST /submissions/{submissionId}/amendment-requests`

Clinic portal (server-forced portal clinic scope; `portal.read` /
`portal.orders.create`):
- `GET /api/v1/portal/prescriptions/templates`, `/templates/{templateId}`
- `GET /lookups`
- `GET/POST/PUT /drafts`, `GET/POST /drafts/{draftId}` flow:
  `GET /drafts`, `POST /drafts`, `GET /drafts/{draftId}`,
  `PUT /drafts/{draftId}`, `POST /drafts/{draftId}/validate`,
  `POST /drafts/{draftId}/discard`, `POST /drafts/{draftId}/submit`
- `POST /uploads`, `GET /uploads/{assetId}/content`
- `GET /submissions`, `GET /submissions/{submissionId}`
- `POST /amendments/{amendmentId}/submit`

Submission creates a real case through `CaseService.CreateAsync` + `SubmitAsync`
inside the transaction; nothing is persisted on failed validation. Drafts and
uploads are author-/org-/clinic-scoped with blind 404 on cross-clinic/cross-user
access. Submit replay with the same idempotency key returns the same submission
and case.

Amendments are controlled: lab requests an amendment on the current
submission (one open request), clinic edits against the **original template
version snapshot** using prior case assets or new staged uploads, and
`CaseService.AmendPrescriptionIntakeAsync` updates case lines/header in a
transaction, creates a new immutable revision (parent linked, prior snapshot
preserved), returns an Accepted case to Submitted and restricts conflicting
quality releases pending re-approval, records case event/audit/history and
notifies the lab.

## 5. Frontend and mobile UX

- **Staff directory** `/org/:orgId/prescriptions`: search/filter, status/version
  summary, create template, duplicate, archive confirmation, paginated list,
  and an org-configurable shade lookup manager (add/edit/activate shade systems
  and shade values).
- **Admin builder** `/org/:orgId/prescriptions/:templateId`: metadata and
  translations across supported languages, section/field ordering, field
  library + quick-add core fields, per-field inspector (type, label/help/
  placeholder per language, binding, static options, validation limits,
  shade-system link, attachment allowlist/limits, safe condition editors for
  visibility/requiredWhen), cross-field rule editor, live interactive preview
  (desktop/mobile width toggle) with server preview run, strict validation
  report, draft save, publish with notes, immutable version history, historical
  version viewer and version compare. Published history is never edited in
  place; editing a published template creates the next draft version.
- **Clinic directory** `/portal/prescriptions`: published template cards,
  drafts list with resume/discard, submitted prescriptions list with case
  status/revision/version/open-amendment indicators.
- **Guided clinic fill** `/portal/prescriptions/fill/:draftId`: section-by-step
  progression + review step, mobile-first step navigation, dynamic renderer
  reusing the safe condition rules, FDI/Universal/Palmer tooth display over
  canonical FDI storage (enhanced existing `ToothArchMap`/`ToothButton`), cascading
  shade selector, product/material selectors from live lookups, conditional
  fields, attachment upload/download via the hardened asset pipeline, draft
  save/resume, explicit validate, server 422 structured field errors with
  jump-to-field, review checklist (missing fields + active rules), idempotent
  submit creating a real case with success banner/case link.
- **Clinic submission detail** `/portal/prescriptions/submissions/:submissionId`:
  immutable snapshot rendering, version/historical note, attachments download,
  amendment history, open amendment banner and amend entry.
- **Clinic amendment** `/portal/prescriptions/submissions/:submissionId/amend`:
  original request reason banner, prefilled original values, historical schema
  rendering, uploads, review, submit amendment, idempotent replay.
- **Staff Case 360 panel:** `CasePrescriptionsPanel` (`#case-prescriptions`)
  shows immutable submission snapshots/attachments and allows requesting a
  controlled revision; added to `CaseDetail` anchor nav.
- **Navigation/notifications/audit:** staff Prescriptions nav entry gated by
  `catalog.manage`; portal nav + mobile tab bar entry; notification copy and
  `PortalUpdates` labels for `prescription-submitted`,
  `prescription-amendment-requested`, `prescription-amendment-submitted`.
- **Localization:** new `prescriptionBuilderStrings.ts` satellite for
  fa/ar/en/de/ru merged into `strings.ts`; all new UI copy, tooth statuses,
  upload/validation guidance, notifications and lookup labels are localized;
  fa/ar render RTL using logical CSS properties; en/de/ru LTR.
- **Accessibility/mobile:** semantic labels/fieldsets/alerts/status regions,
  44px touch targets, no horizontal overflow (tooth chart contained in an
  LTR scroll container), axe-clean and RTL-aware across five locales at
  1440x900 and 390x844.

## 6. Security and isolation

- Template/lookup administration requires `catalog.manage`; read-only clinic
  roles can view templates but cannot upload/create/submit drafts.
- Clinic drafts are private to creator membership within the same clinic;
  other clinic members/other clinics get blind 404. Staff cannot mutate drafts.
- Template IDs are always org-scoped in stores and services; cross-tenant
  templates/submissions/files return 404 or 403 at the route group.
- Uploaded prescription files are staged unlinked, validated for ownership/org/
  link state on use, limited by field config (formats/size/count/duplicates),
  then linked to the real case; already-linked assets cannot be reused by new
  drafts. Downloaded files require owner/clinic/staff authorization.
- Draft template version is rechecked against the active published version on
  update/submit; stale drafts return 409. Published versions are immutable;
  historical snapshots cannot be rewritten.
- Hidden fields are dropped server-side before conditional validation; unknown
  field keys/injected client payload fields are rejected; forged schema
  operators/keys/types/conditions return 422; no user code executes.
- Idempotency keys protect draft create, submit and amendment submit; filtered
  unique indexes prevent duplicate open amendment requests.
- Every lifecycle action writes localized audit events without patient
  reference or prescription values in audit payloads.

## 7. Boundaries and limitations

- Schema diff summarizes compatibility; it does not auto-migrate historical
  documents (by design, snapshots remain exact).
- Dynamic form renderer is flat section-step navigation; nested condition groups
  exist in the schema/AST and server validator; the builder condition editor
  creates flat AND/OR clause groups (existing nested groups remain readable in
  the historical viewer).
- No outbound email/push provider beyond existing in-app notification/outbox
  infrastructure; upload uses honest busy state (no byte progress).
- Catalog/material lookup lists are capped by the existing catalog/inventory
  lookup page size (200/500 snapshot pages); very large catalogs would need the
  existing catalog pagination/search in a future iteration.
- Template lookup options cover shade systems/values; other lookup types are
  resolved from existing Catalog/Inventory/ToothNumbering stores.

## 8. Verification evidence

- **Migration:** M141 generated, applied to `Morvariz_Platform_Dev`
  (`prescription` schema, 8 tables); test DB applies via normal EF path.
- **Backend unit:** **875/875** passed (includes new
  `PrescriptionEngineTests` 7/7 covering valid schema, key/type/binding/
  condition/cycle rejection, mandatory publish bindings + translations,
  hidden-field dropping + conditional/cross-field validation, invalid
  options/teeth/attachments, safe operators/rules, schema diff compatibility).
- **Targeted integration:** **46/46** passed in the final combined run:
  new `SmartPrescriptionTests` **5/5** (lifecycle/versioning/preview/publish/
  archive; clinic discovery/draft/upload/resume/submit/real case/snapshot/
  attachment; invalid data + attachment format + conditional rule + structured
  422 + stale template; amendment request/response/preservation/case revision/
  quality release restriction/history/replay; cross-tenant/cross-clinic/draft/
  file/unauthorized/forged-schema/audit-redaction security) plus existing
  `CaseCollaborationTests`, `PortalAccountTests`, `PortalCollaborationTests`
  and `AuthorizationMatrixTests`.
- **Frontend verify:** encoding, i18n/permission checks, TypeScript, unit tests
  and production build pass (final counts recorded in tracker). New unit tests
  cover condition AST, effective/pruned hidden values, requiredWhen, cascading
  shade options, review checklist, canonical FDI display, upload candidate
  validation, structured API error mapping, defaults, satellite parity in 5
  locales and FDI/Universal/Palmer notation.
- **Live dev browser (Playwright + axe):** real API + Vite at tag `6RQ86`;
  **32 functional checks** passed (dynamic form conditional implant,
  FDI/Universal/Palmer display storing canonical FDI, upload, draft save and
  reload resume, missing-note 422 errors with jump-to-field, validation pass,
  real case + lines, lab revision request, clinic amendment with new upload
  and revision 2, original snapshot preserved, case line update, lookup
  create, draft v2 creation without mutating published v1, validate/preview/
  publish v3, version compare showing `labels_changed`, historical snapshot
  rendering old label). **50 accessibility/UX audits** (5 pages × 5 locales
  fa/ar/en/de/ru × desktop 1440x900 / mobile 390x844): **0 axe violations,
  0 horizontal overflow, 0 sub-44px controls, correct RTL/LTR direction**,
  zero page errors.

## 9. File inventory

- `src/DentalLab.Domain/Prescriptions/PrescriptionDomain.cs` (new)
- `src/DentalLab.Application/Prescriptions/` (new: schema/condition validators,
  value validator, diff, contracts, lookup/template/submission services, ports)
- `src/DentalLab.Infrastructure/Prescriptions/PrescriptionStore.cs` (new)
- `src/DentalLab.Infrastructure/Persistence/Configurations/PrescriptionConfigurations.cs` (new)
- `src/DentalLab.Infrastructure/Persistence/Migrations/20261217213124_M141_SmartPrescriptionBuilder*.cs` (new)
- `src/DentalLab.Infrastructure/Persistence/OperationsDbContext.cs`, snapshot, DI
- `src/DentalLab.Api/Endpoints/PrescriptionEndpoints.cs` (new), `Program.cs`
- `src/DentalLab.Application/Cases/CaseService.cs` (`AmendPrescriptionIntakeAsync`)
- `src/DentalLab.Application/Files/DigitalAssetService.cs` (prescription staging upload)
- `src/DentalLab.Application/Notifications/NotificationService.cs`
- `frontend/src/i18n/prescriptionBuilderStrings.ts` (new), `strings.ts`
- `frontend/src/components/prescriptions/` (new: model, condition, helpers,
  renderer, template editors, case panel, unit tests)
- `frontend/src/components/studio/ToothSelection/` (`fdi.ts`, `ToothButton.tsx`,
  `ToothArchMap.tsx` notation support)
- `frontend/src/pages/PrescriptionTemplates.tsx`,
  `PrescriptionTemplateBuilder.tsx`, `PortalPrescriptions.tsx`,
  `PortalPrescriptionFill.tsx` (new)
- `frontend/src/App.tsx`, `pages/Portal.tsx`, `pages/PortalUpdates.tsx`,
  `pages/CaseDetail.tsx`, `components/layout.tsx`, `components/navMeta.ts`,
  `notifications.ts`, `notifications.test.ts`, `components/navMeta.test.ts`
- `tests/DentalLab.UnitTests/PrescriptionEngineTests.cs` (new)
- `tests/DentalLab.IntegrationTests/SmartPrescriptionTests.cs` (new),
  `TestInfrastructure.cs` (`prescription` reset schema)
- `docs/features/feature-03-smart-prescription-builder.md` (new), tracker

## 10. Acceptance

Acceptance gate satisfied 2026-12-18 with backend, frontend, security,
localization, accessibility, migration, documentation and live E2E evidence.
Module 04 is not started.
