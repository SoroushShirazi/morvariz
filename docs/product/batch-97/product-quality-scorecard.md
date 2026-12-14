# Product Quality Scorecard (Batch97 — per-area, no aggregate number)

1. Dental domain: verified (traveler, chart deep-link NEW, shade/implant/group). Missing: machine-driven tolerances (by design). Risk: low.
2. Prescription integrity: verified (snapshots, revisions). Missing: none. Risk: low.
3. Case lifecycle: verified (guards+events+409s). Missing: none. Risk: low.
4. Digital Studio: present, mocked+lazy; hands-on GPU pass unexecuted. Risk: medium (perf/equivalence).
5. CAD/CAM interop: file-based + simulated only (honest). Missing: live vendor links (blocked). Risk: medium if promised.
6. Production ops: verified (28-method service cohesive). Missing: none. Risk: low.
7. Material traceability: verified (lot-preserving). Missing: none. Risk: low.
8. Quality & rework: verified (SoD, reinspection). Missing: none. Risk: low.
9. Genealogy: verified read-only. Missing: none. Risk: low.
10. Inventory/procurement: verified (match-only). Missing: live pricing (by design). Risk: low.
11. Enterprise branches: verified (routing scope). Missing: none. Risk: low.
12. Clinic CRM & Portal: verified live (portal 8/8 + E2E-01). Missing: none. Risk: low.
13. Workforce: verified (12+8 methods, SoD). Missing: none. Risk: low.
14. Governance: verified (evidence only). Missing: certification (correctly absent). Risk: low.
15. API/partners: verified live (scopes, revocation, blind-404). Live dispatch absent by design. Risk: low.
16. Analytics: verified (units/currency rules). Missing: none. Risk: low.
17. Security: verified (isolation audit, no P0). Missing: pen-test/vuln scan. Risk: medium.
18. Data privacy: verified (portal ceiling, redaction, internal-only notes). Missing: DPO review. Risk: medium.
19. Performance: measured indicative (~40 ms health). Missing: targets + load tests. Risk: medium.
20. Reliability: verified (health/outbox/migration pins). Missing: prod monitoring. Risk: medium.
21. Backup/recovery: procedure-only + scratch proof; real restore unproven. Risk: high (operational).
22. SaaS: verified (maturity audit). Missing: billing provider + commercial terms. Risk: high (commercial).
23. UX/a11y: verified (97 mocked + manual attrs). Missing: screen-reader full pass (human). Risk: low-medium.
24. Test maturity: high (113+8+559+97+20 real). Missing: GPU/staging/prod legs. Risk: low (dev), high (prod claim).
25. Operational readiness: dev/test only; staging/prod absent. Risk: high — caps classification.
