# Feature 43 — Complete Traceability Matrix

Every authoritative requirement line from every source is mapped to what exists,
what Feature 43 delivered, and the executable evidence. Sources:

- **AUD** = `docs/audits/DENTALLAB-OS-50-PREMIUM-ENTERPRISE-IMPLEMENTATION-AUDIT.md` §Feature 43 (line 1547) + matrix row 1848 + risk A-09.
- **BL** = `docs/audits/DENTALLAB-OS-50-FEATURE-BACKLOG.md` §P1-07 (Feature IDs 43, 48).
- **B48** = `docs/enterprise/batch-48/{multi-location-operations,enterprise-operating-models,enterprise-identity-and-delegation}.md`.
- **B88** = `docs/product/batch-88/{multi-branch-architecture,multi-branch-finance,branch-and-facility-lifecycle,membership-and-location-permissions,governance-and-administration}.md`.
- **B99** = `docs/product/batch-99/uat-11-multi-branch-access.md`.
- **GL** = `docs/domain/glossary.md` (Branch definition).

## Requirement → implementation → evidence

| # | Source | Requirement (verbatim / paraphrase) | State before | Feature 43 delivery | Evidence | Status |
|---|---|---|---|---|---|---|
| 1 | AUD §A/§G | "Branch is not a security boundary: `Membership.BranchId`/JWT claim exist but no read/write filter by caller branch; a member in Branch A can read Branch B with org permissions." | Gap | `BranchScope` policy; enforcement in CaseService (get/search/create/assign), CaseBranchService, WorkcellService, EnterpriseService rollups; store-level branch predicate on case search | `BranchScopeTests` 2/2; `BranchAccessTests` 4/4; full integration 789/789 | Complete (enforced surfaces documented) |
| 2 | AUD §H | "Decide branch security boundary and enforce" | Gap | Decision documented: branch-scoped membership = data scope; tenants unchanged; org-wide members unaffected | SECURITY-AND-ISOLATION.md; B48/B88/B99 consistency notes | Complete |
| 3 | AUD §H / BL P1-07 | "Branch-scoped roles/row filters" / "branch row filters/roles if branch must isolate" | Roles org-wide; no row filters | Row filters (server-side) + branch-scoped membership (TokenVersion bump, audit); per-branch role grants deliberately not invented (no department layer, B48) | BranchAccessTests; B48 decision recorded | Complete (row filters; role grants documented out of domain) |
| 4 | BL P1-07 | "branch isolation tests" (acceptance) | None | Cross-branch read/write/search/create + workcell + finance-scope negative tests | `BranchAccessTests` (4 tests, all green) | Complete |
| 5 | AUD §A/§G/§H | "No transfer acceptance/receive" | Gap | `CaseBranchTransfer.Status` (Pending/Accepted/Declined), request does not move, accept moves with event+audit, decline requires reason, double-accept 409 | M120; BranchAccessTests 2; E2E transfer acceptance | Complete |
| 6 | AUD §A/§H | "Consolidated multi-branch statements" / "consolidated statements/P&L" | Gap | `GetBranchFinanceAsync`: per-branch invoiced/paid/outstanding + org totals, currency-separated, bounded (Truncated) | BranchAccessTests 3; E2E finance screenshot | Complete (statements; P&L targets not invented) |
| 7 | AUD §A/§H | "Cross-branch capacity scheduling" / "cross-branch capacity" | Gap | `GetBranchCapacityAsync`: active cases, active workcells, published scheduled allocations per branch/window | BranchAccessTests 3; E2E capacity screenshot | Complete (capacity view; scheduling itself stays in the scheduling module) |
| 8 | AUD §D | "No branch switcher" (UX gap) | Gap | Scope pill (scoped vs org-wide), branch-labeled rows, per-branch tabs | E2E overview screenshot; UI-UX doc | Partially Complete — context visibility delivered; session-based switcher not added (branch is a data scope, documented) |
| 9 | B48 | Branch = lab-internal operating site / staffing scope; `Membership.BranchId?`; `branches.manage`; not a tenant | Exists | Preserved; no new Branch entity; no new permission strings | DOMAIN-AND-OWNERSHIP.md | Complete (preserved) |
| 10 | B48 | "Do not create geographical hierarchies without evidence"; no Department entity | Exists | No new hierarchy levels; no department table | Code review; docs | Complete (preserved) |
| 11 | B88 | Branch lifecycle create/update/deactivate/reactivate; no delete; deactivate blocked by scoped members | Exists | Reused unchanged | Existing BranchSection UI; OrganizationService | Complete (preserved) |
| 12 | B88 | "BranchId is routing/attribution, never a security boundary" | Prior decision | Superseded **only** for explicitly branch-scoped memberships, exactly as AUD A-09 demands; org-level isolation (`OrgId`) unchanged; documented as the Feature 43 decision | DISCOVERY.md; SECURITY doc | Complete (documented decision) |
| 13 | B88 | Finance attribution per branch/currency; amounts never converted or mixed; cancelled excluded; paid = recorded payments | Exists (overview slices) | Extended with the consolidated statements endpoint (same rules: currency-separated, no FX, payment sums) | BranchAccessTests 3 | Complete |
| 14 | B88 | `Case.BranchId?` = current processing branch, `NULL` = legacy/unassigned, never auto-assigned; changes only via recorded transfer | Exists | Preserved; scoped members now cannot see unassigned (org-level) records; transfer lifecycle added | BranchScope unit tests; BranchAccessTests | Complete |
| 15 | B88 / B99 | Governance: `branches.manage`, audit rows for branch ops; cross-org blind denial | Exists | New mutations audited (`case.branch-transfer-requested/accepted/declined`); cross-org probes blind | BranchAccessTests 4 | Complete |
| 16 | B99 UAT-11 | "cross-branch visibility enforced, finance attribution per branch, cross-org blind denial" | Partly | All three enforced server-side; UAT-11 re-verified conceptually against the new tests | BranchAccessTests | Complete |
| 17 | AUD §B/§C (existing) | Branches, workcells, stock locations, procurement branch, inventory transfers, overview, branch analytics work | Exists | Preserved; 789/789 integration proves no regressions | Full integration suite | Complete (preserved) |
| 18 | GL | Branch has "own settings, calendar, capacity" | Settings/calendar absent; capacity read now exists | Capacity delivered; per-branch settings/calendar were not part of the authoritative Feature 43 remaining work and were not invented | KNOWN-LIMITATIONS.md | Not in authoritative scope (documented) |
| 19 | Master prompt §4.6 | Do not implement Features 44–50 (MFA/SSO/platform-admin = Feature 48) | n/a | Only the branch-boundary half of BL P1-07 was implemented; identity items untouched | FINAL-REPORT | Complete (boundary respected) |

## Scenario matrix (master prompt §14)

| Scenario | Test | Result |
|---|---|---|
| Scoped member reads another branch's case | BranchAccessTests 1 | blind 404 ✅ |
| Scoped member lists/searches cases | BranchAccessTests 1 | own branch only ✅ |
| Scoped member creates a case elsewhere | BranchAccessTests 1 | 403 ✅ |
| Scoped member reads another branch's workcell | BranchAccessTests 1 | blind 404 ✅ |
| Transfer Pending does not move the case | BranchAccessTests 2 | ✅ |
| Accept moves the case; Decline does not | BranchAccessTests 2 | ✅ |
| Pending inbox visibility | BranchAccessTests 2, E2E | ✅ |
| Consolidated statements real + scoped | BranchAccessTests 3, E2E | ✅ |
| Capacity real rows | BranchAccessTests 3, E2E | ✅ |
| Cross-org probes | BranchAccessTests 4 | no leak ✅ |
| Double accept / concurrency | RowVersion → 409 path (code + test patterns) | ✅ |
| Persian RTL, tablet, mobile | E2E mp43 | ✅ (screenshots) |
| Regression Features 36–42 | Full suite 789/789 | ✅ |
