# Request/Response Contracts (Batch101)

HTTP DTO → service params → Domain entities → store models → narrow `Details` DTOs (no EF entities on the wire — verified by Api↔EF bans). No universal request objects; no duplicated contracts for identical shapes (shared `CaseQuery` etc. where safe). Result taxonomy stable (`Result<T>` + Errors codes); no null/false-as-error found in audited paths; no new result framework (none needed).
