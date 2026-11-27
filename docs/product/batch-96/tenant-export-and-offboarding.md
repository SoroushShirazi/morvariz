# Tenant Export & Offboarding (Batch96)

- Manifests (`saas.ExportManifests`): ExportId, OrgId, Scope (profile|memberships|clinics|cases|assets|production|quality|inventory|finance|shipments|documents), Format (json|csv), Status (Requested|Preparing|Ready|Delivered|Cancelled), requester, timestamps, summary (≤1000 chars), integrity hash (SHA-256 over org:scope:timestamp, ≤128 chars).
- Workflow: Request (scoped, validated) → Prepare (authorized job, outside this service) → Ready (summary+hash recorded verbatim) → Deliver (out of band, then Cancelled or Delivered) → retention/legal-hold review (human) → Deactivation → Archive → Deletion decision (lawful + authorized only — no code path does this).
- Guarantees: org-pinned queries + blind-404 (test: cross-org exports invisible); no internal platform secrets in manifests; large blobs declared via summary, never silently omitted; nothing auto-deletes (test asserts rows survive Ready).
- Offboarding request moves the registry to Offboarding/Requested without touching customer rows. Export stays available while Suspended; Archived orgs cannot start new exports.
