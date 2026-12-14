# Feature 41 — SECURITY-REVIEW.md

## Threat scenarios and mitigations (tested)

1. **Cross-org overview/detail** — org match on every route (403), blind
   404 on foreign clinic ids in drill-down; tested both directions.
2. **Clinic user on internal analytics** — permission policy + portal-ceiling
   exclusion (403) + frontend 403 state (E2E screenshot).
3. **Portal feedback IDOR** — own-clinic gate (blind 404), completed-case
   gate (409), account-write gate (403); tested.
4. **Enumeration** — no anonymous endpoints; org mismatch returns the same
   403 for existing/non-existing orgs.
5. **DTE (data-through-eval) leakage** — analytics DTOs contain clinic
   names, counts, segments and reason flags only; no membership ids, no
   patient/case PHI, no internal staff notes.
6. **Cache isolation** — no shared caches; API responses are no-store
   (repository-wide header); segment history is org-scoped with query
   filters.
7. **Injection** — no user free-text enters the analytics pipeline beyond
   bounded date/segment filters; segment filters validated against the
   closed rule catalog (422 otherwise); CSV export (existing utility)
   retains its injection guard.
8. **Background isolation** — no background jobs introduced; segment
   history persists in-request, org-scoped, idempotent (unique index).
9. **Timing/denominator abuse** — rates return null on zero denominators
   and disclose sample sizes; averages labeled when n<3.
10. **Segment-history tampering** — append-only rows written server-side
    with `RulesVersion`; no update/delete path exists.

## Remaining risks (documented, not hidden)

- Bounded projections cap at 500 clinics / 20k points; cap hits are
  reported per list in data-quality (bounded-scan honesty, not a fix).
- No SLA/business-hours calendar exists — response/lateness uses calendar
  elapsed time (stated in payloads).
- "At-risk" is a rule label over operational signals; it must not be read
  as churn prediction (documented in UI + metrics).
