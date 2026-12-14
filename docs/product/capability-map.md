# Capability Map — Morvariz

Tree of product capabilities with inter-capability flows. Status legend:
**[V]** Implemented + Verified (green suites + E2E, evidence dated 2026-10-21) ·
**[P]** Partially implemented (usable slice exists, noted limits remain) ·
**[D]** documented only (M01/M02 specs, no code) · **[–]** missing entirely ·
**[B]** blocked on external decision/provider.
Baseline this round: backend 161/161, E2E 142/142, tsc/build clean, i18n audit PASS.
Prior map (2026-10-19) marked every leaf [D]/[F]; the deltas below are the correction.

## C1 Commercial front-door
- C1.1 Prescription intake (internal) [V] → feeds C2, C4, C6. Evidence: `CaseEndpoints.cs:58` POST cases, `Cases.tsx`, E2E `cases.spec.ts`. Dentist portal intake [–].
- C1.2 Completeness validation per work type [P] → loops via revise/reject with reasons. Evidence: `CasePreflightService.cs`, `preflight.spec.ts`. AI-assisted checks [B] (no provider).
- C1.3 Quoting & commercial approval [P]: effective-price basis chain [V] (`CatalogItemDetail.tsx`, `PricingService.cs`); formal Quote entity/lifecycle [–].
- C1.4 Rush/priority handling [P]: priority flag + due filters/queue [V] (`Queue.tsx`, `queue.spec.ts`); rush surcharge rules [–].

## C2 Catalog & pricing
- C2.1 Work-type catalog + retire/reactivate [V]. Evidence: `CrmEndpoints.cs:55`, `Catalog.tsx`, E2E `crm.spec.ts`.
- C2.2 Price lists + clinic overrides + effective-price basis [V]. Evidence: `Pricing.tsx`, `CatalogItemDetail.tsx`.
- C2.3 Snapshot-at-confirm (history immunity) [V]. Evidence: case-line price snapshots in `CaseDetails.cs`/`CaseService.cs`, revise flow keeps history (`cases.spec.ts`).

## C3 Case & order core
- C3.1 Case file + revisions (append-only) [V]. Evidence: `CaseRevision`/`CaseEvent`, `CaseEndpoints.cs:133,143`, history in `cases.spec.ts`.
- C3.2 Order + lines + tooth/shade/spec snapshots [V]. Evidence: `Case`/`CaseLine` entities, chart `M10`, `dental-chart.spec.ts`.
- C3.3 Change-after-accept (revision + re-approval) [V]. Evidence: revise/draft endpoints, `cases.spec.ts` revise path.
- C3.4 Search, filters, pagination [V]. Evidence: case/task search endpoints, `Cases.tsx`, `Queue.tsx`, `queue.spec.ts`.

## C4 Production
- C4.1 Workflow definitions/versions/instances [D] — only the task lifecycle exists (Open→InProgress→Blocked→Completed/Cancelled); no definition registry.
- C4.2 Planning board [P]: server-filtered case/task queues + ops KPIs with drill-downs [V] (`Queue.tsx`, `Home.tsx`, `dashboard.spec.ts`); capacity/skills/SLA [–].
- C4.3 Assignment + handover [V]: task assign/reassign, block/unblock with reasons (`ProductionService.cs`, `production.spec.ts`); time logging [–].
- C4.4 Holds, delays, reroute on breakdown [P]: hold/block with reason [V]; reroute on breakdown [–].
- C4.5 Rework path (back with history kept) [V]. Evidence: inspections + `rework` endpoint + reinspection, `production.spec.ts` rework loop.

## C5 Design collaboration
- C5.1 Versioned designs + customer-visible review [–] — unchanged, no design entities.
  Geometry annotation tooling (per-asset measurements with rename/select-focus/visibility,
  explicit empty state, case-switch reset) [V] (`StudioService.cs`, M10 6/6, studio.spec 4/4).
- C5.2 Version-bound approve/reject/changes [–].
- C5.3 Internal vs customer conversation partition [P]: internal case notes [V]; portal [–].
- Design record (2026-10-21): no migration (boolean scale + asset-immutability suffice);
  no face-index storage (volatile across re-parses); no Angle/Surface-Path tools (deferred,
  explicitly unlabeled); delete/rename stay under `design.upload` (no finer perm exists).

## C6 Files & scans
- C6.1 Byte store + metadata [V]: allowlist + size + magic-byte sniff incl. STL/OBJ structural (`LocalFileStore.cs`, `M07AssetTests`, `files.spec.ts`); content hash/version chain [–].
- C6.2 Scan/malware gate [P]: structural validation gate exists; AV scanning [–].
- C6.3 Retention + reference-checked purge [D].

## C7 Communication
- C7.1 Templates + preferences + multi-channel adapters [D; no provider wired].
- C7.2 Reminders, delay/approval nudges, honest delivery states [D].

## C8 Materials & inventory
- C8.1 Ledger stock + UoM + warehouses [P] (INV-1, 2026-10-21): items (SKU unique/org,
  closed UoM set, no conversions), locations, append-only ledger, derived balances,
  reservations, consume/waste/release, adjustments with reasons, transfers.
  Evidence: `InventoryService.cs`, `InventoryEndpoints.cs`, M17 `inventory` schema,
  `InventoryTests.cs` 13/13, `inventory.spec.ts` (Journey I) 4/4.
  Lot/expiry enforcement, reorder automation, procurement [–].
- C8.2 Lots/expiry + case↔lot traceability [P]: lot recorded on receipt + movement trace
  by case/task [V]; expiry blocking [–].
- C8.3 Reserve/consume/release + waste + adjustments [V] (see C8.1).
- C8.4 Procurement (request→approve→PO→receipt→discrepancy) [D].

## C9 Money
- C9.1 Invoices/payments [P] (FIN-1, 2026-10-21): invoice from accepted-case snapshots
  (Draft→Issued→PartiallyPaid→Paid, cancel/void with reason, no deletes), partial/multiple
  payments, derived balances, idempotency keys, RowVersion-serialized concurrency.
  Evidence: `FinanceService.cs`, `FinanceEndpoints.cs`, M16 `billing` schema,
  `FinanceTests.cs` 13/13, `finance.spec.ts` (Journey E) 4/4.
  Credit notes/refunds/adjustments/tax/FX [–].
- C9.2 Balances, credit limits, aging, collection [–; limits/aging rules need OQ-B03].

## C10 Dispatch
- C10.1 Pack → dispatch → track → POD → claim/return [D; carrier adapter MISSING].

## C11 Quality
- C11.1 Inspections + evidence [P]: pass/fail with mandatory fail reasons + history [V] (`QualityInspection`, `production.spec.ts`); versioned per-product checklists [–].
- C11.2 NCR/CAPA + rework/remake linkage [P]: rework linkage + cost fields absent; liability [–].
- C11.3 Defect analytics with sample-size honesty [D] — only live ops counts exist.

## C12 Equipment
- C12.1 Registry + schedules + work orders + downtime→queue impact [D; telemetry out].

## C13 People & org
- C13.1 Users/memberships/roles/invitations/ownership/suspension [V]. Evidence: `M04*Tests`, `workspace.spec.ts`, `auth.spec.ts`.
- C13.2 Shifts, calendars, holidays, skills, substitution [D].
- C13.3 Activity + performance history [P]: audit trail + 14-day activity [V] (`dashboard.spec.ts`); per-tech performance [–].
- C13.4 Mobile + national-ID login with OTP [B]: deterministic validation only —
  `IranianMobile`/`IranianNationalCode` (E.164 + modulus-11, `IranianIdentityTests`
  30/30 + TS-mirror parity on 14 shared vectors) [V]; provider-ready OTP
  contract [V] (M35: `OtpChallenge` hash-only + migration `M35_OtpChallenges`,
  `OtpService` TTL/attempts/cooldown/uniform failure, `ISmsSender` +
  `DisabledSmsSender` fail-fast, `M35OtpTests` 10/10); OTP login binding [V]
  (M36: account-level MobileE164 + HMAC national-code, endpoints
  `/auth/otp/request|verify|link`, startup-validated `OtpOptions`, UI tabs +
  Home link card fa/en/ar/de, `M36OtpLoginTests` 9/9 + `otp.spec` 6/6);
  NO real SMS provider, NO recovery flow [B];
  official identity-lookup provider [B].

## C14 Insight & automation
- C14.1 KPI dictionary + permission-aware reports + safe exports [P]: live ops KPIs with definitions+sources [V]; historical reports/exports [–].
- C14.2 Automation rules with gates + loop protection [D] — outbox/job mechanics exist, no business rules.
- C14.3 Governed AI assistant [B] — no provider/config in repo (never mocked).

## C15 Platform ops
- C15.1 SaaS plans/trials/quotas + tenant provisioning [–] — multi-org exists, no plans/quotas.
- C15.2 API clients/webhooks/import-export + idempotency [P]: versioned `/api/v1`, rate limits (120/min auth), idempotent jobs [V]; webhooks/import-export [–].
- C15.3 Audit, backup/restore drills, health/metrics [P]: audit table + health gates incl. outbox-lag [V]; drills [–].

## Multilingual experience (added 2026-10-21)
- 4 locales fa/en/ar/de (547 keys, type-enforced parity) + RTL/LTR + local fonts [V] (`locale.spec.ts`).
- Language-aware problem+json (explicit locale > Accept-Language > en) + code-based UI interpreter + single-message ErrorBox [V] (`ErrorLocalizationTests` 11/11, `errors-i18n.spec.ts` 12/12).

## Key cross-capability flows (built as flows, not screens)
F1 Prescription→Accept: C1→C2→C3→C4 [V] (formal quote/design-approval steps excluded).
F2 Change loop: C3→C4 [P] (revise path live; design loop needs C5).
F3 Rework loop: C11→C4→C11 [V].
F4 Remake branch: C11→C3(new linked case)→C9(cost) [–].
F5 Procure-to-stock: C8.4→C8.1→C4 [–].
F6 Breakdown: C12→C4(reroute) [–].
F7 Bill-to-cash: C10→C9→C7 [P] (FIN-1: case→invoice→payment live; dispatch C10 and
notifications C7 still missing, so the full chain is partial).
F8 Complaint: C7→C3/C11/C9 links [–].
