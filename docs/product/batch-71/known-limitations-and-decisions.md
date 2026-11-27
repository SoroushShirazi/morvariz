# Known Limitations and Decisions (honest, no fix invented)

1. **No last-admin rule**: the domain does not prevent removing the final administrator
   (owner-transfer is the mitigation). Documented, not silently assumed safe.
2. **AcceptAsync ungated for suspended orgs** (deliberate): joining never mutates org data;
   the new member still cannot perform any blocked write. Asymmetric with other mutations
   by design, documented here.
3. **Client-side filtering** for members/invitations/leave (bounded org-scoped lists; no
   server paging contracts exist for these reads). Large-org pagination remains a backend
   pagination decision, not a UI guess.
4. **Audit has no actor/resource-kind server filters** (action/from/to/page only); the
   resource column and case links are presentation over the existing contract.
5. **No custom roles**: fixed roles + assignments; comparison/coverage are read-only.
   A dynamic permission system would need backend design first.
6. **No resend endpoint**: revoke-then-invite is the supported re-invite path (audited,
   explicit). The duplicate-invitation guard makes this the ONLY path.
7. **Team workload views**: out of scope (no per-member grouping contracts; refused fake
   productivity metrics).
8. **Full E2E blocked** (unchanged rationale). **Batch64 anomaly**: no new evidence, still open.
9. **Four-hour budget is effort, not wall-clock**; only completed verification reported.
