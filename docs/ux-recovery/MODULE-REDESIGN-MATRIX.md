# Module redesign matrix (this cycle)

| Module | Before | After | Backend | Status |
| --- | --- | --- | --- | --- |
| Workflow definitions | No model; intelligence page only | List/create/validate/publish + versions | `WorkflowEngineService` authoring | Complete |
| Workflow Builder | N/A | Structural stage/transition editor, draft→publish, validation errors | `UpdateDraftAsync`/`ValidateAsync`/`PublishAsync` | Partial (no visual canvas) |
| Workflow execution | N/A | Live instance: stages, tasks, allowed actions, history timeline | `WorkflowRuntimeService` | Complete |
| Tasks (my/team/done/overdue/pending-approval) | Production-task lists only | Workflow-task buckets + detail + start/complete/approve/reject/return | `ListTasksAsync` + task actions | Complete |
| Org structure | Organization/Branch only | Units tree + positions table + create dialogs | `OrgStructureService` | Partial (member picker next) |
| Role context | None | Header popover, display-only, audited | `SetActiveRoleAsync` + endpoints | Complete |
| Global search | Palette fan-out | Unified page, 3 entities, permission-aware | `GlobalSearchService` | Complete |
| Onboarding | 4 totals-based items (Home) | 7 real-state items + progress + deep links | `OnboardingService` | Complete |
| Academy (Learn) | English-only prose + badge | Fully localized fa/en/ar/de lessons + tour, version 2, badge removed | `academyLearn` + `Academy` + `academyTour` | Complete |
| Dashboard/CRM/Orders/QC/Inventory/Equipment/Finance/Shipping/Notifications/Academy (workforce)/Portal | Existing | Untouched this cycle; preserved | — | Preserved |
| Studio viewport sync (2026-11-14) | `Maximum update depth exceeded` loop on sample load: inline `boxIds` array retriggered the sync effect every render → `onStats` new object → rerender | `onStats` equality-guarded (1e-9 dims), `boxIds` memoized, effect dep on joined key, `viewportModels` dep on `selected?.id` | — (frontend-only) | Complete (probe: 0 console errors, 39,728 triangles, dims 65.6×57.0×57.4) |
| Landing footer (2026-11-14) | Two-column blurb + flat link list | Large-Type dark statement (footer.design): numbered 01–09 nav grid, CTA band, cropped giant wordmark (aria-hidden, cyan OS), meta bar with `Back to top` + language; new `footerTop` key ×4 locales | — (frontend-only) | Complete (landing.spec.ts 29/29; DESIGN.md-compliant: no fa/ar tracking, no AI gradient) |
| Dev-inbox sender selection (2026-11-14) | Published hosts launched with `--environment Development` fell back to `LoggingSender` (config key never set) → no confirm/invite files → all seeded E2E red | `AddDentalLabInfrastructure` honors `IHostEnvironment.IsDevelopment()` first; `Program.cs` passes `builder.Environment` | `DependencyInjection.cs`, `Program.cs` | Complete (smoke register → `confirm-<guid>.txt` written; E2E overrides `E2E_API_URL`/`E2E_INBOX_DIR`) |

No fake data, no dead buttons: every control calls a real endpoint; empty
states are explicit (`Empty`), failures surface via `ErrorBox` + retry.
