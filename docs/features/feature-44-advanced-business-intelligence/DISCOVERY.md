# Feature 44 — DISCOVERY.md (Advanced Business Intelligence)

## Authoritative source (exact, with locations)

The repository defines **no numbered per-component list** for Feature 44.
The canonical scope is the union of the authoritative remaining-work statements
(all consistent, no conflicts):

| Source | Location | What it defines |
|---|---|---|
| **50-feature audit** | `docs/audits/DENTALLAB-OS-50-PREMIUM-ENTERPRISE-IMPLEMENTATION-AUDIT.md` §Feature 44 "Advanced Business Intelligence" (line 1573, Status: Mostly Implemented 76.5) | Current implementation inventory; **G. Problems**; **H. Remaining work** |
| **Official backlog** | `docs/audits/DENTALLAB-OS-50-FEATURE-BACKLOG.md` §P1-08 "Reporting execution, SaaS billing, entitlements" (Feature IDs: 44, 45) | "report execution/schedule/server export"; acceptance "scheduled report artifact" (SaaS half belongs to Feature 45) |
| Domain/evidence docs | `docs/product/batch-94/*` (metric catalog, per-section analytics, export governance), `docs/engineering/batch-109/complete-route-and-permission-inventory.md` | Existing metric/analytics semantics |

## Canonical Feature 44 scope (7 work items)

From audit **H. Remaining work** + backlog **P1-08** (reporting half):

1. **Report execution from saved definitions** — saved reports are metadata-only; they must be runnable against the real analytics services.
2. **Scheduled reports** — `reports.schedule` unused; scheduled runs must produce stored artifacts + delivery (backlog acceptance: "scheduled report artifact").
3. **Server-side export** — `reports.export` unused; CSV is client-side only; export must run on the server with the same scope/filters as the visible report.
4. **Report sharing / publication** — no sharing; owner-private only.
5. **Long-range history store** — no long-range store. Feature 44 adds a **bounded** execution-artifact store (`ReportRun`, latest 50/report) but deliberately does **not** invent a warehouse or reconstruct history that the source system never recorded. Status: Partially Complete (bounded artifacts delivered; long-range analytical history remains open).
6. **Metric consistency audit** — KPI semantics can confuse (Active cases NoData vs Open cases 30); the catalog endpoint has no specific permission beyond auth.
7. **Scheduled alerting** — the audit lists it, but no threshold/recipient model exists anywhere in the repository and Feature 49 ("Operational Observability & Recovery") owns alerting. No invented alert engine was added; documented as Not Started with the boundary rationale (see FINAL-REPORT).

Feature 45 items inside P1-08 (billing provider/trials/grace/quotas/platform-admin) belong to **Feature 45 — SaaS Subscription & Entitlements** and were NOT absorbed. Feature 42 (commercial metrics) and Feature 43 (branch admin) are integration boundaries only.

## Existing implementation (reused — no duplicates)

| Capability | Files |
|---|---|
| 17-metric `MetricCatalog` (v1, versioned entries with units/sources/exclusions/permissions) | `Application/Analytics/MetricCatalog.cs` |
| Analytics query services | `ExecutiveService`, `ProductionAnalyticsService` (in `ExecutiveService.cs`), `Quality*`, `MaterialAnalyticsService`, `FinanceAnalyticsService`, `ClinicAnalyticsService`, `SupplyAnalyticsService`, `BranchAnalyticsService` (`CustomerSupplyBranchService.cs`) |
| Saved reports (owner-private, validated filters, MetricVersion stamped) | `Domain/Analytics/SavedReport` + `ReportTypes`; `ReportQualityService.ReportService`; `ISavedReportStore` |
| Endpoints `/analytics/*`, `/analytics/reports` CRUD | `Api/Endpoints/AnalyticsEndpoints.cs` |
| Data-quality observations (never repairs) | `ReportQualityService.DataQualityService` |
| Frontend: `Analytics.tsx` (10 tabs), `Reports.tsx` (operations center + client CSV) | `frontend/src/pages/*` |
| Job queue + runner (`IJobQueue`/`IJobHandler`, idempotent enqueue) | `Application/Queue/IJobQueue.cs`, `Infrastructure/Processing/JobRunner.cs` |
| BackgroundService precedent | `Infrastructure/Processing/CaseTrackingMonitor.cs` |
| Notifications (per-event-type scoped reads for the portal; staff inbox) | `NotificationService`, `NotificationStore` |
| Export precedent (server-rendered billing PDF) | `FinanceService` + `IInvoicePdfRenderer` |
| Tests | `AnalyticsTests` (7), `analytics.spec.ts`, `reports.spec.ts` |

## Gaps verified against the code (not assumed)

- `SavedReport` rows store only a definition; nothing executes them (grep: no service consumes `ISavedReportStore` results for computation).
- `reports.schedule` / `reports.export` exist in `PermissionCatalog` but no endpoint requires them (grep in Api: zero hits).
- CSV exports are client-side from visible JSON (`Reports.tsx` `downloadCsvFile`), no server CSV path.
- `/analytics/metrics` requires only auth (returns static definitions; no tenant data).
- KPI confusion verified: `Analytics.tsx` customers tab labels both `activeCases` (current snapshot) and `casesInWindow` under the same "cases" wording.
