# Authentication and API Keys

Mechanism: opaque keys in the `X-Api-Key` header only
(`PartnerAuth.HeaderName`, `PartnerAuth.cs:22`). No query-string transport
exists anywhere; validators and middleware never read keys from URLs.

## Key format and storage

- Format `dlp_` + base64url of 32 CSPRNG bytes (`RandomNumberGenerator`),
  `+`/`/` mapped to `-`/`_`, padding trimmed (`PartnerAuth.NewKey`).
- Stored as SHA-256 lowercase hex (`Sha256Hex`) plus a 12-char prefix index
  (`KeyPrefix`). Lookup narrows by `ListByPrefixAsync`, then the hash
  comparison gates via `CryptographicOperations.FixedTimeEquals`.
- Hash-only: `PartnerCredential` persists `KeyHash`/`KeyPrefix`, never the raw
  key. Test asserts `Sha256Hex(issued.RawKey) == row.KeyHash`.
- One-time reveal: `IssueAsync`/`RotateAsync` return `RawKey` once in the
  response body (`apiKey`); it is never returned again (`PartnerEndpoints`).

## Lifecycle (`PartnerCredentialService`)

- `IssueAsync` — approved partners only (else `409 conflict`); label 2–100
  chars; expiry must be future. Records audit `partner.credential.issued`.
- `RevokeAsync` — sets `RevokedAtUtc`; idempotent; audit
  `partner.credential.revoked`. Takes effect immediately on next resolve.
- `RotateAsync` — atomic: new row + old revoked in one unit of work; old key
  dies on commit; rotating a revoked key is `409`. New raw key shown once.
- `TouchAsync` — best-effort `LastUsedAtUtc` update after each successful
  v1 call; failures are swallowed and never fail the request.

## Abuse cases tested (integration)

Missing key → 401; malformed (no `dlp_` prefix) → 401; unknown key → 401
with no key echo (`PartnerV1_Unknown_Key_Is_401_No_Leak`); revoked → 403
(`PartnerV1_Revoked_Key_Is_Rejected_Immediately`); expired (`ExpiresAtUtc`
past) → 403 "Credential expired."; wrong scope → 403 "Scope not granted.";
non-approved partner → 403 "Partner is not approved."; cross-org → blind 404.

## Secret hygiene

Audit and `IntegrationActivity` rows carry key prefixes, labels, and
correlation ids — never raw keys (tests assert `DoesNotContain("dlp_")`).
The rate limiter reads at most the 12-char prefix for partitioning.
