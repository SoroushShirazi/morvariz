# Batch Evidence Consolidation (Batches 20–49)

Status: IMPLEMENTED AND VERIFIED | IMPLEMENTED WITH LIMITATIONS | PARTIALLY IMPLEMENTED | DESIGN ONLY | EXTERNAL DEPENDENCY | DECISION REQUIRED | NOT IMPLEMENTED | NOT REQUIRED FOR INITIAL RELEASE

Historical reports are references only; status below reflects actual code verified in Batch 50.

| Capability (origin) | Location | Status | Tests / runtime evidence | Limitations / open decisions | Release impact |
|---|---|---|---|---|---|
| Organization + branches + ownership (20s) | `OrganizationService`, `GovernanceEndpoints` | IMPLEMENTED AND VERIFIED | M04 suites + Ent tests (lifecycle, transfer, branch) | No suspend/reactivate API (direct-store only); no closure path | Usable; closure DECISION REQUIRED |
| Suspension write-block (37) | `EnsureWritableAsync` ×10 services | IMPLEMENTED AND VERIFIED | Crm block test + Ent suspended test | Read-vs-write semantics must be documented to operators | Ship as-is |
| Membership/invite/roles/ceiling (20s) | `MembershipService`, `RoleService` | IMPLEMENTED AND VERIFIED | M04 suites (expiry, double-accept, escalation, ceiling) | No dept layer; no impersonation/support roles | Ship as-is |
| AuthN/OTP/sessions/cookies (30s) | `AuthService`, `OtpService`, `Jwt`, `AuthCookies` | IMPLEMENTED AND VERIFIED | M35/M36 suites + Batch49 enum/revoke tests | 120/min IP limits generous; no MFA/SSO | Ship; SSO DECISION REQUIRED |
| Tenant isolation (48) | filters + stores + services + middleware | IMPLEMENTED AND VERIFIED | ClinicIsolation + Ent 5/5 + EfMigration filter tests | `DentistPortalScope` intentionally unfiltered (pre-scope) | Ship as-is |
| Case lifecycle + revisions (20s/38) | `CaseService` | IMPLEMENTED AND VERIFIED | M06 suites + e2e billing-journey/delivery | Post-accept edits via immutable revisions only (by design) | Ship as-is |
| Production/task/QC/rework (20s) | `ProductionService` | IMPLEMENTED AND VERIFIED | Production suites + board e2e | Completion guards by design; receipts lack OpKey (acceptable) | Ship as-is |
| Digital assets + versions (20s) | `DigitalAssetService` + `LocalFileStore` | IMPLEMENTED AND VERIFIED | M07 suites + sniff/traversal/cross-org tests | No AV scanner (P2 gated); no server mesh parsing | Ship with AV decision noted |
| Studio measurements (20s) | `StudioService` | IMPLEMENTED AND VERIFIED | M10 suites (finite/1e6/label rules) | Points only, no mesh ops server-side | Ship as-is |
| Design approval/pin + revisions (20s) | `DesignApprovalService`, `DesignRevisionService` | IMPLEMENTED AND VERIFIED | G09 suites (immutable, exact-version, pin) | No annotation overlay entity (notes/threads used) | Ship as-is |
| 3D viewer + comparison (frontend) | `Studio.tsx`, three.js loaders | IMPLEMENTED WITH LIMITATIONS | e2e studio/display/pwa | Client-side only; no timeout/size pre-check beyond 200MB cap | Ship with limits noted |
| Clinic portal (41) | `PortalService`, `PortalEndpoints` | IMPLEMENTED AND VERIFIED | Portal suites (scope, blindness, sniff, no-leak) | Note-post under `portal.read` (P3 gated); no clinic-to-clinic sharing | Ship with note |
| Manufacturing ops status | `EquipmentService`, shipment lifecycle | IMPLEMENTED AND VERIFIED | Equipment/Shipment suites + delivery e2e | No G-code/telemetry/device integration (do not claim) | Ship as manual-status |
| Inventory/procurement | `InventoryService`, `ProcurementService` | IMPLEMENTED AND VERIFIED | Inventory/Procurement suites (OpKey, serializable match) | No per-site stock; no valuation policy | Ship as-is |
| Finance A/R + PDF | `FinanceService`, `InvoicePdfRenderer` | IMPLEMENTED AND VERIFIED | Finance suites + billing-journey e2e | Lab A/R only; NO SaaS billing | Ship; SaaS DECISION REQUIRED |
| Notifications | — (does not exist) | NOT IMPLEMENTED | Explicit non-existence (`display.tsx`) | No entity/table/service | NOT REQUIRED FOR INITIAL RELEASE (do not advertise) |
| Jobs/Outbox/Audit (20s/40s) | `JobRunner`, `OutboxRelay`, `AuditPipeline` | IMPLEMENTED AND VERIFIED | Job/Outbox suites + relay-drain tests | No per-org fairness scheduler; backup unverified (509) | Ship with ops notes |
| Analytics read models | `Ops/DemandOutlook/SupplierIntel/CaseChart` | IMPLEMENTED WITH LIMITATIONS | Ops/Demand/Supplier/Chart suites | Counted-facts only; no cross-org rollup; no new metrics | Ship with scope note |
| Subscription/entitlement (45) | strings only | NOT IMPLEMENTED | `ai-entitlement-review` (zero impl) | Full SaaS model undecided | NOT REQUIRED FOR INITIAL RELEASE (manual admin only) |
| Automation (46) | absent | NOT IMPLEMENTED | Advisor `CanActivate=false` | No engine by design of evidence | NOT REQUIRED FOR INITIAL RELEASE |
| AI assistance (47) | copilot backend, local-only | IMPLEMENTED WITH LIMITATIONS | 15 AI tests green; no UI surface | No external provider; no copilot UI; renderer test required when built | Ship backend as assistive, unadvertised-as-AI-product |
| Integrations (41+) | seams only (file/mail/SMS-fail-closed/PDF) | INTERNAL FOUNDATION ONLY | Fail-closed + no-secret tests | No webhooks/providers/devices | NOT REQUIRED FOR INITIAL RELEASE |
| Security hardening (40/49) | headers/cookies/validation/no-store | IMPLEMENTED AND VERIFIED | SecurityHeaders + Assurance 9/9 | CSP/HSTS deferred; AV/CSP gated | Ship with notes |
| Localization/appearance | 4-lang dict, 3 themes/3 accents | IMPLEMENTED WITH LIMITATIONS | e2e locale/display/a11y; axe no-serious | Theme/accent counts OVERCLAIMED in batch text (actual 3+3); no WCAG claim | Correct docs; ship as-is |
| Deploy/ops scripts | `deploy/windows/` ×7 | IMPLEMENTED AND VERIFIED | Install/verify/backup/restore scripts reviewed (not executed against prod) | No OTLP exporter; no `ShutdownTimeout`; restore drill not run in-batch | Ship with drill prerequisite |
