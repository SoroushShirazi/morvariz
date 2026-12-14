# UAT-04 Design Handoff (Batch99 closure)

Purpose: explicit versioned handoff to production. Actor/perm: reviewer `design.review`/`design.decide`. Entry: case detail → Job Pack. API: preflight + handoff create (idempotent); DesignHandoffService; records DesignHandoff/SourceRevision.
Expected: exact source version, manifest, no duplicates on retry, production link, history. Actual: TRACED (genealogy tests, mocked handoff specs) + HUMAN confirm. Duplicate/stale handling covered by idempotency tests.
