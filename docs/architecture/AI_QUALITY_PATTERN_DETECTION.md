# AI Quality Pattern Detection (MP26)

Status: implemented and verified as a deterministic, evidence-based quality
analytics layer. No generative AI provider, trained classifier, or clinical
model exists in this deployment. Every rate is calculated by backend code and
every displayed pattern is linked to recorded quality records.

## 1. Verified quality semantics

| Concept | Actual implementation | Analytical consequence |
| --- | --- | --- |
| Inspection | `QualityInspection` verdict `Pass`/`Fail`, append-only, accepted-case only, optional task and stamped template revision | A failed inspection is one incident; several failed observations do **not** create several failed inspections |
| Observation | `InspectionObservation` with free-text `Item`, verbatim value, optional reference, `Result` Pass/Fail/Info/null | Item analysis groups by recorded text, not by a template criterion identifier |
| Template revision | `QualityTemplateRevision` immutable; inspection stores `TemplateId` + `TemplateRevisionNumber` | Revisions are segmented; no silent remapping to newer definitions |
| Nonconformance | `Nonconformance` grounds in a **failed** inspection; category/title/description are free text; optional task, operation, equipment, material movement, evidence | NCR recurrence is textual; same category does not imply same root cause |
| Rework | `ProductionTask.Kind = Rework`, optional `SourceInspectionId`; NCR links via `ReworkTaskId` | Only explicit rework tasks count; repeat inspections and edits are not rework |
| Hold | `QualityHold` scoped to Case/Task/Asset/Shipment; explicit release with note | Holds are shown as authoritative records; analytics never releases them |
| Investigation | `QualityInvestigation` linked to NCR; cause text + `CauseStatus` Unknown/Possible/Confirmed | Human-recorded cause is distinct from statistical association |
| Corrective action | `CorrectiveAction` linked to investigation; status Open/Completed/Verified/Closed | Linkable as existing CAPA records; no parallel CAPA system |
| Segregation of duties | Existing quality/NCR/action permissions and transitions | Insight review cannot close an NCR, release a hold, or bypass approval |

**Important limitation:** `InspectionObservation.Item` is free text and is not a
template criterion identifier. Criterion-level analytics therefore means
“recorded observation item”, not “verified template checklist criterion”.

## 2. Implemented capabilities

1. Quality overview: inspections, pass/fail, failed proportion with Wilson 95%
   interval, NCR counts, rework tasks/cases, active holds, observation coverage.
2. Observation-item recurrence, segmented by stamped template revision.
3. NCR recurrence by free-text category, with distinct cases, linked
   operations, open count, rework/equipment/material linkage.
4. Rework patterns by linked NCR category or “Unlinked rework”.
5. Workcell-associated findings via the explicit
   task→operation→equipment→workcell chain.
6. Equipment-associated NCRs with operation exposure and NCR/operation ratio.
7. Material-lot associations through explicit NCR material-movement links.
8. Template-revision comparison of failed-inspection proportions.
9. Weekly trend of inspections, failed inspections, NCRs and rework.
10. 28-day vs prior-28-day comparison with rate ratio and Katz log interval.
11. P-chart eligibility and 3-sigma limits when requirements are met.
12. Pareto-style category distributions (NCR, observation item, rework).
13. Evidence-backed insight list and human review lifecycle.
14. Data-coverage and limitation reporting.
15. Typed Copilot tool over the same service.
16. Bilingual/RTL Quality Intelligence Center.

## 3. Metric formulas

- Failed-inspection proportion = failed inspections / (passed + failed).
- Observation-item failure proportion = observations with `Result=Fail` /
  observations with `Result` Pass or Fail for the same normalized item and
  stamped revision.
- Affected cases = distinct cases with at least one failed occurrence in the
  pattern (failed observation item or failed workcell-associated inspection);
  the applicable-inspection denominator is reported separately.
- NCR recurrence = distinct NCR rows sharing normalized free-text category.
- Rework rate (operational indicator) = explicit rework tasks / completed
  operations in the same window. Units differ and are labelled.
- Workcell failed proportion = failed associated inspections / associated
  inspections with a complete workcell chain.
- Equipment NCR/operation ratio = NCRs explicitly linked to equipment /
  operations using that equipment. Units differ and raw counts are shown.
- Material-lot association = NCRs linked through `MaterialMovementId`; no
  exposure denominator is available, so no material defect rate is displayed.
- Weekly failure rate = weekly failed / weekly inspected (undefined if n=0).
- P-chart: p̄ = total failed / total inspected; σ = √(p̄(1−p̄)/n); limits
  p̄ ± 3σ; only weeks with n ≥ 10 and at least 8 such weeks are eligible.

Recurrence detection floors: 3 occurrences, 2 affected cases, and 10 applicable
records. These are **analytical sensitivity floors**, not quality standards.

## 4. Statistics

- Wilson score 95% interval for every displayed proportion.
- Katz log-normal 95% interval for rate ratios.
- P-chart only for attribute proportions with explicit weekly denominators.
- No p-values are attached to free-text categories; multiple comparisons are
  not turned into automatic alerts.
- No specification, clinical, or regulatory limit is generated.

## 5. Insight lifecycle

Computed insights use a stable key:

`kind + normalized scope + template revision (when applicable)`

- Insights are recalculated on demand; source records are not copied.
- Human review is persisted in `quality.QualityInsights` (M101).
- States: `Reviewed`, `Investigating`, `Dismissed`. “New” is implicit.
- Dismissal requires a reason of at least 3 characters.
- Linked NCR/action IDs are validated in the same organization.
- Recalculation updates last-seen evidence but preserves state, note, and links.
- Race conditions return 409; review is audited.
- Reviewing or dismissing an insight changes **no** inspection, NCR, hold,
  rework task, corrective action, or case.

Evidence JSON stores bounded source references, counts, denominator, rate,
method version and observation window.

## 6. API

All routes are under `/api/v1/orgs/{orgId}/quality-intelligence` and require the
authenticated membership’s `OrgId` to match the route.

| Method | Path | Permission | Purpose |
| --- | --- | --- | --- |
| GET | `/report?days=90` | `quality.read` | Full typed report and computed insights |
| GET | `/metrics` | `quality.read` | Metric definitions with formulas |
| POST | `/insights/review` | `quality.inspect` | Persist human review state/note/links |

Only implemented functionality is exposed. There is no arbitrary query formula,
no hold release, and no NCR closure endpoint.

## 7. Security and privacy

- Every store query is pinned to `OrgId`; no cross-tenant rows are loaded.
- Cross-tenant review is rejected and no insight row is created.
- Patient identifiers are never used in analytics or evidence labels.
- No employee ranking, efficiency, or blame metric exists.
- Workcell association is an operational chain, not an employee score.
- Suspended organizations cannot write insight reviews.
- NCR/hold/rework/inspection permissions remain authoritative.
- Evidence links re-check authorization when the user opens the source record.
- No external model receives quality text.

## 8. Frontend

Route `/org/{orgId}/quality-intelligence`, integrated under Digital Lab in the
existing navigation.

Tabs: Overview, Patterns, Inspections, Nonconformances, Rework, Relationships,
Trends and variation, Investigation, Data quality.

The page uses the existing design system, supports English/Persian/Arabic/German,
mobile, and RTL. Historical/statistical content is presented with explicit units,
denominators, sample sizes, intervals, and limitation text.

## 9. Copilot

`CopilotQualityPatternTool` uses the same `QualityPatternService`:

- Intent: quality-pattern questions, routed before generic quality status.
- Returns structured facts, sources, and limitations.
- Never calculates rates from narrative text.
- Provider remains the deterministic local engine; no external LLM exists.

## 10. Persistence

Migration `M101_QualityIntelligence` adds `quality.QualityInsights` only:

- unique `(OrgId, InsightKey)`;
- review state, note, linked NCR/action, evidence snapshot, method version;
- first/last detected, updater, timestamps, RowVersion;
- tenant query filter;
- no mutation of source quality tables.

## 11. Known limitations

1. No trained classifier or generative model; all analytics are deterministic.
2. Observation items are free text, not template criterion IDs.
3. NCR categories/rework reasons are free text and spelling variants are not
   merged.
4. Severity is not present on NCRs and is not invented.
5. NCRs have a linear lifecycle and no reopen event; “reopened NCR” analytics is
   not available.
6. Rework reasons are not structured; category comes from linked NCR only.
7. Material lot exposure denominator is unavailable; only raw linked NCR counts
   and movement counts are shown.
8. Equipment NCR/operation units differ; no equipment defect-rate claim.
9. No business calendar or shift conversion; weeks are UTC Monday-based.
10. P-chart requires ≥8 eligible weeks; otherwise it is explicitly unavailable.
11. Recurrence floors are sensitivity settings, not quality targets.
12. Historical reconstruction is limited to current persisted records; missing
    events are not invented.
13. No automatic drift alerts, notification spam, or retraining.
14. No causal or clinical conclusion is produced.

## 12. Verification

See `docs/evidence/quality-intelligence/README.md`.
