# Batch85 — Document Provenance & Verification (implemented)

Every revision carries provenance: `SourceType` (OfficialManufacturer |
AuthorizedDistributor | Internal | UserUpload | PublicReference |
Unverified), optional source URL, retrieval timestamp (auto on URL
revisions), publication date as declared, language, license note.
`ExternalUrl` is display-only: never proxied, never fetched, never
scraped — no restricted-doc redistribution, no auth bypass.

Verification (`Unverified` → [`PendingVerification` on submit] →
`Verified` | `Rejected`, by `knowledge.verify`, identity + timestamp
recorded) is distinct from upload and from lifecycle approval:
`Approve`/`Release` (both `knowledge.approve`) require a verified
current revision. Verification is per-revision and frozen once
decided; `Released` content is immutable.

Copyright stance enforced in code: upload accepts only files the org
already holds (existing asset flow); URL revisions store links, not
copies; license notes travel with the revision.
