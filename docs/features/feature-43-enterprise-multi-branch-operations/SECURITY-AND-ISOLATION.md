# Feature 43 — Security & Isolation

## Threat model focus (from the authoritative audit, A-09)

Before Feature 43: "`Membership.BranchId`/JWT claim not enforced in stores — a
member in Branch A can read Branch B with org permissions." Feature 43 closes
this on the enforced surfaces.

## Enforcement layers

1. **API** — path org must equal the caller's org; permissions via `perm:*`
   policies (defense in depth with service checks).
2. **Application** — `BranchScope` policy checked in every branch-aware
   service operation (read, list, create, assign, transfer).
3. **Store** — the case search accepts an explicit `branchId` predicate
   (server-side filtering, no client trust).
4. **Database** — tenant filters stay fail-closed; branch columns are data, not
   security tokens (authorization never trusts a client-supplied BranchId).

## Verified negative scenarios (integration `BranchAccessTests`)

| Scenario | Expected | Result |
|---|---|---|
| Scoped member reads a case of another branch | blind 404 | ✅ |
| Scoped member case search | only own-branch rows | ✅ |
| Scoped member creates a case in another branch | 403 | ✅ |
| Scoped member reads another branch's workcell | blind 404 | ✅ |
| Scoped member sees another branch's finance rows | filtered out | ✅ |
| Accept a transfer twice | 409 conflict | ✅ |
| Decline without reason | validation | ✅ |
| Cross-org branch probes | empty/404, no leak | ✅ |
| Org-wide member unchanged behavior | full visibility | ✅ (789 suite) |

## Sensitive data

- Consolidated statements expose amounts only behind `finance.read`; scoped
  members see their branch.
- Capacity exposes counts only behind `tasks.read`; no margins/costs.
- Audit rows use the existing outbox pipeline; no tokens/PII added.
- Frontend hiding is never the boundary — every listed check is server-side.

## Residual risk / follow-up

Branch scope is enforced on cases, transfers, workcells and the new rollups.
Equipment, stock locations and procurement rows carry `BranchId` but remain
under their modules' org-level rules (existing behavior, not regressed).
Documented in KNOWN-LIMITATIONS.md as follow-up.
