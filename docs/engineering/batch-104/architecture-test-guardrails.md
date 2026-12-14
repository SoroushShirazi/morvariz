# Architecture Test Guardrails (Batch104 — 10 rules, each with reason + fix)

Domain→nothing; Application→Domain only; no Infrastructure in Domain/Application; Api↛EFCore; Api↛OperationsDbContext (Batch100: service ownership); Application↛EFCore (Batch100: no filter bypass); TokenStorageContract (hash-only credentials); DI composition validity; plus EfMigration compat + `--migrate`-pin tests. Any violation names failing types; fix = move the reference to the owning layer. No style-only rules.
