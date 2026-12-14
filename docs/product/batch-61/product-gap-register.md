# Product Gap Register (Confirmed Issues Only — No Invention)

No P0 or P1 defects found in this batch. The single Batch 57 P1 (AddNoteAsync suspension bypass) was fixed + regression-tested then; re-verified green in the Batch 61 re-run.

## INFORMATIONAL (verified, no action required)
- G-01 CatalogItemDetail: header comment claims name/specs/pricing edits, form edits name only (PUT sends unchanged fields). Cosmetic doc-code mismatch; behavior correct (read-only price display + name edit work). Fix: one-line comment correction in a future touch.
- G-02 Portal 200-cap metrics: summary capped at 200 rows; orgs with >200 active cases undercount dashboard metrics (totals correct). Fix options: per-status pageSize=1 totals (HomePage pattern) or an explicit cap note. Cosmetic-functional; no wrong action results.
- G-03 ClinicDetail edit discoverability + native override select + statement CSV without formula guard + weak related-link target. All functional; polish-level.
- G-04 `UX_Organization_Name` global uniqueness: cross-org same-name 409 (display-label constraint; identity unaffected).
- G-05 Test-DB orphan tables (M44–M59 removed chain): harmless (unmapped, Respawn-excluded). DBA decision documented.
- G-06 Batch 58 Kestrel standalone authed-401 anomaly: unexplained, contradicted by ApiFactory wire coverage + in-process verification. Filed follow-up; NOT a product defect finding.

## Explicitly NOT gaps (verified present/correct)
Clinical thresholds, material specs, manufacturing tolerances, regulatory rules: none invented anywhere; no place requires them today. Notifications/SaaS/automation/externals/integrations/AI-UI: absent by scope with no dead controls implying them (verified). No hidden dead ends, fake data, or bypass-requiring workflows found across all 17 workflows.
