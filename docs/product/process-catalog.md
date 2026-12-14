# Business Process Catalog — Morvariz

How to read a stage: **Actor** (who) · **In** (mandatory M / optional O inputs) · **Pre** (entry
preconditions) · **Do** (operations/decisions) · **States** · **X** (errors/exceptions) · **Auth**
(permission + scope) · **Rec** (records kept) · **Next+gate** · **Fx** (notification/report/cost/stock
side-effects) · **Proof** (test proving it). All stages **[KNOWLEDGE]** (lab practice) except where
an M01 rule is cited; field-level must/optional for clinical items needs OQ-B02 validation.

## P0 Prescription submission (portal or phone/paper transcribed by intake)
- Actor: P-10 dentist (portal) or P-03 reception (transcription, marked as such).
- In (M): clinic+dental identity, patient opaque ref, tooth selection (FDI), work type, material,
  shade (system+code+method), required date; (O): photos/scans, bite info, stump shade, notes,
  rush flag, existing-prosthesis context. **[KNOWLEDGE: exact clinical option sets → OQ-B02/S1]**.
- Pre: sender belongs to an active clinic with a billing account in good standing (or COD terms).
- Do: create Case(Draft)+Order(Draft); completeness pre-score; duplicate check (same clinic+patient+teeth+open).
- States: Draft → Submitted. X: unknown sender, suspended clinic, duplicate suspected, file unreadable.
- Auth: `cases.create` (own clinic for portal; any-clinic for intake with tenant scope).
- Rec: full submission payload + channel + actor + timestamp; transcription flagged + original kept.
- Next+gate: P1 only when mandatory set present; else stays Draft with missing list.
- Fx: notify intake queue; report: intake funnel. Proof: incomplete submit → 422 + missing-field list.

## P1 Reception & completeness check
- Actor: P-03, SLA clock runs (org calendar).
- In: checklist result per work type (versioned), file integrity (readable, right kind).
- Pre: Submitted. Do: pass → IntakeReview accept path; fail → P2 with itemized list; obvious mismatch
  (e.g., bridge spanning missing abutment info) → technical query, never clinical judgment.
- States: Submitted → IntakeReview. X: contradictory info, unreadable scan, wrong clinic pricing terms.
- Auth: `cases.update`. Rec: checklist version + per-item pass/fail + actor/time.
- Next+gate: P2 (if gaps) or P3/P4 (if complete). Fx: clinic notified of gaps; SLA paused ONLY when waiting (P2).
- Proof: submit with missing shade → AwaitingInformation + exact missing list; SLA timestamps show pause window.

## P2 Missing-information loop
- Actor: clinic (portal) ⇄ intake. Pre: itemized gaps exist.
- Do: clinic uploads/answers → new minor version, SLA resumes; intake may narrow/extend the list.
- States: IntakeReview ⇄ AwaitingInformation. X: clinic silent past SLA → escalation task + nudge (no auto-reject
  **[ASSUMPTION: policy configurable → REQ]**); wrong files repeatedly → CS call logged.
- Auth: portal (own case) / `cases.update`. Rec: every round (who sent what, when); version history.
- Next+gate: back to P1-review only on NEW data. Fx: reminders; report: response-time per clinic.
- Proof: no-new-data resubmit stays put with warning; new scan bumps version + resumes SLA.

## P3 Technical review & planning estimate
- Actor: P-02/production lead. In: standard durations (catalog), current load, material availability view.
- Pre: complete file. Do: confirm work-type→workflow mapping, estimate completion date, flag material
  gaps (→ reservation intent), flag skill/equipment constraints.
- X: no published workflow for work type → Blocked + alert (never ad-hoc production); material below
  minimum → purchase-request proposal. Auth: `production.assign` (review), `procurement.request`.
- Rec: estimate basis (durations used, load snapshot ref) — estimates improve from actuals later.
- Next+gate: P4 (commercial) then P5. Fx: low-stock rule fires; report: estimation error over time.
- Proof: work type without published workflow cannot be accepted (Blocked + alert, not silent queue).

## P4 Quoting & commercial approval
- Actor: P-02/finance; clinic approves (portal) where terms require.
- In: price list version + clinic overrides + discounts within threshold (above → `pricing.approve`).
- Pre: estimate exists. Do: issue/refresh Quote (expirable); clinic accept/reject/negotiate.
- States: quote Draft → Sent → Accepted/Rejected/Expired. X: expired quote used → re-price, never honor silently;
  discount above threshold without approver → blocked.
- Auth: `finance.quote`, `pricing.approve`. Rec: quote versions + price basis (list version, overrides applied).
- Next+gate: P5 only on accepted, unexpired quote. Fx: notify clinic; report: quote→order conversion.
- Proof: confirm on expired quote → 422; historical quote reprint shows original prices after list change.

## P5 Case acceptance (the point of no return for history)
- Actor: intake lead (`cases.assign` + `orders.approve`, two-person where SoD configured).
- Pre: complete + accepted quote + active catalog items + workflow version bound + price/spec/tooth/clinic
  SNAPSHOTS written + idempotency key. Do: Case→Accepted, Order→Confirmed, instance created, reservations placed.
- X: double-accept race → single Order (409 + fresh state); missing workflow → Blocked.
- Rec: snapshot hash + actor pair + correlation id (one id threads the whole lifecycle).
- Next+gate: P6. Fx: `order.confirmed`, reservations, intake SLA stops, production SLA starts.
- Proof: concurrent accepts → exactly one Order; catalog edit next day leaves this order's prices/lines untouched.

## P6 Planning & assignment
- Actor: P-02. In: queue (dept/tech/due/clinic/priority), skills matrix, capacity plan, shift calendar,
  equipment status, material reservations.
- Pre: Accepted + instance exists. Do: sequence stages, assign owners (skill+capacity+workload match),
  set stage SLAs, note alternates (absence/breakdown plan).
- X: no skilled tech free before due → warn + options (overtime flag **[ASSUMPTION]**, split, renegotiate date
  via P3→P4 loop); equipment down → alternate work center (never silently queue behind dead equipment).
- Auth: `production.assign` (+dept scope). Rec: assignment history (who assigned whom, when, why override).
- Next+gate: P7 per stage. Fx: task creation, notifications to assignees, capacity consumption.
- Proof: assign to inactive/out-of-tenant/out-of-skill user → rejected; unassigned-but-due case surfaces on board.

## P7 Production execution
- Actor: assigned tech/designer; supervisor gates where configured.
- In: bound files/versions, materials (reserved→consumed), equipment, instructions.
- Pre: stage Queued + predecessors Done + materials available + equipment up (or approved workaround).
- Do: start/pause/resume/complete with time logging; handover notes; request help (reassign keeps history);
  partial completion only where the stage allows (e.g., multi-unit: per-unit progress **[KNOWLEDGE]**).
- States: per-stage Queued→Active→(Blocked⇄)→Exited; instance Running/Paused/Blocked.
- X: wrong files, material shortfall mid-stage (→ partial consume + backorder + replan), equipment fails
  mid-stage (→ downtime record + reroute, unit state preserved), tech absent (→ substitute with skill check).
- Auth: stage transition perm + assignment. Rec: entry/exit timestamps, actor, time entries, notes, equipment used.
- Next+gate: next stage or QC-gate; Blocked stages never auto-advance.
- Fx: consume events, downtime, delay predictions. Proof: DnD-style jump without guard/perm → 403 + no state change.

## P8 Design review cycle (digital/design cases)
- Actor: designer (submit) → dentist (portal approve) or internal reviewer.
- Pre: design revision + asset version exist. Do: request review → Approved / Rejected+reason / ChangesRequested;
  rejection-with-rework auto-creates rework task; resubmit = NEW version + NEW request (old decision stands).
- X: vague approval (no version) → 422; dentist sees internal-only version → impossible (partition);
  approval race with new upload → each binds its own version.
- Auth: `design.review` internal; `portal.approve` own-clinic only. Rec: decision(actor,time,reason,exact versions).
- Next+gate: production resumes only on Approved (or documented internal-approval path for non-customer designs).
- Fx: notifications both sides; report: approval cycles per case (rework signal).
- Proof: approve("latest") without version → rejected; post-approval file change creates new version, old intact.

## P9 QC inspection
- Actor: P-05. In: bound checklist version for the work type; evidence (photos/measurements).
- Pre: unit at QC-gate + linked stage history complete. Do: criterion-by-criterion pass/fail + evidence;
  critical fail → block + NCR; pass (or permitted override + reason + audit) → release.
- X: fail without evidence → rejected entry; override without `quality.override` → 403 + audit; small-sample
  defect-rate claims → report must show sample size.
- Auth: `quality.inspect`; override separate + audited. Rec: immutable inspection rows, NCR (severity/category),
  root cause, containment/CAPA where proportionate.
- Next+gate: P12 on pass/override; P10 on fail; P11 on remake decision.
- Fx: block events, NCR tasks, defect analytics. Proof: critical fail → dispatch impossible; edit of a decided
  inspection → rejected (new inspection row instead).

## P10 Rework loop (same unit, history preserved)
- Actor: tech (fix) → inspector (re-inspect). Pre: failed inspection + NCR open.
- Do: rework task (linked, with instructions from NCR) → fix → NEW inspection row → pass/fail again.
- X: second fail → escalate (supervisor review, possible P11); attempting to overwrite first result → impossible.
- Auth: task assignment + `quality.inspect`. Rec: rework records, cost/time accumulations, inspection chain.
- Next+gate: P9 (re-inspect) → P12. Fx: rework-rate KPI, delay re-prediction, clinic visibility stays "in quality".
- Proof: two inspections exist for one unit; original fail unchanged; path back targeted the right stage.

## P11 Remake branch (new unit, old unit kept)
- Actor: supervisor + finance (cost/liability split recorded, never inferred).
- Pre: failed beyond rework OR warranty/defect policy triggers **[ASSUMPTION: policy per lab → OQ-B04]**.
- Do: create LINKED case (new production run), reference original; cost split (lab/clinic/warranty) explicit;
  original unit retained/quarantined per policy.
- X: deleting original to "replace" → blocked (retention + refs); auto fault assignment → forbidden.
- Auth: remake approval perm + finance costing. Rec: link both ways, cost split, liability basis, approvals.
- Next+gate: new case enters at P5/P6 with priority flag. Fx: remake-rate KPI, cost postings, clinic notice.
- Proof: original case + results intact; new case carries link; cost split sums to total with named payers.

## P12 Packing & dispatch
- Actor: P-08. In: release-cleared case (QC pass/override), pack list, carrier/label data (minimal PII).
- Pre: ReadyForDispatch + (invoice or terms allowing ship-before-bill **[ASSUMPTION → OQ-B03]**).
- Do: verify items vs order lines, pack, label, dispatch (carrier handoff + tracking), partial shipment only
  where product policy allows.
- X: QC-blocked case presented → guard rejects; short pack (missing unit) → blocked with variance flow;
  label with excess personal data → minimized by template rule.
- Auth: `shipping.dispatch`. Rec: package contents, carrier ref, tracking, timestamps, actor.
- Next+gate: P13. Fx: dispatch event, due-date clock for finance, tracking notification.
- Proof: dispatch of quality-blocked case → 403; partial pack outside policy → rejected.

## P13 Delivery & POD (+ failures)
- Actor: carrier webhook / shipping op. Pre: dispatched.
- Do: POD (signer, time, evidence) → Delivered; failed attempt → reason + retry plan; damage → claim path + photos.
- X: duplicate carrier webhook ×N → single POD (idempotency); damage → linked claim + optional P11 evaluation;
  return → receive-back flow with condition check.
- Auth: `shipping.confirm`; webhook signed + replay-protected. Rec: POD/attempts/claims/returns.
- Next+gate: P14 (billing clock). Fx: delivery notification; damage claim tasks; return stock moves where applicable.
- Proof: triple webhook → one POD + two dedupe receipts; transit status never recorded as Delivered without POD.

## P14 Invoicing & settlement
- Actor: P-07 (+ clinic portal for pay/view). Pre: delivered (or terms-allowed earlier billing).
- Do: issue invoice FROM order snapshots (never live catalog); partial/over payments; allocations per policy;
  credit notes for corrections (issued docs immutable); refunds via separate approval; dunning reminders.
- X: duplicate payment event → single allocation; edit of issued invoice → rejected (credit path);
  post-delivery price dispute → credit-note workflow with reason + approval, never silent edit.
- Auth: `finance.invoice.issue/record/allocate/credit/refund` (separated). Rec: full money trail + provider event ids.
- Next+gate: Paid → case Closed (or terms-allowed close). Fx: balance updates, aging, collection tasks.
- Proof: change catalog → old invoice reprint identical; duplicate webhook → balances unchanged; overpayment
  follows configured policy (hold-as-credit default **[ASSUMPTION → OQ-B03]**).

## P15 Post-delivery: complaints, warranty, analysis
- Actor: P-09 + QC + finance. In: complaint linked to case/order/shipment/invoice; severity + SLA.
- Pre: delivered/closed case. Do: triage → reproduce/verify → NCR/CAPA where systemic → remedy (rework/remake/
  credit) with approvals → respond + close with reason.
- X: complaint about clinical outcome (fit/comfort in mouth) → lab remedies the WORKPIECE per policy, never
  diagnoses; recurring pattern → CAPA + catalog/checklist review.
- Auth: `support.manage`; remedy approvals per kind. Rec: ticket thread (visibility-partitioned), links, SLA times.
- Next+gate: remedy flows (P10/P11/P14-credit). Fx: complaint KPIs, clinic scorecard, CAPA triggers.
- Proof: complaint links resolve to the exact case version + invoice; pattern report cites sample sizes.

## Supporting flows
- **S1 Procure-to-stock:** below-minimum event → request → approve → PO → partial/full receipt → discrepancy/
  return → ledger + lot creation. Pre: approvals; X: over-receipt, QC-held lots (blocked from consume until cleared).
- **S2 Breakdown:** down report → downtime window → affected instances listed → reroute proposals → resume;
  delay causes attributed to equipment for reporting (no blame inference beyond the record).
- **S3 Retention/purge:** age + no-open-refs + authorized + audited + legal-hold gate; dry-run report first.
- **S4 Staff exit:** user deactivated → open tasks/cases reassigned (explicit, supervisor-confirmed) → history
  keeps original actor; last-owner rule enforced. **[NEW vs M01: exit handover flow → REQ]**.
- **S5 Customer deactivation with active orders:** blocked until orders closed/transferred + balance settled plan;
  history + snapshots keep the clinic identity. **[NEW vs M01 → REQ]**.
- **S6 Notification/provider outage:** honest `failed` states, bounded retries, dead-letter, NO fake delivered.
- **S7 Crash recovery:** relay/runner resume with idempotency; wrong-tenant job never runs; evidence in tests.
