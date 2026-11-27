# Service Dependency Graph (Batch100)

UI → api() → endpoint map → 1 Application service → (0..n stores + 0..n sibling read-services) → EF/FileStore. Sibling reads are composition (Enterprise/Executive/CaseOps/Report/Portal services) with no write fan-out; writes stay in the owning service. No cycles (arch tests). Heaviest fan-in: `IOrganizationStore`/`IMembershipStore`/`IOrganizationStore.EnsureWritable` pattern (read guards, not writes). Job/relay workers resolve scoped services per batch — no scoped-in-singleton leak (verified registrations).
