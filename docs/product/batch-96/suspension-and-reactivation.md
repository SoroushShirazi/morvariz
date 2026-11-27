# Suspension & Reactivation (Batch96)

- Uses existing `OrgStatus` semantics (Active/Suspended/Archived); no parallel writable flag.
- Suspend (`saas.manage`, reason mandatory, audited): writes blocked (every `EnsureWritableAsync` returns `forbidden`); reads preserved (cases, clinics, subscriptions, usage, exports, partner V1 reads); jobs/outbox for the org drain without new work; integrations keep read paths, lose write paths; notifications follow existing per-org rules.
- Customer data is never deleted, never hidden, never ransom-locked: export and document download stay readable; the reason recorded is the actual operator decision (never invented).
- Reactivate (`saas.manage`, audited): Suspended→Active only; integrity is verified by reading the registry + current subscription + storage probe (no silent repair); Archived→Active rejected; already-Active rejected.
- Subscription status ≠ OrgStatus: suspending a subscription never suspends the org; reactivating never follows a payment callback (no provider). Both are human, recorded decisions.
