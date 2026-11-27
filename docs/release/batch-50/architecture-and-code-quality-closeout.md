# Architecture and Code-Quality Closeout

Classification: VERIFIED | INFORMATIONAL (minor, non-blocking)

- Boundaries: Application refs Domain only (0 Infrastructure usings; csproj confirms); Api never touches EF (0 hits); Infrastructure refs Application (correct direction); Arch tests 8/8 green after all batches.
- DI: ~1 DbContext + 3 core singletons + ~45 scoped stores + ~30 scoped services + 2 transients; zero duplicates (AuditLogHandler dual-registration intentional; sender multiples are exclusive env branches); `IUnitOfWork→EfUnitOfWork`, `IDatabaseMigrator`, AI services all registered; workers singleton+hosted (correct for host lifetime).
- Cancellation: uniform `ct = default` threading through services/stores/workers; one pre-existing gap: `UserAccounts` `UserManager<T>` wrappers don't forward `ct` (INFORMATIONAL — Identity internal calls, no hang evidence; not changed).
- Transactions: stores defer (track-only), flush exclusively via `IUnitOfWork.SaveChangesAsync` (~100 call sites); serializable tx only for receipt-match; concurrency mapped to `ConcurrencyConflictException` (409); no mutate-without-save found.
- Idempotency: jobs `(TenantId,IdempotencyKey)`, payments idempotency-key + race re-read, inventory `OpKey` + filtered UQ; receipts use `FindByMovement` guard instead of client key (INFORMATIONAL — acceptable, no double-post evidence).
- Previous fixes re-verified present: OutboxRelay concurrency detach/skip + truncation + dead-letter; JobRunner Done/CompletedAt/LastError persistence; `EnsureWritableAsync` ×10; TaskComment filter; no-store headers; `MapAi`.
- Dead code: none found (spot-checked services all endpoint-resolved). No broad refactoring performed (per policy).
