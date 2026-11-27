# Repository & Store Review (Batch100)

One store per aggregate root family (40+ stores), all thin: Get/List/Add/Update(+Delete where lawful), `IgnoreQueryFilters` + explicit OrgId predicates, `AsNoTracking` on lists, no business rules, no cross-aggregate writes. No generic repository (correct — EF already abstracts). No direct DbContext outside Infrastructure (arch-verified: Application zero EF refs, Api zero context refs). Ownership clear; no inconsistent duplicate access paths found.
