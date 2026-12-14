# Clean Architecture Boundaries (Batch101)

Same verdict as Batch100, re-confirmed: business rules in Application services + Domain constants; Infrastructure owns EF/files/workers; Api owns routing/authz/validation/problem mapping. Naive per-route-auth rule remains rejected (group-level + explicit anonymous surface is the design). The 2 new rules are additive guardrails on verified invariants, not redesign. No boundary defect found; no restructuring.
