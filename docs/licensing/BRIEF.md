# Morvariz Licensing — Master Brief

Canonical decisions for the licensing system. Every agent working here must
follow this file; where a guess conflicts with it, this file wins.

## Purpose

The owner (platform operator) must be able to issue, extend, revoke and inspect
access licenses for laboratories — including time-boxed demos — without editing
code or the database by hand, and without guessing who is using the system or
for how long.

## Confirmed decisions

| Decision | Choice |
|---|---|
| Delivery | **Both** an online license row (effective immediately) **and** an offline signed `.lic` file |
| After expiry | **Read-only**: sign-in still works, every mutation is refused, **export is always allowed** |
| Binding | **Both** organization (tenant) **and** device/installation |
| Demo | A preset: 24 hours, 1 organization, limited seats, read-only after expiry |

## Core rules

1. **A license never blocks data export.** Any export endpoint stays reachable
   for an expired, revoked or device-mismatched license. Losing customer data is
   worse than piracy.
2. **Fail closed on writes, open on reads.** Expired/revoked ⇒ `ReadOnly` or
   `Blocked`; the mapping is explicit and tested.
3. **The signing key never ships inside the application.** Only the public key
   does. The operator console holds the private key locally.
4. **The app must work offline.** A valid `.lic` file is enough; no phone-home.
5. **Clock tampering is detected, not trusted.** Store `lastSeenAtUtc`; if the
   clock moves backwards by more than an hour, treat the license as tampered
   (read-only) until the clock recovers or the operator reissues.
6. **Device binding is honest.** A license carries a device id; the app reports
   its own id and refuses a mismatch. Moving an installation requires an
   operator reissue — never a silent bypass.
7. **Every state change is audited.** Issue, renew, revoke, activate, expire,
   device-mismatch, tamper — one line each in the audit log.

## License model

```ts
type LicenseStatus = 'Active' | 'ExpiringSoon' | 'ReadOnly' | 'Expired' | 'Revoked' | 'Tampered' | 'DeviceMismatch';

interface License {
  licenseId: string;          // uuid
  orgId: string;              // tenant binding
  deviceId: string | null;    // installation binding (null = any device, rejected for production)
  planCode: string;           // e.g. Demo24h, Starter, Lab, Enterprise
  seats: number;              // member limit, null = unlimited
  features: string[];         // entitlement keys
  issuedAt: string;           // ISO
  expiresAt: string;          // ISO
  status: 'Active' | 'Revoked';
  source: 'online' | 'file';
  notes: string;
  issuedBy: string;           // operator id/label
  revokedAt: string | null;
  revokeReason: string | null;
}
```

`ExpiringSoon` = within 72 hours. It is a display state, not a separate row.

## Access modes

| License state | Sign-in | Reads | Writes | Export |
|---|---|---|---|---|
| Active | yes | yes | yes | yes |
| ExpiringSoon | yes | yes | yes | yes |
| ReadOnly (expired) | yes | yes | **403 `license-read-only`** | yes |
| Revoked | yes | yes | **403 `license-revoked`** | yes |
| DeviceMismatch | yes | yes | **403 `license-device-mismatch`** | yes |
| Tampered | yes | yes | **403 `license-clock-tampered`** | yes |

Sign-in is never blocked by licensing; that keeps support and export reachable.

## Enforcement points

1. `LicenseGuard` — resolves the effective license for the request's org, with a
   short cache (5 s) and a single source of truth.
2. A write-guard middleware: safe methods (`GET`, `HEAD`, `OPTIONS`) pass; every
   other method is refused with the mapped code when the mode is not `Active`.
3. Export routes are explicitly allowed even when the mode blocks writes.
4. `GET /api/v1/license/status` — the app's banner source: plan, expiresAt,
   remaining seconds, mode, seats used/limit.
5. Background job: marks expired rows, emits audit, and notifies the operator
   console feed.

## Offline file

- Ed25519 signature over canonical JSON of the payload.
- File: `morvariz.lic` (JSON envelope, base64 payload + base64 signature).
- Verified at startup and on every license status read; a tampered file is
  rejected and the app falls back to the last known good online license.
- The console can export `.lic` for any issued license, and can import/verify a
  file to show its owner, expiry and device.

### Envelope (exact, shared by app and console)

```json
{
  "v": 1,
  "alg": "ECDSA-P256",
  "payload": "<base64 of canonical JSON, UTF-8>",
  "signature": "<base64 of the 64-byte P1363 (raw r||s) signature over the raw payload bytes>"
}
```

Why ECDSA and not Ed25519: .NET 10 ships no standalone Ed25519 API, and the
application must verify the file with only the framework. P-256 with SHA-256 is
available everywhere, including WebCrypto, so a dependency-free console can sign
the same bytes.

Canonical JSON: keys sorted ascending, no whitespace, `null` kept, arrays in
declared order, UTF-8 with non-ASCII left raw. Payload fields, all required:

```json
{ "v":1, "licenseId":"uuid", "orgId":"uuid", "deviceId":"string|null",
  "planCode":"string", "seats":0, "features":["string"],
  "issuedAt":"ISO-8601-UTC", "expiresAt":"ISO-8601-UTC" }
```

Signature is computed over the **decoded payload bytes**, not over the base64
text, and uses the raw `r||s` form (not DER). Both sides must produce
byte-identical payloads for the same input.

## Operator console

A separate program the owner runs: `tools/license-console/`.

- Local web UI on `127.0.0.1:7788`, no framework, no build step, no npm deps.
- Talks to the API with an operator token; falls back to direct DB access only
  if the operator explicitly enables it.
- Screens:
  - **ایجاد مجوز** — organization, plan preset (دمو ۲۴ ساعت / ۷ روز / ۳۰ روز /
    ۱ سال / سفارشی), seats, device id (optional), notes.
  - **فهرست مجوزها** — live remaining time (countdown), status, seats, last
    seen, last sign-in, source, actions (تمدید، لغو، دانلود `.lic`).
  - **چه کسی داخل است** — active sessions in the last 15 minutes with org,
    member, device, and session age.
  - **کلیدها** — show the public key, generate/rotate the keypair, and the
    exact config line the app needs.
- Every destructive action requires a typed confirmation.

## Naming and placement

- Domain: `src/DentalLab.Domain/Licensing/`
- Application: `src/DentalLab.Application/Licensing/`
- API: `src/DentalLab.Api/Endpoints/LicenseEndpoints.cs`,
  `src/DentalLab.Api/Licensing/` (middleware, guard)
- Frontend: `frontend/src/components/LicenseBanner.tsx` + i18n in all 4 locales
- Console: `tools/license-console/`
- Docs: `docs/licensing/`

## Quality bar

- Persian docs for a non-developer owner: numbered steps, exact commands.
- No secrets in the repository. Operator token is read from an env var.
- Every state transition has a test that would fail if the mapping changed.
- The "export always allowed" rule has an explicit test.
- The console must be usable without reading code.
