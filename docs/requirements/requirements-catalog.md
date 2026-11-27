# Requirements Catalog — Morvariz

Testable requirements with unique IDs. Priority: **Must** (v1 without it is not a lab system) ·
**Should** (v1 expected, phased) · **Could** (slice-gated) · **Won't-v1** (explicit out).
Src: **[R]** M01 rule/code exists · **[K]** lab knowledge (validate before locking) · **[A]** assumption.
Acceptance = observable behavior + the test that proves it (E2E refs → `end-to-end-scenarios.md`).

## R-ORG Organization & people
| ID | Requirement | Pri | Src | Deps | Acceptance |
|---|---|---|---|---|---|
| REQ-ORG-01 | Suspended org blocks writes but keeps scoped reads + audit visible | Must | R | INV-001 | write→policy-block code; read own data OK (S4) |
| REQ-ORG-02 | Removing last active owner is rejected, concurrency-safe | Must | R | INV-021 | parallel removes → one 409, owner intact |
| REQ-ORG-03 | Staff exit reassigns open tasks/cases with supervisor confirm; history keeps actor | Must | K | S4 | zero ownerless items; original actor preserved |
| REQ-ORG-04 | Shifts, calendars, holidays drive SLA math per branch | Should | K | SM-3 | holiday pause reflected in breach timestamps |
| REQ-ORG-05 | Skills matrix gates assignment + substitution | Should | K | P6 | unskilled assign → rejected |
| REQ-ORG-06 | Per-lab settings (timezone, defaults, policies) configurable, never hardcoded | Must | R | INV-016 | second org, different TZ, correct SLA |

## R-CRM Clinics & customers
| ID | Requirement | Pri | Src | Deps | Acceptance |
|---|---|---|---|---|---|
| REQ-CRM-01 | Clinic CRUD + multi-dentist + contacts with consent/preferences | Must | R | — | portal roster matches; opt-out honored |
| REQ-CRM-02 | Clinic-specific pricing + discounts + payment terms attach to quotes | Must | R | REQ-PRC-02 | quote shows basis (list+override) |
| REQ-CRM-03 | Clinic scorecard: orders, late %, remakes, response time, balance | Should | K | REP | numbers reconcile to case/invoice tables |
| REQ-CRM-04 | Deactivate-with-open-orders blocked until closure/transfer + settlement plan | Must | K | S5 | blocker list returned; history intact |
| REQ-CRM-05 | Support tickets + complaints linked to case/order/shipment/invoice with SLA | Should | R | P15 | link traversal + SLA breach escalation |

## R-CASE Cases & orders
| ID | Requirement | Pri | Src | Deps | Acceptance |
|---|---|---|---|---|---|
| REQ-CSE-01 | Portal/internal order creation with per-work-type mandatory validation | Must | R | P0/P1 | missing shade → 422 + item list (S1) |
| REQ-CSE-02 | Multi-line orders; independent teeth/specs per line | Must | K | S1 | bridge + crown lines coexist correctly |
| REQ-CSE-03 | Duplicate suspicion (clinic+patient+teeth+open) warns, never auto-merges | Should | K | P0 | warning shown; both kept |
| REQ-CSE-04 | Accept writes price/spec/tooth/clinic snapshots + binds workflow version | Must | R | INV-005 | post-accept catalog change → order untouched (S1) |
| REQ-CSE-05 | Post-accept change = controlled revision + re-approval (diff recorded) | Must | R | SM-2 | diff view; old revision immutable |
| REQ-CSE-06 | Per-line cancel with compensation preview (release/credit) | Should | K | S5 | ledger release pair exists |
| REQ-CSE-07 | Due-date change is a revision (actor+reason+notice), never a silent edit | Must | K | S4 | revision row + clinic notice |
| REQ-CSE-08 | Rush flag flows to pricing weight + planning priority | Should | K | C1.4 | rush order prices + schedules first |
| REQ-CSE-09 | Patient ref opaque-only; clinical diagnosis fields forbidden in v1 | Must | R | INV-010 | national-ID submit → rejected |

## R-PRC Catalog & pricing
| ID | Requirement | Pri | Src | Deps | Acceptance |
|---|---|---|---|---|---|
| REQ-PRC-01 | Work-type catalog + versioned option schemas (material/shade/method sets) | Must | R | OQ-S1 | new schema version; old orders unaffected |
| REQ-PRC-02 | Effective-dated lists + clinic overrides; single active window enforced | Must | R | INV-006 | overlap → rejected (S1) |
| REQ-PRC-03 | Discount thresholds route to `pricing.approve` | Should | R | P4 | over-threshold without approver → blocked |
| REQ-PRC-04 | Retire (never delete) referenced items; history immune | Must | R | INV-017 | retired item; old quotes reprint same |

## R-FILE Files & CAD
| ID | Requirement | Pri | Src | Deps | Acceptance |
|---|---|---|---|---|---|
| REQ-FLE-01 | Byte store + metadata/versions/hash; new version = new row | Must | R | INV-017 | overwrite attempt → new version |
| REQ-FLE-02 | Scan gate: no download before pass; short authorized grants; access logged | Must | R | INV-008 | premature link → 403 (S7) |
| REQ-FLE-03 | Hostile names neutralized; sniffed types; CAD bytes untrusted | Must | R | INV-018 | traversal/polyglot → quarantined |
| REQ-FLE-04 | Retention purge only after ref-check + audit (+hold gate) | Must | R | INV-019 | purge-with-NCR → blocked w/ reasons (S7) |
| REQ-FLE-05 | Large upload resumable/progress where justified by measured need | Could | A | — | evidence-gated, not v1 default |

## R-WKF Workflow & production
| ID | Requirement | Pri | Src | Deps | Acceptance |
|---|---|---|---|---|---|
| REQ-WKF-01 | Definitions→immutable versions→instances; old instances keep version | Must | R | INV-017 | publish v2; v1 instances unchanged |
| REQ-WKF-02 | Transitions check guard+permission server-side; DnD is just a request | Must | R | INV-003 | forged jump → 403, no move (S2) |
| REQ-WKF-03 | Planning board (dept/tech/due/clinic/priority) + capacity vs load | Must | K | P6 | overloaded day flagged with options |
| REQ-WKF-04 | Assignment by skill/capacity/workload; substitution skill-checked | Must | K | REQ-ORG-05 | bad assign → rejected (S2) |
| REQ-WKF-05 | Holds with reason; SLA pauses/resumes with stamps | Must | R | SM-1/3 | hold audit shows windows |
| REQ-WKF-06 | Breakdown reroute proposal; units never queued behind dead equipment silently | Should | K | S2 | reroute keeps history (S6) |
| REQ-WKF-07 | Time logging per stage/unit feeds estimation error tracking | Should | K | P7 | estimate-vs-actual report moves |
| REQ-WKF-08 | Duplicate stage events never double-transition (idempotent) | Must | R | INV-012 | redelivery → single exit |

## R-TSK Tasks & meetings
| ID | Requirement | Pri | Src | Deps | Acceptance |
|---|---|---|---|---|---|
| REQ-TSK-01 | Tasks with deps (cycle-checked), checklists, attachments-by-ref, comments | Must | R | SM-4 | cycle create → rejected |
| REQ-TSK-02 | Meetings: agenda/minutes/decisions/attendance; action items task-linked | Should | R | — | overdue action escalates |
| REQ-TSK-03 | Rejection-with-rework auto-creates linked rework task | Must | R | SM-5 | link present, no orphan |

## R-DSN Design approvals
| ID | Requirement | Pri | Src | Deps | Acceptance |
|---|---|---|---|---|---|
| REQ-DSN-01 | Every decision binds exact design revision + asset version | Must | R | INV-009 | vague approve → 422 (S7) |
| REQ-DSN-02 | Internal/customer conversation partition enforced in API, not UI | Must | R | portal rule | dentist cannot fetch internal notes (S10) |
| REQ-DSN-03 | Resubmit creates new version+request; old decision stands | Must | R | SM-5 | v3 approve + v2 history intact (S7) |

## R-QLT Quality & CAPA
| ID | Requirement | Pri | Src | Deps | Acceptance |
|---|---|---|---|---|---|
| REQ-QLT-01 | Versioned checklists per work type; criterion results + evidence | Must | R | SM-6 | fail-without-evidence rejected |
| REQ-QLT-02 | Critical fail blocks advance; only audited `quality.override` unblocks | Must | R | INV-007 | dispatch attempt → 403 (S3) |
| REQ-QLT-03 | Inspections immutable; re-inspection = new row; NCR→CAPA→verify chain | Must | R | P9/P10 | original fail unchanged (S3) |
| REQ-QLT-04 | Remake = linked new case; cost/liability recorded, fault never inferred | Must | R | P11 | split sums; link both ways (S3) |
| REQ-QLT-05 | Defect/remake analytics carry sample sizes; small-sample claims qualified | Should | R | REP | report shows n= before % |

## R-INV Inventory & procurement
| ID | Requirement | Pri | Src | Deps | Acceptance |
|---|---|---|---|---|---|
| REQ-INV-01 | Append-only ledger; balance derived; no direct balance edits | Must | R | INV-013 | direct edit impossible by API |
| REQ-INV-02 | Reserve→consume/release per case; race serializes with single winner | Must | R | INV-013 | concurrent consume → one insufficient |
| REQ-INV-03 | Lots/expiry + case↔lot traceability both directions | Must | R | P7 | lot → case list; case → lots |
| REQ-INV-04 | Below-minimum/expiry alerts → purchase-request proposal | Should | R | S1 | rule fires once per breach window |
| REQ-INV-05 | PO flow with approvals, partial receipts, discrepancy/return handling | Should | R | SM-8 | over-receipt → discrepancy, not silent |
| REQ-INV-06 | Waste/scrap logged with reason; adjustments audited with reason | Must | K | — | reasonless adjust → rejected |
| REQ-INV-07 | Material costing method documented per material (e.g., average) **[A: default average-cost]** | Should | A | REP | margin report cites method |

## R-EQP Equipment
| ID | Requirement | Pri | Src | Deps | Acceptance |
|---|---|---|---|---|---|
| REQ-EQP-01 | Registry (model/serial/location/status) + schedules + work orders | Should | R | — | overdue maintenance listed |
| REQ-EQP-02 | Downtime windows link to affected instances + delay attribution | Should | K | S2 | delay report cites equipment |
| REQ-EQP-03 | Calibration tracking where applicable **[SPECIALIST thresholds]** | Could | S | OQ-S6 | due list per regime |

## R-FIN Finance
| ID | Requirement | Pri | Src | Deps | Acceptance |
|---|---|---|---|---|---|
| REQ-FIN-01 | Invoice from order snapshots; issued docs immutable; corrections via credit notes | Must | R | INV-005/014 | reprint identical; edit → rejected (S5) |
| REQ-FIN-02 | Partial/over payments; allocation policy; provider-event idempotency | Must | R | INV-012 | duplicate webhook → single allocation |
| REQ-FIN-03 | Balances, credit limits, aging, dunning **[A: limits enforced soft→hard per terms → OQ-B03]** | Should | A | P14 | over-limit order → warn/block per terms |
| REQ-FIN-04 | Refunds via separate approval; overpayment default hold-as-credit + notice | Should | A | SM-7 | policy path evidenced |
| REQ-FIN-05 | Tax/currency/rounding configurable; NO compliance claims without assessment | Must | R | OQ-S5 | jurisdiction switch changes math only |

## R-SHP Shipping
| ID | Requirement | Pri | Src | Deps | Acceptance |
|---|---|---|---|---|---|
| REQ-SHP-01 | Pack-verify vs order lines; labels with minimal data; dispatch records | Must | R | P12 | short pack → blocked |
| REQ-SHP-02 | Signed idempotent webhooks; POD required for Delivered; duplicate→dedupe | Must | R | INV-012/020 | triple webhook → one POD (S6) |
| REQ-SHP-03 | Damage/claim/return flows linked to case + optional remake evaluation | Should | R | P13 | claim carries photos + disposition |
| REQ-SHP-04 | Partial shipment only inside product policy | Should | R | P12 | outside policy → rejected (S5) |

## R-NTF Notifications & communication
| ID | Requirement | Pri | Src | Deps | Acceptance |
|---|---|---|---|---|---|
| REQ-NTF-01 | Templates + locale + preferences/opt-out; per-user quiet rules | Should | R | — | opt-out stops non-critical |
| REQ-NTF-02 | Honest states (queued/sent/delivered/failed); bounded retry + dead-letter | Must | R | INV-020 | outage → failed, never fake (S9) |
| REQ-NTF-03 | Idempotent triggers: one user-visible message per business event | Must | R | INV-012 | duplicate trigger → single message |

## R-AUT/R-AI Automation & AI
| ID | Requirement | Pri | Src | Deps | Acceptance |
|---|---|---|---|---|---|
| REQ-AUT-01 | Rules (trigger/condition/action) versioned + dry-run + history + loop-breaker | Should | R | INV-024 | loop auto-pauses with alert |
| REQ-AUT-02 | Approval gates for finance/sensitive/external effects; least-privilege run | Must | R | INV-024 | gate skipped → blocked + audit |
| REQ-AI-01 | Scoped retrieval + redaction before provider; budget/quota enforced | Must | R | INV-025 | cross-tenant retrieval impossible |
| REQ-AI-02 | Writes are proposals; sensitive execution needs `ai.approve-actions` | Must | R | INV-025 | unapproved write never executes |
| REQ-AI-03 | Injection screening on files/messages; eval suites (leak/inject/hallucinate) | Must | R | INV-025 | poisoned file → quarantined, no tool run |
| REQ-AI-04 | No clinical advice/diagnosis; ops summaries only, evidence-linked **[SPECIALIST]** | Must | S | OQ-S7 | red-line review signed |

## R-REP Reporting
| ID | Requirement | Pri | Src | Deps | Acceptance |
|---|---|---|---|---|---|
| REQ-REP-01 | KPI dictionary with formula+source+window+limits (see reporting-catalog) | Must | R | — | every dashboard number cites entry |
| REQ-REP-02 | Permission-aware queries; exports licensed + formula-safe; large = async | Must | R | INV-022 | foreign-scope export → denied+audit |
| REQ-REP-03 | Per-endpoint row/time budgets; over-budget → async job | Should | R | ADR-0019 | slow report degrades gracefully |

## R-PLT Platform (SaaS/integration/ops)
| ID | Requirement | Pri | Src | Deps | Acceptance |
|---|---|---|---|---|---|
| REQ-PLT-01 | Tenant provisioning + plans/trials/quotas enforced server-side | Should | R | SM-11 | quota bypass attempt → blocked |
| REQ-PLT-02 | Scoped API credentials + rotation/revocation; signed webhooks + replay guard | Should | R | — | rotated key kills old auth |
| REQ-PLT-03 | Import/export with dry-run + error report + rollback plan | Should | R | — | destructive import needs dry-run |
| REQ-PLT-04 | Audit append-only with redaction; tamper-evident reads | Must | R | INV-004 | direct edit impossible via API |
| REQ-PLT-05 | Backup/restore drilled (DB + file store) with checksums | Must | R | M23/M25 | timed restore passes |

## R-SEC Security & privacy (detail: security-requirements.md)
| ID | Requirement | Pri | Src | Deps | Acceptance |
|---|---|---|---|---|---|
| REQ-SEC-01 | 4-layer tenant isolation incl. jobs/cache/files/events/exports | Must | R | INV-001 | IDOR matrix green (S10) |
| REQ-SEC-02 | Default-deny + server-side guards + SoD pairs | Must | R | INV-003 | escalation → 403 + audit (S10) |
| REQ-SEC-03 | Portal blindness: own-clinic data only, internal content unreachable | Must | R | portal rule | cross-clinic fetch → 404-blind (S10) |
| REQ-SEC-04 | Concurrency conflicts → 409 + fresh state, never lost update | Must | R | INV-011 | parallel edits → one winner |
| REQ-SEC-05 | Retention with ref-check + holds; secrets never in repo/logs | Must | R | INV-019 | purge-with-refs blocked; secret scan clean |

**Won't-v1 (explicit):** chairside/clinic mgmt, GL accounting, CAD algorithms/rendering, hardware telemetry
without integration, OIDC SSO (boundary ready), Kafka/broker, clinical AI advice, compliance certifications.
