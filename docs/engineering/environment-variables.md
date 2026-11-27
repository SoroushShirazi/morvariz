# Environment variables and configuration

Morvariz reads configuration from the standard ASP.NET Core sources. This page
documents the sections that affect startup, security, persistence, background
work, delivery, and logging. It does not replace the code; the option classes and
validators are authoritative.

## Where configuration comes from

Later sources win:

1. `src/DentalLab.Api/appsettings.json` (committed defaults, no secrets)
2. `src/DentalLab.Api/appsettings.{ASPNETCORE_ENVIRONMENT}.json`
   (`Development` loads `appsettings.Development.json`, which is git-ignored)
3. Environment variables
4. Command-line arguments

`dotnet run` uses `src/DentalLab.Api/Properties/launchSettings.json`, which sets
`ASPNETCORE_ENVIRONMENT=Development` and binds `http://127.0.0.1:5199`.

A colon in a configuration key becomes a double underscore in an environment
variable:

| Configuration key | Environment variable |
|---|---|
| `ConnectionStrings:Default` | `ConnectionStrings__Default` |
| `Jwt:SigningKey` | `Jwt__SigningKey` |
| `Otp:NationalCodePepper` | `Otp__NationalCodePepper` |
| `DeliveryWebhooks:Secret` | `DeliveryWebhooks__Secret` |

User secrets are **not** configured for this project (`DentalLab.Api.csproj` has
no `UserSecretsId`). Use the git-ignored development file for local work and a
real secret store plus environment variables for deployed environments. Do not
add a `UserSecretsId` or commit a local secret file just to make the API start.

`scripts/dev-setup.ps1` copies `appsettings.Development.example.json` to
`appsettings.Development.json` only when the latter is missing. The example
contains public development sentinels, never real credentials.

## Required at startup

These values are validated by `ValidateOnStart`. A missing or invalid value
stops the host with `Hosting failed to start` and an
`OptionsValidationException`. This is deliberate: the API must never start with
a publicly known signing key or an empty OTP pepper.

| Key | Rule | Development value | Production |
|---|---|---|---|
| `Jwt:SigningKey` | Required, minimum 32 characters | `__DEV_ONLY_REPLACE_ME__...` sentinel | 32+ random characters from the secret store; unique per environment |
| `Otp:NationalCodePepper` | Minimum 16 characters | `__DEV_ONLY_REPLACE_ME__...` sentinel | 16+ random characters (32+ recommended) from the secret store |

The numeric options listed below are also validated at startup; an out-of-range
override fails the same way. `ConnectionStrings:Default` is resolved lazily at
the first database use, so a missing value does not fail options validation but
makes the API unusable.

## Database

### `ConnectionStrings`

| Key | Required | Default | Purpose |
|---|---|---|---|
| `Default` | Yes for any database use | `Server=localhost;Database=DentalLabOs_Dev;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True;` | EF Core SQL Server connection for the operational database |

Development uses Windows authentication. Production should use a
least-privilege SQL login, `Encrypt=True`, and a valid certificate
(`TrustServerCertificate=False`) rather than trusting any server certificate.
The database must be at compatibility level 150 (SQL Server 2019, project
standard).

The test harness reads a separate `DentalLab_TestConnection` environment
variable; it is not part of the API configuration.

## Authentication and OTP

### `Jwt`

| Key | Required | Default | Rule / purpose |
|---|---|---|---|
| `Issuer` | Yes | `dentallab` | Access-token issuer |
| `Audience` | Yes | `dentallab-api` | Access-token audience |
| `SigningKey` | Yes | empty in `appsettings.json` | HS256 key, minimum 32 characters, validated at startup |
| `AccessMinutes` | No | `15` | Access-token lifetime, range 1-120 minutes |

Production: set `Jwt__SigningKey` from a secret store. Rotating the key
invalidates access tokens signed with the old key; refresh tokens are opaque
server-side records and are not derived from this key. Never put the key in
`appsettings.json`, docs, issue reports, or logs.

### `Otp`

| Key | Required | Default | Rule / purpose |
|---|---|---|---|
| `CodeLength` | No | `6` | Digits per code, range 4-10 |
| `TtlMinutes` | No | `5` | Challenge lifetime, range 1-30 |
| `MaxAttempts` | No | `5` | Verification attempts per challenge, range 1-10 |
| `ResendCooldownSeconds` | No | `60` | Per-destination cooldown, range 0-600 |
| `AllowedPurposes` | No | `login`, `link`, `email-login`, `email-change` | Allowlist; an unknown client purpose is rejected |
| `NationalCodePepper` | Yes | empty in `appsettings.json` | Server-side HMAC pepper, minimum 16 characters, validated at startup |

Production: set `Otp__NationalCodePepper` from a secret store. Changing the
pepper changes every national-code HMAC, so existing mobile/national-code
bindings will no longer match. Rotate only with a planned re-link or data
migration.

SMS delivery is not wired to a real vendor. In Development, OTP codes are
written to `dev-inbox/` (`otp-*` files); production without a provider returns
503 `dependency-unavailable`, never a fake success. The related `Sms:Provider`
key is covered below.

## Files

### `FileStorage`

| Key | Required | Default | Rule / purpose |
|---|---|---|---|
| `RootPath` | Yes | `filestore` | Directory for uploaded bytes, resolved relative to the app base directory and created at startup |
| `MaxBytes` | No | `209715200` (200 MB) | Per-file cap, range 1 byte to 2 GB; Kestrel and multipart limits are aligned to it |
| `AllowedContentTypes` | No | Images, PDF, ZIP, text, DOCX, STL/OBJ/PLY/GLB/3MF | Non-empty allowlist; CAD types are accepted only after structural sniffing |

Production: use a dedicated writable volume with backup, permissions, and
retention/malware policy appropriate to the deployment. The path must not be
web-served. File bytes are stored outside SQL; metadata stays in SQL. The
development default lives under `bin/`, which is why it is git-ignored.

## Background work

### `Outbox`

| Key | Default | Rule | Purpose |
|---|---|---|---|
| `PollIntervalSeconds` | `5` | 1-60 | How often the outbox relay polls |
| `BatchSize` | `50` | 1-500 | Messages claimed per pass |
| `MaxAttempts` | `10` | 1-50 | Attempts before dead-lettering |
| `MaxDelayMinutes` | `15` | 1-120 | Backoff ceiling |

The outbox is the transactional delivery mechanism for audit/events. Tune only
with the reliability workstream; very short intervals increase database load.

### `Jobs`

| Key | Default | Rule | Purpose |
|---|---|---|---|
| `PollIntervalSeconds` | `5` | 1-60 | How often the durable job runner polls |
| `BatchSize` | `50` | 1-500 | Jobs claimed per pass |
| `MaxAttempts` | `10` | 1-50 | Attempts before dead-lettering |
| `MaxDelayMinutes` | `15` | 1-120 | Backoff ceiling |

Development sets `Jobs:PollIntervalSeconds=2` so confirmation tokens appear in
`dev-inbox/` quickly.

### `Health`

| Key | Default | Rule | Purpose |
|---|---|---|---|
| `OutboxOverdueMinutes` | `30` | 1-1440 | Age at which an unprocessed outbox message makes readiness unhealthy |
| `MaxOverdueOutboxMessages` | `100` | 0-100000 | Count threshold for the same check |

`/health/live` is process liveness. `/health/ready` includes SQL, file store, and
outbox lag. Production thresholds should reflect the delivery SLO, not the
development defaults.

## Delivery

### `DeliveryWebhooks`

| Key | Required | Default | Rule / purpose |
|---|---|---|---|
| `Secret` | Yes to accept provider receipts | empty | HMAC-SHA256 shared secret; empty means receipts fail closed with 503 |
| `MaxSkewSeconds` | No | `300` | Accepted timestamp skew, range 30-3600 |
| `MaxBodyBytes` | No | `65536` | Request body cap, range 1 KB-1 MB |

Provider receipts use `X-Morvariz-Timestamp` and `X-Morvariz-Signature`.
Production: set `DeliveryWebhooks__Secret` from the secret store and coordinate
rotation with the provider. An empty secret is a deliberate fail-closed state,
not an invitation to disable signature checks.

### `Smtp`

| Key | Required | Default | Purpose |
|---|---|---|---|
| `Provider` | No | empty | `Smtp` for real delivery; `File` for a file inbox; empty means the disabled sender (link delivery uses the Development file inbox) |
| `Host` | With `Smtp` | empty | SMTP host |
| `Port` | No | `587` | SMTP port |
| `User` | No | empty | SMTP user |
| `Password` | With authenticated SMTP | empty | SMTP password; never commit it |
| `From` | With `Smtp` | empty | Envelope/from address |
| `DisplayName` | No | `Morvariz` | Display name |
| `EnableSsl` | No | `true` | TLS for SMTP |
| `TimeoutMilliseconds` | No | `15000` | Per-send timeout |

In Development, leave `Smtp:Provider` empty: confirmation, reset, and invite
tokens are written to `dev-inbox/`. With `Smtp:Provider=Smtp`, `Host` and `From`
must be set; otherwise the delivery gate reports the dependency as unavailable.
Production must use a real transport and secret-store credentials. No real SMS
vendor is wired.

## Logging and hosting

### `Serilog`

| Key | Required | Default | Purpose |
|---|---|---|---|
| `MinimumLevel:Default` | No | `Information` | Base log level |
| `MinimumLevel:Override:*` | No | Microsoft `Warning`, host lifetime `Information`, System `Warning` | Framework noise control |
| `WriteTo` | Recommended | Console + rolling file | Sinks; file path `logs/dentallab-.log`, daily rolling, 14 files retained |

Development sets `MinimumLevel:Default=Debug`. Production should ship logs to
the deployment log sink and must not log tokens, passwords, national codes, or
raw provider payloads. An invalid sink configuration fails logger construction
before the host starts.

### `AllowedHosts`

| Value | Meaning |
|---|---|
| `*` | Accept any Host header. Fine only for local development. |
| Comma-separated host names | Production allowlist. Include the real external host names. |

### Host and URL variables

| Variable | Purpose |
|---|---|
| `ASPNETCORE_ENVIRONMENT` | Selects the environment and the `appsettings.{Environment}.json` file. `Development` enables the dev inbox and dev tools. |
| `ASPNETCORE_URLS` | Kestrel bind addresses. `dotnet run` uses the launch profile (`http://127.0.0.1:5199`). |
| `Hosting:WindowsService` | `true` opts into Windows Service lifetime (single-lab install). Default `false`. |
| `Frontend:Path` | Optional prebuilt frontend bundle to serve from the API. Missing path logs a warning and runs API-only. |
| `DevTools:Enabled` | Development only; defaults to `true` there. Exposes `/api/v1/dev/*`. Never enables anything outside Development. |

## Related sections that also matter

### `RateLimit`

| Key | Default | Rule |
|---|---|---|
| `LoginPerMinute` | `120` | 1-10000, per IP |
| `RegisterPerMinute` | `120` | 1-10000, per IP |
| `PartnerPerMinute` | `300` | 1-10000, per partner credential (IP fallback) |
| `DeliveryWebhookPerMinute` | `600` | 1-100000, per IP |

These are abuse brakes, not product quotas. Do not tighten them to work around
test failures; use isolated test accounts and the documented E2E stack.

### `Membership`

`InvitationTtlDays` defaults to `7`, range 1-30. It controls invitation expiry.

### `DeliveryThrottle`

`SmsPerRecipientPerHour` (10), `SmsGlobalPerMinute` (30), and
`EmailPerRecipientPerHour` (20) are cost/abuse guards read from delivery logs.
They are validated at startup.

### `Sms:Provider`

`Test` is honored only outside Production; `Development` uses the file inbox for
all SMS; any other value (including unset) resolves to the disabled sender.
There is no production SMS vendor adapter in this repository.

### `PartnerWebhooks`

Optional partner webhook delivery: `WorkerEnabled` (default `false`),
`IntervalSeconds` (300), `HttpTimeoutSeconds` (10), `MaxPayloadBytes` (65536),
`HmacMasterSecret` (empty means live delivery unavailable), and
`TimestampToleranceSeconds` (300). Set the HMAC secret from a secret store before
enabling the worker.

### `Saas:Platform` / `Saas:Billing`

Platform operators are explicit configuration: `AdminUserIds`, `AdminEmails`,
and `DevEmailDomain` (test/development only; must be empty in production).
Billing defaults to the sandbox provider; `AllowSandboxCompletion` and
`AutoSettleRenewals` are test conveniences and must stay `false` with a live
provider. The startup validator rejects `AllowSandboxCompletion=true` with a
non-sandbox provider. Set `WebhookSecret` from a secret store for webhook
verification.

## Secret-handling rules

1. Never commit `Jwt:SigningKey`, `Otp:NationalCodePepper`,
   `DeliveryWebhooks:Secret`, `Smtp:Password`, `PartnerWebhooks:HmacMasterSecret`,
   `Saas:Billing:WebhookSecret`, or SQL credentials.
2. Never copy the `__DEV_ONLY_REPLACE_ME__` sentinels into staging or production.
   They are public by design.
3. Never log or paste a secret into an issue, screenshot, or test artifact.
4. Prefer environment variables or a managed secret store over files on the
   server. If a file is unavoidable, restrict its ACL and never commit it.
5. Rotate a secret after any suspected exposure, then restart the host. Rotating
   `Jwt:SigningKey` logs out access tokens; rotating the OTP pepper changes
   national-code lookups.
6. Run `scripts/dev-doctor.ps1` before deployment. It reports missing or
   placeholder values without printing them.

## Copy-paste examples

Development, with the generated file:

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Development'
dotnet run --project src/DentalLab.Api/DentalLab.Api.csproj
```

Overriding one value for the current process only:

```powershell
$env:ConnectionStrings__Default = 'Server=localhost;Database=DentalLabOs_Dev;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True;'
$env:Jwt__SigningKey = '<from-the-local-secret-store>'
$env:Otp__NationalCodePepper = '<from-the-local-secret-store>'
dotnet run --project src/DentalLab.Api/DentalLab.Api.csproj
```

Production (illustrative; values come from the deployment secret store, never
from this repository):

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Production'
$env:ASPNETCORE_URLS = 'https://0.0.0.0:443'
$env:ConnectionStrings__Default = '<least-privilege SQL connection>'
$env:Jwt__SigningKey = '<32+ random characters>'
$env:Otp__NationalCodePepper = '<16+ random characters>'
$env:DeliveryWebhooks__Secret = '<provider webhook secret>'
$env:AllowedHosts = 'lab.example.com'
```
