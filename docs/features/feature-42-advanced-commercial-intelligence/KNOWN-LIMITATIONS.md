# Feature 42 — Known Limitations

Honest, current limitations of the implemented subsystem:

1. **No external invoicing/pricing provider.** The product has no external gateway/ERP; the internal integration contract is complete and the absence of an external dependency is documented, not faked (INVOICING-INTEGRATION.md).
2. **Single-currency evaluations.** The engine evaluates one currency per quote (matches A2); mixed-currency lines are rejected. Multi-currency price lists can coexist but a quote never mixes currencies.
3. **No contract document attachments.** Contracts carry structured lines and immutable version snapshots but no file attachments (the existing document subsystem was not wired to contracts).
4. **No coupons/promotion codes.** Discounts are configuration-driven (scope + thresholds + stacking), not customer-entered codes — the product does not require a public coupon system.
5. **Portal users cannot see commercial surfaces.** Negotiated terms, contracts and margins are staff-only by design (pricing.* permissions).
6. **Bounded list reads.** Commercial list endpoints are capped (500 rows) with ordering; no unbounded paging was added beyond the workspace's needs.
7. **No retroactive price corrections.** Corrections happen through new controlled changes (history is append-only); there is no "backdate an effective price" operation.
8. **Approval policies are single-step.** Configurable thresholds + separation of duties, but no multi-level approval chains or delegation (the existing product has no delegation model to reuse).
9. **Import/export.** CSV import/export for price lists/catalog was not added; existing exports of catalog/finance remain available. Manual + API entry is the supported path.
10. **Scale.** No load/soak benchmarks were run; the engine is O(rules + discounts) per evaluation with org-scoped reads and the documented caps.
11. **Recovery note.** During implementation (2026-11-10), an external working-tree restore removed tracked-file wiring for features 37–42; the wiring was rebuilt from the surviving sources and compiled pre-revert assemblies, and the full suites re-verified (see TESTING-AND-VERIFICATION.md). No production or user data was modified.
