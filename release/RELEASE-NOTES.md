# DentalLab OS 1.1.5 - Release Notes

**Release date:** 2026-11-23
**Channel:** local / single-lab Windows (per-user)
**Installer:** Inno Setup 6.7.3, unsigned (no code-signing certificate available)

## Highlights

- **40-agent enterprise hardening (batch 2+3):** permission fixes (procurement
  approve, support assign, portal approve/read, SoD break-glass documented),
  JobRunner safety (cancellation rethrow, lost-race skip, redaction by job
  type), delivery guards (summary tenant scope, terminal transitions, hash
  canonicalization, suppression recheck), GlobalSearch per-entity gates,
  inventory negative-stock block, finance cancel-with-payments block + 4dp
  scale + currency normalization, shipment revalidation, commercial None veto
  + contract price/discount XOR, scheduling branch isolation, SaaS webhook
  skew window, notifications dedupe/recipient pins, reports CSV guard +
  branch gates, knowledge SetSteps reset + Related fix, AI approve-actions
  gate. Migrations `M133_CommercialLineUniques` (unique contract/price-change
  lines) + `M133_ReportScheduleSingleFlight` (single-flight schedules).
- **UI/UX:** shipment 44px filters + live-exists auto-refresh, notifications
  workflow category + bell cause/retry, finance `formatMoney` card +
  `ReasonDialog` with consequence, reports truncated/polling, knowledge
  frozen states, portal `canApprove` gating, 4-locale strings (fa/en/ar/de),
  RTL logical props, 44px targets, focus management, five states.

## Install / upgrade

Run `Morvariz-Setup-1.1.5.exe` (silent: `/SILENT /NORESTART`). In-place
upgrade preserves `appsettings*.json` and `%LOCALAPPDATA%\DentalLabOS\data`,
applies migrations through `M133`, and starts the app.

---

# DentalLab OS 1.1.4 - Release Notes

**Release date:** 2026-11-23
**Channel:** local / single-lab Windows (per-user)
**Installer:** Inno Setup 6.7.3, unsigned (no code-signing certificate available)

## Highlights

- **First-class delivery lifecycle:** `platform.DeliveryMessages` records
  `Queued → Sending → Sent → Delivered` plus `Expired`, `Failed`, `Suppressed`
  and `Cancelled`. It survives secret-payload redaction, so support can answer
  "what happened?" after the OTP/token is gone. Migration
  `M132_DeliveryLifecycle` adds the state, receipt and suppression tables and
  backfills existing terminal history from `DeliveryLogs`.
- **Provider receipts:** `POST /api/v1/deliveries/webhooks/{provider}` accepts
  HMAC-SHA256-signed, timestamped receipts (`delivered`, `bounced`,
  `complained`, `failed`). Receipts are append-only and idempotent per
  `(provider, eventId)`; bounce/complaint suppresses the channel+recipient hash
  globally.
- **Operator console API:** platform operators can list queue/DLQ state, read a
  summary, cancel a still-queued delivery and remove a false-positive
  suppression. Routes require `platform.admin` **and** a configured operator;
  every mutation is audited. Organization ownership is not a platform credential.
- **Delivery observability:** channel/template/provider-tagged counters for
  enqueued/sent/failed/expired/suppressed/receipts, plus a send-latency
  histogram on the shared `DentalLab` meter.
- **Architecture:** ADR-0021 records the boundary decision — delivery remains an
  in-process bounded module for the Windows product, with explicit extraction
  triggers and a strangler path for a future service. No second runtime or
  external broker is added to the installer.

## Install / upgrade

Run `Morvariz-Setup-1.1.4.exe` (silent: `/SILENT /NORESTART`). The per-user
installation updates in place, preserves `appsettings*.json` and
`%LOCALAPPDATA%\DentalLabOS\data`, applies migrations, and starts the app.

New installs receive a random `DeliveryWebhooks:Secret`; existing installs keep
their configuration and the webhook endpoint fails closed (503) until
`DeliveryWebhooks__Secret` is set.

---

# DentalLab OS 1.1.3 - Release Notes

**Release date:** 2026-11-23  
**Channel:** local / single-lab Windows (per-user)  
**Installer:** Inno Setup 6.7.3, unsigned (no code-signing certificate available)

## Highlights

- **Delivery broker:** every outbound email/SMS/in-app message is now enqueued
  transactionally with its business write and delivered by the durable job
  worker (retry/backoff/dead-letter, idempotent enqueue, payload redaction,
  priority order, SMS/email throttling, signed status endpoint). Migration
  `M131_DeliveryBroker` adds `JobQueueItems.Priority` and `DeliveryLogs`.
- **Real link delivery:** invitation, password-reset and email-confirmation
  messages use SMTP when `Smtp:Provider=Smtp`; Development keeps the file inbox.
  Requests fail closed (503) when no provider is configured.
- **Member-joined inbox notice:** accepting an invitation notifies the inviter
  exactly once (in-app, deduplicated).
- **Error localization matrix:** every problem code × fa/en/ar/de is covered by
  API, unit and browser tests; user-facing errors always follow the selected
  language and never render backend English/internal text.
- **Cleanup:** removed the orphan `DentalLab.DrillTests` project and stale
  `bin-verify` outputs; the solution now contains only the four production
  projects and the three maintained test suites.

## Install / upgrade

Run `Morvariz-Setup-1.1.3.exe` (silent: `/SILENT /NORESTART`). The per-user
installation updates in place, preserves `appsettings*.json` and
`%LOCALAPPDATA%\DentalLabOS\data`, applies migrations, and starts the app.

---

# DentalLab OS 1.1.0 - Release Notes

**Release date:** 2026-11-08  
**Channel:** local / single-lab Windows (per-user)  
**Installer:** Inno Setup 6.7.3, unsigned (no code-signing certificate available)

## Highlights

- Consolidated the current feature worktree into a single release commit.
- Includes the MP01”MP27 work present in the release branch (navigation, dashboard, data workspace, notification center, design system, responsive shell, 3D workbench/anatomy/design/mesh/measurement/comparison/review, Copilot, intake, workflow intelligence, document intelligence, forecasting, quality intelligence and knowledge assistant).
- Adds the M102 Knowledge Assistant migration and M103 unique-email index (concurrent invitation-acceptance backstop).
- Replaces the previous custom PowerShell copy installer with a per-user Inno Setup package.
- Preserves existing `appsettings*.json` and `%LOCALAPPDATA%\DentalLabOS\data` during upgrade.
- Stores data under `%LOCALAPPDATA%\DentalLabOS\data` (files, logs); no Windows service and no administrator requirement.

## Upgrade behavior

1. Stops only the `DentalLab.Api.exe` installed in the target directory.
2. Installs new binaries/frontend assets over the existing application.
3. Preserves existing configuration files and data.
4. Runs `DentalLab.Api.exe --migrate` using the existing environment/config.
5. Starts the app and waits for `/health/ready`.
6. Writes `install.json` in the install root.

- UI displays the semantic release version 1.1.0; the full build SHA remains in the API, version manifest and release manifest for support.

## Known limitations

- Installer is **unsigned**; Windows SmartScreen may warn.
- The application remains a per-user local web app, not a Windows service or multi-user server.
- Existing installations keep their current `ASPNETCORE_ENVIRONMENT` (Development) and configuration; a fresh install generates a Production configuration with random JWT/OTP secrets.
- The 3D/Twin work from the `master` snapshot is **not** part of this release; it is preserved in the local Git snapshot branch and the pre-release backup.
- No external AI/LLM/OCR provider is configured. AI-labelled features are deterministic/statistical.
- No signed release artifact and no staging/production deployment are claimed.

## Verification

See `docs/audits/post-release/` for the full build, test, database, installer and Windows verification reports.

