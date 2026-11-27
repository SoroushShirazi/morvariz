# Feature 46 — Credential Rotation

Source: `PartnerService.RotateAsync` + `POST .../credentials/{id}/rotate`.

## Semantics

- Atomic: new credential row inserted + old row `RevokedAtUtc = now`
  committed in the same `IUnitOfWork.SaveChangesAsync`.
- No overlap: the old raw key stops authenticating the moment rotation
  commits. There is no grace window (documented policy).
- New raw `dlp_...` key returned exactly once in the response; only the
  SHA-256 hash + 12-char prefix persist. Never returned again.
- Label 2–100 chars; expiry carried over from the old credential.
- Preconditions: `partners.manage`, writable org, credential in own org,
  partner still `Approved`. Revoked credentials cannot be rotated
  (`409 conflict`); concurrent second rotation fails on the
  already-revoked row (`ConcurrencyConflictException` → `409`).

## Flow

1. Operator opens credential list → Rotate → confirm dialog.
2. Server returns `{ credential, apiKey }`; UI shows reveal-once panel.
3. Operator copies now; page refresh clears the raw key (hash-only after).
4. `IntegrationActivity` (`credential-rotated`) + audit
   (`partner.credential.rotated`, `oldPrefix -> newPrefix`) written.

## Auth interplay

- `PartnerAuth.ResolveWithIdentityAsync` rejects revoked keys with
  `forbidden: "Credential revoked."` (constant-time hash compare).
- `TouchAsync` updates `LastUsedAtUtc` best-effort on success only.

## Tests

- Service: rotate issues + revokes atomically; old key 403s; new key works;
  revoked-rotate → `409`; concurrent rotate → `409`.
- HTTP: rotate endpoint org-pinned; cross-org → 404 (blind).
- E2E Scenario D: full UI rotate → reveal → copy → old-key-denied flow.
