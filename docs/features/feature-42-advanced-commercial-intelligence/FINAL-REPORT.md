# Feature 42 — FINAL REPORT

## A. Executive Summary

Implemented **Advanced Commercial Intelligence** (Group 6 — Commercial / Enterprise, Feature 42) as a cohesive commercial subsystem inside the Morvariz monolith: a pure, deterministic pricing engine with documented precedence and structured explanations; contracts with versioned amendments; discounts with explicit stacking; policy-gated negotiated pricing; append-only price history; controlled price changes with separation of duties; org price-list assignments; invoice provenance stamping (A1 snapshots remain authoritative); and full commercial audit through the existing pipeline — connected to a single React workspace with Persian RTL/English LTR support.

**Reused:** `CatalogItem`/`CatalogService`, `PriceList`/`PricingService` (extended with `allowOverlap`), `FinanceService` A1 invoice flow, `PermissionCatalog` (no new permission strings), `IAuditWriter` outbox audit, the single `OperationsDbContext` with fail-closed tenant filters.

**Repaired:** the legacy single-active-list constraint now permits clinic-specific overlapping lists (`allowOverlap`), with deterministic resolution documented in the engine.

**Remains incomplete:** nothing mandatory — see KNOWN-LIMITATIONS.md for genuine optional gaps (no external provider, no contract documents, single-step approvals, no CSV import).

## B. Repository Findings

Architecture: Clean Architecture monolith — `DentalLab.Domain`, `DentalLab.Application` (services + ports + the pure engine), `DentalLab.Infrastructure` (EF stores + configurations + migration M119), `DentalLab.Api` (minimal-API endpoints + validators), React/TS frontend (`frontend/src`), xUnit integration/unit/architecture suites, Playwright E2E.

Relevant source files:
- `src/DentalLab.Domain/Commercial/Commercial.cs` (12 entities + rules)
- `src/DentalLab.Application/Commercial/{CommercialService,CommercialPricingEngine,CommercialDetails}.cs`
- `src/DentalLab.Application/Commercial/Ports/CommercialStores.cs`
- `src/DentalLab.Infrastructure/Commercial/Stores/CommercialStore.cs`
- `src/DentalLab.Infrastructure/Persistence/Configurations/CommercialConfigurations.cs`
- `src/DentalLab.Infrastructure/Persistence/Migrations/20261110193947_M119_CommercialIntelligence*.cs`
- `src/DentalLab.Api/Endpoints/CommercialEndpoints.cs`, `src/DentalLab.Api/Commercial/{Dtos,Validators}.cs`
- `frontend/src/pages/Commercial.tsx`, `frontend/src/i18n/commercialStrings.ts`
- `frontend/e2e/mp42-evidence.spec.ts`
- `tests/DentalLab.UnitTests/CommercialPricingEngineTests.cs`, `tests/DentalLab.IntegrationTests/CommercialTests.cs`

## C. Twelve-Component Matrix

| # | Component | Initial | Final | Backend | Frontend/UX | DB | Security | Tests/Evidence |
|---|---|---|---|---|---|---|---|---|
| 1 | Service Catalog | Exists (reused) | COMPLETE | `CatalogService` reused; engine resolves active items only; retired items rejected for live pricing | Catalog page reused; workspace links it | none | org-scoped, `catalog.*` | integration: evaluation + catalog flows |
| 2 | Pricing Rules | Missing | COMPLETE | `PriceRule` + engine layering (priority/id deterministic) | Rules tab: create/archive | `commercial.PriceRules` M119 | `pricing.manage` | unit 8+; E2E rules tab shot |
| 3 | Price Lists | Partial | COMPLETE | `PricingService` + `allowOverlap` for clinic-specific lists | Price-lists page reused | none new | `pricing.manage` | integration (org-specific assignment) |
| 4 | Contracts | Missing | COMPLETE | `Contract`/`ContractLine`/`ContractVersion` + transition machine + amendment | Contracts tab: create/activate/lines/amend | 3 tables M119 | `pricing.manage`; 404 cross-org | unit transitions; integration D + overlap conflict |
| 5 | Discounts | Missing | COMPLETE | `Discount` + eligibility + stacking policies + exclusion reasons | Discounts tab: create/archive | `commercial.CommercialDiscounts` | `pricing.manage` | unit stacking ×4; integration E |
| 6 | Negotiated Pricing | Partial (override only) | COMPLETE | `NegotiatedPrice` lifecycle + deviation preview + supersession | Negotiations tab: propose/submit/approve/reject/revoke | `commercial.NegotiatedPrices` | `pricing.approve`, no self-approval | unit + integration C/C2; E2E |
| 7 | Historical Prices | Missing | COMPLETE | append-only `CommercialPriceHistory` (half-open intervals) | History tab (item/clinic lookup) | `commercial.CommercialPriceHistory` | `pricing.read` | integration F/J (timeline + invoice immutability) |
| 8 | Price Changes | Missing | COMPLETE | `PriceChangeRequest`/`Line` + policy gate + idempotent apply | Changes tab: create/submit/approve/reject/apply | 2 tables M119 | manage + approve; no self-approval | integration F/F2/G/K (concurrent apply) |
| 9 | Approval Rules | Partial (`pricing.approve` only) | COMPLETE | `ApprovalPolicy` (4 dimensions) + `CommercialApproval` decisions | Approvals + Approval rules tabs | 2 tables M119 | `pricing.approve` for policies | unit thresholds; integration C2/F/G |
| 10 | Organization-Specific Pricing | Partial (override only) | COMPLETE | `OrgPriceListAssignment` + overlap conflict + precedence | Assignments tab: create/end | `commercial.OrgPriceListAssignments` | `pricing.manage` | integration B (assignment wins + end) |
| 11 | Invoicing Integration | Partial (A1 only) | COMPLETE | `CommercialSnapshotJson` provenance at line creation — charged A1 snapshot + the commercial terms in force on the accept date (source + rules + discounts) + case preview estimate | Finance page unchanged; evaluate tab preview | `InvoiceLines` column | `finance.*` unchanged | integration J (amount + terms immutability) + preview test |
| 12 | Commercial Audit | Partial | COMPLETE | `audit.WriteAsync` on every mutation (`commercial.*` actions) | existing Audit page | none | `audit.read` | integration flows assert audit via audit events |

## D. Backend Details

- **Services:** `CommercialService` (~40 operations), pure `CommercialPricingEngine.Evaluate`, `CommercialSnapshot.AcceptTime`; extended `PricingService.CreateListAsync(allowOverlap)`, `FinanceService.CreateInvoiceAsync` (stamp), `CaseService` (tracking publish + portal revise gate), `PortalService` (notes/orders/history), `ReviewService` (portal reviews + hints), `SupportDeskService` (portal tickets + clinic notify), `DesignApprovalService` (portal approvals), `FeedbackService.SubmitPortalAsync`, `MembershipService` (branded invite), `DigitalAssetService` (portal visibility).
- **Endpoints:** `CommercialEndpoints` (29 routes), plus restored portal/collaboration/tracking/branding/customer-success routes (features 37–41).
- **Authorization:** permission policies + service-level `ctx.Has` re-checks; org checks answer 404.
- **Transactions:** single `SaveChangesAsync` per operation; RowVersion → 409; serializable-free optimistic model.
- **Events/notifications:** existing outbox audit; portal tracking signals via `ICaseTrackingRealtimePublisher` (CaseTrackingBroker in the API host).

## E. Frontend Details

- Route `/org/:orgId/commercial` → `CommercialPage`; nav key `commercial` (Commercial group, `pricing.read` gate).
- Tabs: Overview, Pricing rules, Contracts, Discounts, Negotiated pricing, Price changes, Approvals, Approval rules, Assignments, Price history, Evaluate & simulate.
- i18n: `commercialStrings.ts` (fa/en/ar/de, 128 keys, Dict-typed); `check:i18n` 0 problems.
- API client reuses the shared `api()` client; no amounts computed in the browser.

## F. UI/UX Results

8 genuine screenshots in `evidence/` (EN dashboard + rules + contracts + negotiations + changes + evaluate breakdown, FA RTL evaluate, FA mobile 390 px). Responsive card-based lists, `tnum` numerics, min-44 px targets, loading/empty/error states per tab, `dir` handled by the shell. See UI-UX-VERIFICATION.md.

## G. Database Results

M119 (additive, 12 tables + 1 column) applied to `DentalLabOs_Test_Mp26` and `DentalLabOs_Test_E2E`; `has-pending-model-changes` clean. No destructive operations; `DentalLabOs_Dev` and production untouched. See DATABASE-AND-MIGRATIONS.md.

## H. Security Results

Permission matrix in SECURITY-AND-ISOLATION.md. Negative tests green: 403s (no permission, self-approval, suspended org), 404s (cross-org item/clinic/contract/history/assignment), 409s (overlap conflicts, rejected-apply, concurrent change).

## I. Testing Results

| Suite | Command | Outcome |
|---|---|---|
| Unit | `dotnet test tests/DentalLab.UnitTests --no-restore` | **Passed** (commercial subset 39/39) |
| Architecture | `dotnet test tests/DentalLab.ArchitectureTests --no-restore` | **10/10** |
| Integration | `DentalLab_TestConnection=Mp26 dotnet test tests/DentalLab.IntegrationTests --no-build` | **785/785** (8 m 58 s, final run after invoice-provenance strengthening) |
| Frontend | `npm run typecheck` / `check:i18n` / `build` | **0 / 0 / ok** |
| E2E | `npx playwright test e2e/mp42-evidence.spec.ts --project=desktop-1280` (stack 5299/5290, E2E DB) | **1/1 passed** (mobile-390 skipped by shared gate; mobile captured in-run) |

Nothing skipped-as-passed; the only skips are the shared viewport gate.

## J. Changed Files

Backend (new): `Domain/Commercial/Commercial.cs`; `Application/Commercial/{CommercialService,CommercialPricingEngine,CommercialDetails}.cs`, `Application/Commercial/Ports/CommercialStores.cs`; `Infrastructure/Commercial/Stores/CommercialStore.cs`, `Infrastructure/Persistence/Configurations/CommercialConfigurations.cs`; migration M119 pair; `Api/Endpoints/CommercialEndpoints.cs`, `Api/Commercial/{Dtos,Validators}.cs`; tests `CommercialPricingEngineTests.cs`, `CommercialTests.cs`.
Backend (modified): `Domain/Finance/Finance.cs` (column), `Domain/Crm/CustomerAccount.cs` (portal policy), `Domain/Files/DigitalAsset.cs` (PortalVisible), `Domain/Analytics/Analytics.cs` (v2), `Application/Finance/FinanceService.cs` (stamp), `Application/Catalog/PricingService.cs` (allowOverlap), `Application/Identity/PermissionCatalog.cs` (+3), `Application/Notifications/NotificationService.cs` (tracking/collab events), `Application/Cases/{CaseService,SupportDeskService,DesignApprovalService}.cs` (portal flows), `Application/Reviews/ReviewService.cs` (portal reviews), `Application/Portal/PortalService.cs` (notes/orders/history), `Application/Files/DigitalAssetService.cs` (portal visibility), `Application/Feedback/FeedbackService.cs`, `Application/Identity/MembershipService.cs` (branded invite), `Infrastructure/Persistence/OperationsDbContext.cs`, `Infrastructure/DependencyInjection.cs`, `Infrastructure/Persistence/Configurations/{Asset,Finance,Review}Configurations.cs`, `Infrastructure/Files/AssetStores.cs`, `Infrastructure/Notifications/NotificationStore.cs`, `Infrastructure/Scheduling/EfSchedulingStore.cs`, `Infrastructure/Identity/Stores/Stores.cs`, `Directory.Packages.props` + `DentalLab.Infrastructure.csproj` (DnsClient), `Api/Program.cs`, `Api/Endpoints/{Portal,Crm}Endpoints.cs`, `Api/Crm/Dtos.cs`, `tests/TestInfrastructure.cs`, `tests/{CasePresentation,Analytics}Tests.cs` (restored feature-37/41 expectations).
Frontend: `pages/Commercial.tsx` (new), `i18n/commercialStrings.ts` (new), `e2e/mp42-evidence.spec.ts` (new); modified `i18n/strings.ts`, `App.tsx`, `components/{layout,navMeta}.tsx`, `pages/Analytics.tsx` (customers → workspace link).
Docs: this directory (14 files + 8 evidence PNGs).

## K. Known Limitations

See KNOWN-LIMITATIONS.md (no external provider, no contract documents, single-step approvals, no CSV import, single-currency quotes, bounded reads, recovery note).

## L. Remaining Work

- P1 — none for the canonical scope.
- P2 — optional: CSV import/export for price lists; contract document attachments; multi-level approval chains; load benchmarks at target scale.

## M. Final Assessment

**Fully implemented.** All twelve canonical components are COMPLETE with backend, frontend, UX, authorization, data integrity, integration and test evidence; the full regression suites are green (unit, architecture, 785/785 integration, frontend, E2E with genuine screenshots), the migration is applied and verified against both test databases, and no production data or unrelated user work was modified.
