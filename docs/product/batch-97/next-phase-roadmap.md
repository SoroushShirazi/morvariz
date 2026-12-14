# Next 25 Actions (Batch97 — prioritized, verified first)

1. Provision staging (ops): unblocks all pre-prod proof. Depends: infra owner. Verify: E2E on staging.
2. Define backup schedule + prove restore on real-scale copy (ops): RPO/RTO owners. Verify: restore drill record.
3. Select secret vault + rotation ceremony (security): Verify: rotation exercise.
4. Wire CI service running `verify-gates.ps1` (engineering): Verify: green pipeline link.
5. Commercial terms sign-off (plans/prices/billing) (business): Verify: catalog config + legal ack.
6. Billing provider decision/adapter (engineering): Verify: sandbox charges + webhook replay tests.
7. Vuln scan + pen-test (security): Verify: reports + fixed P0/P1.
8. Monitoring/alerting + on-call (ops): Verify: alert firing drill.
9. TLS/DNS/reverse-proxy posture (ops): Verify: config + headers test.
10. DPO/legal review (privacy): Verify: review record.
11. Support staffing + runbook ownership (ops): Verify: roster + drill.
12. Hands-execute E2E-02..E2E-09 on staging (QA): Verify: specs green.
13. Studio GPU equivalence pass (engineering): Verify: render-compare record.
14. Screen-reader full pass with human tester (a11y): Verify: issue log + fixes.
15. Load-test critical paths (engineering): Verify: measurements + targets.
16. SaaS grandfathering removal backfill (engineering): Verify: migration + denial test.
17. Split `ProductionService` if second aggregate need appears (engineering): Verify: arch tests + suite green.
18. Centralize string-status transitions per aggregate (engineering): Verify: unit transition tables.
19. Filestore backup design (ops): Verify: restore of blobs.
20. Log retention policy (ops): Verify: config + aged-log check.
21. Fix pre-existing i18n literals (Studio/Finance/Governance) (frontend): Verify: check-i18n clean.
22. Export content verification job for large blobs (engineering): Verify: hash-match test.
23. Retention/legal-hold workflow (governance): Verify: hold blocks deletion test.
24. Pilot approval with counsel (business): Verify: signed decision.
25. Production go/no-go review (all): Verify: checklist + owners. Explicitly out: invented SLAs, fake staging, silent mass ops.
