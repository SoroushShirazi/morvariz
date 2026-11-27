# Morvariz 1.1.8 - Release Notes

**Release date:** 2026-11-26
**Channel:** local / single-lab Windows (per-user)
**Installer:** Inno Setup 6.7.3, unsigned (no code-signing certificate available)

This release is the result of a 20-agent, read-only sweep of the installed
build: landing page, authentication, application shell, cases, intake, case
detail, production, quality, finance, inventory, shipments, CRM, team, account,
Copilot, studio, reports, API contracts, localization and accessibility. Every
finding below was reproduced against the running installation before it was
fixed.

## Correctness and data integrity

- **Quality gate.** An approved inspection is now immutable evidence: readiness
  re-evaluates the recorded observations, so a later Fail observation can no
  longer be released. A release also requires an approved design and a complete
  inspection plan; creating a Pass inspection with missing required criteria is
  refused with the field that is missing.
- **Money.** Amounts are quantized at the domain boundary. Cancelled invoices
  report a zero balance everywhere (case card, ledger, statement, CSV), totals
  and payments agree to the cent, and a 0.006 payment is rejected.
- **Inventory.** Quarantined lots are not counted as available, recall impact
  derives affected cases from movements (not only issue rows), and count
  approval no longer posts a movement twice.
- **Shipments.** Repeat delivery returns a 409 naming the recorded receiver; a
  shipment blocked by a missing quality release shows that reason instead of a
  false "created" success.
- **Sessions.** Concurrent token refresh no longer produces a 500; the losing
  request gets a typed 401 and the token family is revoked exactly once.
  Revoking other sessions keeps the current one alive and is marked in the UI.
- **API robustness.** Malformed payloads (null `lines`, missing `timeZone`,
  unparsable query values) return 422/400 problem+json with field errors instead
  of 500; `X-Correlation-ID` is returned on every response; the audit page size
  cap is echoed; transient SQL deadlocks retry once, bounded.

## Trust

- **Copilot.** Composed answers are checked sentence by sentence against the
  verified sources; an unsupported claim or invented entity falls back to the
  grounded draft. Persian keyword matching is whole-token, so "صفحه" no longer
  matches "صف". Engine copy now states the real engine instead of claiming "no
  model". The knowledge assistant answers meta questions without a failed
  document lookup.
- **No impossible actions.** Registration tells the truth when the installation
  cannot send email; the email-code tab and invitations are capability-gated
  with an explanation instead of a "retry" that can never succeed.
- **No machine text in fa/ar/de.** Server payloads now carry stable keys
  (inventory/equipment notes, onboarding checklist, automation catalogue, ops
  notes) and render in all four locales; raw ids and enum codes were replaced
  with names and localized labels on the audited routes.

## UX and accessibility

- Case activity, approvals, revisions and task due dates are localized and
  formatted (Jalali dates, locale digits, localized money).
- Intake validates quantity (integer 1-32), tooth whitespace and past due dates
  inline, keeps the draft across refresh, and shows the created case number with
  a link to the record.
- Saved views stay inside the viewport at 390px; mobile controls meet 44px.
- The command palette and popovers restore focus; the appearance menu fits at
  both widths; unknown routes show a localized 404 instead of silently
  redirecting; the account landing selector reads as real names.
- Contrast, accessible names (language/profile include their visible text),
  page titles, landmarks and heading order fixed on the audited routes.

## Upgrade

Run the installer over the existing installation; settings, database and files
are preserved. The schema is unchanged from 1.1.7 (M137).
