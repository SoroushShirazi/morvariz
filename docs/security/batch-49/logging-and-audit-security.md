# Logging, Audit, and Sensitive-Information Protection

Classification: VERIFIED | FIXED (no-store reduces log-adjacent cache exposure)

- Structured logging: Serilog + `CorrelationId` (`X-Correlation-ID` accepted only if GUID, else generated; echoed; in log template + problem responses + audit rows). Levels: Info default (Microsoft Warning), file `logs/dentallab-.log` 14-day roll (gitignored).
- No sensitive logging (grep + test-verified): no access/refresh tokens (`Senders: NO raw tokens in logs, ever`; dev-inbox files gitignored, metadata-only logs; SMS masked mobile), no OTP/passwords (hashes only), no connection strings (config-error paths never echo values), no provider secrets (none exist), no patient identifiers beyond truncated operational refs, no asset bytes, no full AI prompts (`AuditAsync` metadata only; relay redacts `password/token/secret/key=` → `[redacted]`, truncates 2000), no webhook secrets (none exist), failure messages truncated (500 ops / 2000 audit) with correlation-id pointer.
- Audit: append-only `AuditEvents` (no update/delete path; `UX_Audit_Event` dedupe; same-UoW atomicity; `Ignore+Where(Tenant)` reads; pre-org `Empty` invisible to orgs); reader caps + CSV injection guard; tests assert `SigningKey` absence.
- FIXED Batch 49: `Cache-Control: no-store` on API responses closes the browser-disk-cache copy of anything that might otherwise sit next to logs.
- Retention/access policy: operational logs 14-day files; audit retention windows unresolved (DECISION REQUIRED — do not silently purge evidence to reduce logging).
