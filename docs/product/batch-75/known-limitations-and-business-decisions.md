# Batch75 — Known Limitations & Business Decisions

## Requires a business decision (not built, no invention)
1. **Preventive/recurring maintenance**: no interval policy in the domain.
   The schedule shows only stored DueDates. A recurrence rule needs a domain
   design (interval source, activation, opt-out) — not inferred.
2. **Equipment↔inventory spare parts**: no relation exists. Do not infer
   compatibility from names. Needs domain design.
3. **Equipment↔production links** (assignment, maintenance-gated tasks,
   workbench bucket): no relation or responsible-user field exists.
4. **Downtime stats/SLA/calibration/safety/regulatory**: no timestamps or
   standards in the domain — any such number would be fabricated.
5. **Portal equipment surface**: Batch74 absent; portal has no equipment
   contracts. Not built here.
6. **QR codes**: no QR dependency; copy-link + mobile layout provided instead.
   If wanted later: encode route-only URLs (never tokens/PII).

## Accepted partials
- Month grid omitted (week groups + queue cover scheduling); reports count
  equipment via one bounded fetch (no per-status totals endpoint); exports are
  client-side over authorized rows (bounded by org).
- Pre-existing untracked `AddNotificationCenter` migration: present in tree,
  untouched by Batch75 (not mine, not verified by me beyond reading).

## Blocked: none (all tracks delivered or explicitly deferred above).
