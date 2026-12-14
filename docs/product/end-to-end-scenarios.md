# End-to-End Scenarios — Morvariz

Each scenario: narrative → stage path → expected system behavior → proving test.
Covers all 20 hidden-need situations from the discovery brief (§4). Labels as in vision-scope.md.

## S1 Full happy path + price immunity (covers §4: multi-item order, price change with open orders)
Narrative: clinic orders a 3-unit bridge (26–28) + a single crown (15) with scans, shade A2/3D-Master,
due in 7 days. Next day the price list changes.
Path: P0→P1→P3→P4→P5→P6→P7→P8→P9→P12→P13→P14→Closed.
Behavior: two order lines with independent teeth/specs; snapshots at P5; new price list does NOT touch
this order or its invoice; one correlation id threads all events.
Proof: reprint invoice after list change → identical; event log shares one correlation id; per-line teeth correct.

## S2 Split work + handover (covers: split across technicians, transfer between centers)
Narrative: bridge framework milled in Center-A, ceramics in Center-B; ceramist falls ill mid-stage.
Path: P6(assignments per unit/stage)→P7→handover→P7→P9.
Behavior: per-unit/stage ownership, handover note + history, substitute skill-checked, cross-center move
keeps one case identity + full trail; department scope enforced on each transition.
Proof: unskilled/out-of-scope substitute rejected; history shows both owners with timestamps; single case id throughout.

## S3 Rework spiral → remake (covers: QC reject + multi-stage rework, remake without deleting)
Narrative: crown fails margin twice (rework ×2 with new inspections), then remake approved with 70/30 split.
Path: P9→P10→P9→P10→P9→P11→(new case P5→…→P14) with link.
Behavior: three inspection rows, original fail immutable; remake links both ways; cost split explicit;
original unit quarantined, never deleted; remake-rate + cost KPIs move.
Proof: original results unchanged; link traverses both directions; split sums with named payers.

## S4 Transfers & holds (covers: inter-branch transfer, post-start due change, discontinued customer path)
Narrative: case moves Branch-1→Branch-2 (capacity), due date extends +2 days with clinic consent,
then the clinic is deactivated while a sibling order is still open.
Path: P6(transfer)→P3/P4(estimate+re-quote if policy)→P5-note→S5(deactivation blocked until plan).
Behavior: transfer preserves versions/history; due change is a controlled revision (actor+reason+notice),
not a field edit; deactivation with open orders blocked pending closure/transfer + settlement plan.
Proof: version/revision rows for each change; deactivation attempt → blocked with blocker list.

## S5 Commercial exceptions (covers: incomplete/contradictory info, cancel-after-reserve, partial delivery, money dispute)
Narrative: order arrives with shade missing + contradictory stump info; clinic cancels one line AFTER
material reservation; remaining line ships partial; clinic disputes a surcharge post-delivery.
Path: P1→P2→(cancel line: release reservation, credit path preview)→P12(partial per policy)→P13→P14(dispute→credit note).
Behavior: per-line cancel with compensation preview; reservations released + ledger shows release;
partial only inside product policy; dispute never edits the invoice — credit-note workflow with approval.
Proof: ledger reserve→release pair; partial outside policy rejected; invoice reprint unchanged; credit linked.

## S6 Production resilience (covers: mid-production breakdown, crash rerun, recovery)
Narrative: furnace dies mid-sintering; app host restarts during relay dispatch; runner crashes mid-job.
Path: P7→S2(reroute)→resume; relay/runner resume→idempotent completion.
Behavior: downtime window + affected instances listed + reroutes proposed; unit state preserved;
redelivered events/jobs complete exactly once (dedupe keys); wrong-tenant job never runs.
Proof: kill-mid-publish/kill-mid-job tests → single effect; reroute keeps stage history continuous.

## S7 File & design adversity (covers: lost/corrupt file, multi-version design rejection)
Narrative: scan upload corrupt; design rejected 3 times (v1→v2→v3), v3 approved; v2 file purged years later.
Path: P0(corrupt→quarantine+notice)→P8×3→approve(v3)→S3 purge attempt blocked (open refs) → purge when free.
Behavior: corrupt bytes never enter `Available`; each decision binds its version; silent overwrite impossible;
purge requires ref-check + audit + hold gate; download always authorized + short-lived.
Proof: premature-download 403; approval-without-version 422; purge-with-open-NCR blocked with reasons.

## S8 People & customer lifecycle (covers: staff exit, customer deactivation)
Narrative: senior ceramist resigns with 6 open tasks; clinic Alpha deactivates with 2 open orders + balance.
Path: S4 (deactivate→reassign with supervisor confirm→history keeps actor) + S5 (block→plan→close/transfer→settle).
Behavior: no orphan tasks; last-owner rule holds under concurrency; clinic identity preserved in snapshots;
new intake for deactivated clinic blocked; balance has a settlement plan, not a silent write-off.
Proof: post-exit board has zero ownerless tasks; deactivation attempt lists blockers; snapshots keep clinic.

## S9 Outage honesty (covers: notification/integration outage, provider failure)
Narrative: SMS provider down during a delay wave; carrier webhook endpoint flaps; AI provider times out.
Path: S6/S7 per subsystem.
Behavior: `failed` (never fake `delivered`/`sent`); bounded retries + dead-letter + alert; webhooks deduped
on recovery; automation rules pause on loop; AI degrades with disclaimer, never fabricates.
Proof: outage injection → honest states + single user-visible message after recovery + DL visibility.

## S10 Adversarial & concurrent use (covers: unauthorized access, concurrent edits)
Narrative: tenant-A user guesses tenant-B case/file/report/export URLs; dentist opens another clinic's invoice;
two managers edit one role; two intake leads accept one case; shipper forges QC release.
Path: every guarded transition + IDOR matrix.
Behavior: 404-blind (no existence leak), 403 + audit on escalation, 409 + fresh state on races, single Order,
no double allocation, no privilege via rename, portal blindness total.
Proof: 20-acceptance-scenario matrix green (API/file/report/export/job × roles × tenants).
