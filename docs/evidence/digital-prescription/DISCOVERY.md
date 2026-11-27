# Feature 38 — DISCOVERY.md (Digital Prescription Experience)

Verified against the actual repository at implementation start (branch `master`,
HEAD `45ed6e3`). No assumption from prompts or reports was reused without code evidence.

## 1. Actual prescription surface (exists, reused)

| Concern | Owner | Evidence |
| --- | --- | --- |
| Prescription aggregate | `Case` + `CaseLine` (Draft → Submitted → Accepted/Rejected/Cancelled/Completed) | `src/DentalLab.Domain/Cases/Case.cs`, `CaseService` |
| Order-level fields | `Case.PatientRef` (opaque, REQ-CSE-09 — **no Patient entity exists**), `Priority`, `DueDate`, `Notes`, `ClinicId`, `DentistId`, `NumberingSystem=FDI` | `Case.cs`, `PortalOrder.tsx` step 1, `PortalService.CreateMyOrderAsync` |
| Restoration units | `CaseLine`: `CatalogItemId`, `Tooth` (FDI canonical), `Shade` + `ShadeSystem`, `Material`, `ImplantSystem`, `ImplantComponentRef`, `ProsthesisGroupId`, `UnitRole`, `Quantity`, `Notes` (unit instructions), `Status` Active/Cancelled | `Case.cs`, `CaseService.ValidateLineAsync`, `PortalOrderLineInput` |
| Tooth notation | `ToothNumbering` — FDI is the only persisted identity; Universal/Palmer are computed display notations; 52 positions (32 permanent + 20 deciduous); format-only validation | `src/DentalLab.Domain/Cases/ToothNumbering.cs` |
| Restoration catalog | `CatalogService` items (`code/name/category/unit/basePrice/IsActive`); portal reads via `ListPortalItemsAsync`; retired items rejected at submission (`ValidateLineAsync`) | `CatalogService`, `PortalEndpoints /portal/catalog/items` |
| Shade/implant/material | Free-text structured fields on `CaseLine` with length rules (Shade 1–50 required, ShadeSystem 32, Material/Implant 100, Notes 2000). **No shade-guide, implant-manufacturer or material-lot catalog exists** — manual entry is the verified domain rule, stored verbatim, never converted | `CaseService.ValidateLineAsync`, `ApplyDentalFields` |
| Instructions | Order-level `Case.Notes` (2000) + unit-level `CaseLine.Notes` (2000); scope preserved separately | `Case.cs`, `PortalOrder.tsx` steps 1–2, `PortalService` mapping |
| Files | `DigitalAsset` + `CaseAssetLink` (+ `PortalVisible` from Feature 37); portal upload/list/download via `DigitalAssetService.UploadPortalAsync` (terminal cases refuse new files) | `DigitalAssetService`, `Portal.tsx` files section |
| Draft/submit | `CaseService.CreateAsync` / `UpdateDraftAsync` (Draft only) / `SubmitAsync` (idempotent retry-safe in `PortalService.SubmitMyOrderAsync`); duplicate warnings via `FindDuplicatesAsync` | `CaseService`, `PortalService`, `PortalOrder.tsx` wizard |
| Revision | `CaseService.ReviseAsync` + `CorrectSubmittedIntakeAsync` (immutable `CaseRevision` with reason + diff JSON, accepted cases return to Submitted); clinic path added by Feature 38 (`CanPortalIntake` in `ReviseAsync`, `PortalService.ReviseMyOrderAsync`, `POST /portal/orders/{id}/revision`) | `CaseService.cs:574`, `PortalService.cs`, `PortalEndpoints.cs` |
| History | `CaseEvent` whitelist + `CaseRevision` list via `PortalService.GetMyPrescriptionHistoryAsync` → `GET /portal/cases/{id}/prescription-history` (clinic revision reasons only; lab reasons stay internal) | `PortalService.cs`, `PortalEndpoints.cs` |
| Submission result | Real `CaseId`/`CaseNumber`/status; lab intake is the existing `/cases` + intake review + Feature 37 tracking | `CaseService`, `IntakeReviewService`, `CaseTrackingService` |
| Permissions | `portal.read`, `portal.orders.create` (portal ceiling); staff `cases.create/update`, `orders.approve`, `catalog.*`; server-side clinic scope everywhere, blind 404s | `PermissionCatalog`, `MembershipScopeMiddleware` |
| Notifications | Existing in-app `Notification` + Feature 37 `tracking-*`; no prescription-specific notification center (correctly out of scope) | `NotificationService` |
| No parallel systems | No `Patient`, `Prescription`, `Order`, second file store, or workflow engine was created. `PatientRef` stays opaque per REQ-CSE-09 | grep `class Patient` → no matches |

## 2. Gaps closed by Feature 38 (no new aggregate)

1. Per-line `Notes` was dropped by the portal mapping (`null` hardcoded) → fixed to pass through.
2. No clinic-side revision path (`ReviseAsync` required `cases.update`) → portal-scoped revision added with mandatory reason.
3. No prescription history endpoint → `prescription-history` added (event whitelist + own revision reasons).
4. No tooth chart → `ToothPicker` (FDI permanent + deciduous, keyboard accessible, single-select per line) added; free-text FDI input retained as the accessible alternative.
5. Implant fields always visible → conditional (visible when catalog category/name matches implant, or data present, or user toggles).
6. Unit instructions missing in wizard → per-line `notes` field + summary + case-detail display.

## 3. Non-goals respected

No pharmaceutical prescribing, no AI clinical decisions, no second catalog/material/shade/implant system, no inventory reservation on selection, no production-state mutation, no Feature 39 collaboration, no Feature 40 branding, no Feature 41 analytics.
