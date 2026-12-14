# Phase 35 — Quality metrics

## Reused existing metrics

`GET /api/v1/orgs/{orgId}/quality/metrics?days=30` returns metrics with explicit
basis, window and exclusions:

- inspections total/pass/fail/fail-rate (capped recent inspection window);
- open NCR count and by-status;
- rework task total;
- inspections with observations lacking evidence;
- overdue corrective actions;
- active quality holds.

These were not changed by Phase 35.

## Release-related data now available

Quality release records support counts/aging, but **no new release metric was
added**. If added later, definitions must be:

- Releases requested: count of `QualityRelease` rows requested in window.
- Releases approved/rejected: decision rows by `DecidedAtUtc`.
- Release restrictions: `Restricted` rows by `RestrictedAtUtc`.
- Release block reasons: current readiness check keys, not historical unless
  snapshots are parsed.

## Not implemented

- First Pass Yield, rework rate, scrap rate, cost of poor quality.
- Aggregate CAPA effectiveness rate or recurrence rate (individual effectiveness
  reviews are recorded; no aggregate metric or denominator policy exists).
- Supplier rejection rate, complaint rate, audit finding rate.
- Any predictive or AI-generated quality score.

Reason: required attempt history, dispositions, denominator policy, recurrence
windows and financial sources are not fully present. Effectiveness reviews are
individual user judgements; the platform does not fabricate aggregate rates.

## Limitations

Existing metric windows are capped (for example 200 recent inspections). The UI
states the cap/basis. Do not present capped counts as complete population counts
without the stated limitation.
