# Architecture Test Catalog (Batch104 — 10 rules, each with purpose/reason/fix)

Domain→nothing; Application→Domain only; no Infrastructure in Domain/Application; Api↛EFCore; Api↛OperationsDbContext (Batch100: service ownership); Application↛EFCore (Batch100: no filter bypass via EF); + TokenStorageContract (hash-only secrets) + DI/startup rules. Failure output names violating types; remediation: move the reference to the owning layer (stores for queries, services for rules). No style-only rules. 10/10 green this batch.
