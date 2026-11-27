# Feature 37 — ATTACHMENTS-AND-COMMENTS.md

## Attachments

- Storage/versioning: existing `DigitalAsset` + `CaseAssetLink` (SHA-256,
  version chains, soft delete, tenant-keyed storage keys). No second file
  system was created.
- New explicit visibility: `CaseAssetLink.PortalVisible` (default deny,
  migration `M115_CaseAssetPortalVisibility` backfills existing links to
  visible to preserve Feature 36 behavior).
  - Clinic uploads (`DigitalAssetService.UploadPortalAsync`) set it true.
  - Laboratory uploads default to false until an authorized
    `assets.share` user calls
    `PUT /api/v1/orgs/{org}/cases/{id}/assets/{assetId}/portal-visibility`.
- Portal list/download revalidate the flag on every request; a copied URL
  stops working after revocation (verified in
  `Internal_Lab_File_Is_Hidden_Until_Explicitly_Shared_And_Revoked`).
- Terminal cases still refuse new uploads (existing rule), so an attachment
  can never be added to a closed Case; uploaded bytes never overwrite an
  earlier version (version-chain rule rejects identical re-uploads).
- Timeline shows one `document` event per portal-visible asset (upload time),
  with the existing `PortalFile` redaction (no uploader, no storage key).

## Comments

- Model: append-only `CaseNote`; `Kind=Message` is the customer-visible
  conversation, `Decision`/`Approval` remain internal. No edits/deletes.
- Portal compose/reply (`POST /api/v1/portal/cases/{id}/notes`) forces the
  server-side clinic scope, Message kind, 1–2000 chars, reply-parent in the
  same case. Account write gate applies (read-only accounts cannot post).
- Internal staff replies go through `CaseService.AddNoteAsync`; they appear in
  the portal as “Laboratory” (authorship is mine-vs-laboratory, no staff
  identity) and publish a realtime `comment` signal + an idempotent
  `tracking-reply` notification.
- Customer comments notify the responsible internal member
  (`tracking-customer-comment`); comment bodies are never stored in
  notification rows.
- Timeline shows only Message notes (`trkEvtComment`); internal kinds are
  excluded and are visible to staff only in the internal diagnostics view.
- QMS distinction: comments never create or close NCR/QualityHold records;
  the Quality workflow stays the only authority. There is no in-portal
  “resolve quality issue” action.
