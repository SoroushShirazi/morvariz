# External Integration and Webhook Security Review

Classification: VERIFIED (absent) | PROPOSED (rules for future)

- VERIFIED — No external provider integrations exist: no webhook routes, no callback endpoints, no signature/timestamp/replay logic, no tenant-resolution-from-payload (nothing to spoof), no user-controlled outbound URLs (no SSRF surface), no per-org credentials/webhook secrets/storage locations/scanner connections/device accounts.
- VERIFIED — Seams are global + fail-closed: `IUserTokenSender` (dev file / prod metadata-only / test in-memory), `ISmsSender` (`DisabledSmsSender` 503 unless Test/dev), `IInvoicePdfRenderer` (local SkiaSharp, no external calls), `IFileStore` (local disk). `M41` is portal scope, not integrations; `IntegrationEvent*` is the internal outbox registry.
- VERIFIED — No secrets in source (empty placeholders + `ValidateOnStart` fail-fast; test-only keys labeled; `.gitignore` covers local overrides/keys/env).
- PROPOSED (binding on any future integration): per-org (or per-device) credential rows (`OrgId` + filter + owner-level perm), platform key-management (EXTERNAL), signature + timestamp + replay + idempotency, tenant derived from verified payload (never trusted claim), outbound allowlist + timeouts, provider-response validation, rotation/disable/recovery runbooks, per-credential audit, no secret commits. No integration without approved provider + real protocol.
