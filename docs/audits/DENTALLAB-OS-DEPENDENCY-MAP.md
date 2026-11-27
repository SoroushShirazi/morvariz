# Morvariz — Cross-Feature Dependency Map

**Audit date:** 2026-11-08  
**Companion to:** `DENTALLAB-OS-50-PREMIUM-ENTERPRISE-IMPLEMENTATION-AUDIT.md`

## 1. Source baselines

- **A** = main checkout, `0488c56`, dirty Twin/M97.
- **B** = `feature/product-suite-mp01-mp17` worktree, `acf5eea`, dirty MP23–26/M98–M101; installed app `1.0.0+acf5eea`.
- **No single build contains all 50.** The map distinguishes `A`, `B`, `A+B`.

## 2. Foundation graph

```text
Identity / Membership / JWT / Permission / Tenant
  ├── Organization / Branch / Portal scope / SaaS tenant registry
  ├── Audit + Outbox + Jobs
  │     ├── Notifications
  │     ├── Document processing (B)
  │     ├── Integration jobs / webhooks
  │     └── Exports / reports (partial)
  ├── DigitalAsset + IFileStore + SHA/version
  │     ├── Studio / Mesh / Measurement / Comparison / Review (A+B)
  │     ├── Design workspace (A+B)
  │     ├── Case presentation / CAD-CAM preview (B)
  │     ├── Document intelligence (B)
  │     └── Portal files / Job Pack
  ├── Case + CaseLine + CaseEvent + Revision
  │     ├── ProductionTask + TaskDependency + Operation
  │     ├── Quality inspection / NCR / CAPA / hold
  │     ├── Design approval / revision / handoff
  │     ├── Inventory reservation/consumption + Finance invoice/payment
  │     ├── Shipment / Portal tracking
  │     └── Workflow/forecast/copilot analytics
  ├── Equipment / Workcell / Maintenance / StockLocation
  │     ├── CAD-CAM visualization (B)
  │     ├── Digital Twin (A)
  │     ├── Inventory/Procurement
  │     └── Forecasting workcell/equipment context (B)
  └── Analytics read models / MetricCatalog
        ├── Dashboard / BI
        ├── Customer success
        └── Copilot tools / Quality/Workflow intelligence
```

## 3. Feature-to-foundation matrix

| Feature | Identity/tenant | Case/production | Files/3D | Quality | Inventory | Finance | Portal | AI/analytics | Branch |
|---|---|---|---|---|---|---|---|---|---|
| 01–02 shell/nav | ● | ○ | – | – | – | – | – | – | ○ |
| 03 command center | ● | ● | ● | ● | ● | ● | ○ | – | ○ |
| 04 dashboard | ● | ● | – | ● | ● | ● | – | ● | ○ |
| 05 academy | ● | ● | – | ● | ● | – | – | – | – |
| 06 i18n | ● | ● | ● | ● | ● | ● | ● | ● | ○ |
| 07 data workspace | ● | ● | – | – | – | ○ | – | – | – |
| 08 notifications | ● | ● | – | ● | – | – | ○ | – | – |
| 09–10 design/responsive | ● | ● | ● | ● | ● | ● | ● | ● | – |
| 11 workbench | ● | ● | ● | – | – | – | – | – | – |
| 12 anatomy | ● | ● | ● | – | – | – | – | – | – |
| 13 design workspace | ● | ● | ● | ● | – | – | – | – | – |
| 14 mesh | ● | ○ | ● | – | – | – | – | – | – |
| 15 measurement | ● | ● | ● | – | – | – | – | – | – |
| 16 comparison | ● | ● | ● | – | – | – | – | – | – |
| 17 review | ● | ● | ● | ● | – | – | – | – | – |
| 18 twin | ● | ● | – | ● | ● | – | – | – | ● |
| 19 CAD/CAM | ● | ● | ● | ● | ● | – | – | – | – |
| 20 presentation | ● | ● | ● | ● | ● | – | ● | – | – |
| 21 copilot | ● | ● | ● | ● | ● | – | – | ● | – |
| 22 intake | ● | ● | ● | – | – | – | ● | – | – |
| 23 workflow intel | ● | ● | – | ● | – | – | – | ● | – |
| 24 document intel | ● | ○ | ● | – | – | – | – | – | – |
| 25 forecasting | ● | ● | – | ○ | – | – | – | ● | – |
| 26 quality patterns | ● | ● | – | ● | ○ | – | – | ● | – |
| 27 knowledge | ● | ○ | ● | – | ● | – | – | – | – |
| 28 automation advisor | ● | – | – | – | – | – | – | ● | – |
| 29 control tower | ● | ● | ● | ● | ● | ● | – | ● | ○ |
| 30 scheduling | ● | – | – | – | – | – | – | – | – |
| 31 traveler | ● | ● | ● | ● | ● | – | – | – | – |
| 32 equipment | ● | ● | ● | ● | ● | – | – | – | ○ |
| 33 inventory | ● | ● | – | ● | ● | ● | – | – | ● |
| 34 CAPA | ● | ● | – | ● | – | – | – | – | – |
| 35 workflow builder | – | – | – | – | – | – | – | – | – |
| 36 portal | ● | ● | ● | – | – | – | ● | – | – |
| 37 tracking | ● | ● | – | – | – | – | ● | – | – |
| 38 prescription | ● | ● | ● | – | – | – | ● | – | – |
| 39 clinic collaboration | ● | ● | ● | – | – | – | ● | – | – |
| 40 branding | ● | – | – | – | – | – | ● | – | – |
| 41 customer success | ● | ● | – | ● | – | ● | ● | ● | ● |
| 42 commercial | ● | ● | – | – | – | ● | ● | ● | – |
| 43 multi-branch | ● | ● | – | ● | ● | ● | – | ● | ● |
| 44 BI | ● | ● | – | ● | ● | ● | – | ● | ● |
| 45 SaaS | ● | – | – | – | – | ○ | – | – | – |
| 46 partner | ● | ● | – | – | – | ● | – | – | – |
| 47 governance/audit | ● | ● | ● | ● | ● | ● | – | ● | – |
| 48 security | ● | ● | ● | ● | ● | ● | ● | ● | ● |
| 49 observability | ● | ● | ● | ● | ● | ● | ● | ● | ● |
| 50 release | ● | ● | ● | ● | ● | ● | ● | ● | ● |

`●` = real dependency/integration; `○` = optional/partial; `–` = not meaningful.

## 4. Integration reality by pair

| Pair | Integration state | Evidence / gap |
|---|---|---|
| Design System ↔ all frontend | Real but not enforced | Shared `ui.tsx`/tokens; 13 hand-rolled tablists, 10+ pagers |
| Notification Center ↔ Production/Quality/Review/Workforce | Real in-app producers | No portal/email/push; no preferences; `acknowledgment-required` no producer |
| Digital Studio ↔ Case ↔ Assets | Real | Measurements persist; scene/annotations local; no per-tooth asset mapping |
| Digital Twin ↔ Equipment/Production/Inventory | Read-only projections (A) | No 3D/telemetry; not in installed B; 500 in Dev DB |
| AI Copilot ↔ Knowledge/Documents/Forecast/Quality/Workflow | Real tool reuse (B) | Deterministic; no LLM; no conversation persistence/actions |
| AI Automation ↔ Visual Workflow | Both absent | Advisor refuses; workflow intelligence is analytics, not definitions |
| Inventory ↔ Traceability ↔ Traveler | Real lot/movement/genealogy | Job Pack excludes operations/PDF; no FEFO/recall |
| Quality ↔ CAPA ↔ Production | Strong backend | CAPA UI partial; holds only block export |
| Clinic Portal ↔ Tracking ↔ Collaboration | Portal/tracking/notes/files real | No clinic design approval, shared workspace, realtime |
| Commercial ↔ SaaS ↔ Multi-Branch | Pricing/agreements/branch analytics real | No quotes/contracts/billing; entitlement only partner API |
| Audit ↔ Security ↔ Governance | Real append-only/records | No tamper evidence/retention enforcement |
| Observability ↔ Jobs ↔ Integrations | Health/outbox lag/tracing real | No OTLP/alerts; webhooks simulated |

## 5. Duplication / overlap findings

1. **Navigation registries:** `layout.tsx` `NAV_GROUPS`/`dests`, `navMeta.ts` `LANDING_OPTIONS`/`destPath`, `TopBar` `knownRouteKeys` — drift risk and duplicate labels.
2. **Personalization:** local dashboard layout vs server `MemberHomeLayout` shortcuts; local `FilterViews` vs server `task-views`.
3. **Tables/tabs/pagers:** hand-rolled variants instead of shared primitives.
4. **Status/labels:** localized event templates vs raw server codes in some tables; status color/label logic repeats.
5. **CSV export:** page-local builders despite shared `csvCell`.
6. **Quality analytics:** `QualityMetricsService` (operational) vs `QualityPatternService` (statistical) — overlapping denominators; no single catalog at UI level (B has metric catalog for quality intelligence, A uses simpler metrics).
7. **Forecast vs DemandOutlook/Finance forecast:** separate domains (production vs material vs cash) with different semantics; naming “forecast” can confuse; UI must label units.
8. **Studio vs Precision Measurement:** two measurement stacks (simple `StudioService` distance vs MP15 rich types); avoid creating a third.
9. **Case presentation vs Portal case detail vs Studio:** three views of the same case; scopes differ (internal/clinic/technical); must stay permission-separated.
10. **Workflow Intelligence vs Workflow Builder:** same word, different products; only analytics exists.

## 6. Dependency-ordered execution

1. Merge branches; one migration chain; clean tree; reproducible build.
2. Test DB isolation; CI; staging/backup/monitoring.
3. Identity/permissions (seed AI, branch boundary, MFA/SSO, platform admin).
4. Shared frontend system (nav, Cases, tokens, i18n, a11y).
5. Core operational completeness (traveler, CAPA UI, holds enforcement, portal collaboration/tracking).
6. Commercial (reports execution, billing/entitlements, branding).
7. 3D/anatomy/comparison/twin depth.
8. Automation/scheduling/AI provider (only if product approves).

## 7. Blocking relationships

- **18 Twin** blocks on migration merge and equipment/production data model; not in B.
- **19–26** block on committing B’s untracked work and merging to main.
- **28/35** block on a definition/execution engine decision; cannot be built as canvas-only.
- **30** blocks on capacity/shift/SLA policy; forecasting explicitly cannot supply capacity.
- **40** blocks on tenant-branding/domain security model.
- **45** blocks on billing provider and platform-admin boundary.
- **48/49/50** block production use even if all features work.
