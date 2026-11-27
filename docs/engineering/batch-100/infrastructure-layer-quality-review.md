# Infrastructure Layer Quality Review (Batch100)

EF (149 tables/26 schemas, filters on all tenant roots), LocalFileStore (org namespaces, sniffing), dev/test senders (file/test mailbox; prod LoggingSender — no raw tokens), relay/runner singletons (scoped-per-batch DbContexts, cancellation-aware), Serilog + correlation. No Infrastructure types leak into Domain/Application (arch tests). Stores are thin (Add/Update/Get/List, `IgnoreQueryFilters` + explicit OrgId) — rules stay in services. No change made: composition verified sound.
