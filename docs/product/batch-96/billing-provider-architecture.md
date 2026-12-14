# Billing Provider Architecture (Batch96 — explicitly blocked)

- No billing provider is configured (no credentials, no SDK, no webhook endpoint, no secret vault). Therefore no adapter code exists in `src` — by Batch86/93 convention, provider code without a provider would be dead surface.
- If a provider is ever approved, the adapter must follow Batch93 integration conventions: explicit partner-style identity, signature validation, replay protection (`UX_*` idempotency), tenant-relationship check (provider customer ↔ OrgId), pull reconciliation authoritative, labeled-simulated dispatch only until live approval, no card-data storage, no automatic charges, subscription/invoice separation preserved.
- Blocked by default: `PastDue`/`CancellationPending` statuses, payment callbacks, customer-reference creation, invoice retrieval, proration, dunning. All rejected or absent; documented here so their absence is a decision, not an omission.
- A subscription record is not a payment; changing a plan never charges; no MRR is computed anywhere (see platform-analytics doc).
