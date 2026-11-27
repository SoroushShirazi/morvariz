# Phase 36 — Screenshot evidence

Captured from the running application against `DentalLabOs_Test_Mp33_E2E` with
real API/database records. Synthetic fixtures only. No mocked responses.

| # | File | Route | Viewport | Role | Locale | Scenario |
|---|---|---|---|---|---|---|
| 1 | `customer-accounts-en.png` | `/org/{orgId}/customer-accounts` | 1280×800 | Owner (`crm.write`) | en | Search results with clinic, status, type, owner and verification pills |
| 2 | `customer-account-detail-en.png` | `/org/{orgId}/customer-accounts/{accountId}` | 1280×800 | Owner (`crm.write`) | en | Active/verified account summary, customer code, account type and timestamps |
| 3 | `customer-account-history-en.png` | same | 1280×800 | Owner (`crm.write`) | en | Lifecycle actions, duplicates panel and append-only account history |

Timestamps: 2026-11-09 22:18:49–22:18:52 local.

## What the evidence proves

- The list reads real account rows joined to real clinics.
- Account creation is clinic creation; the account starts `Onboarding` and
  `Unverified`.
- Customer code/type, verification, submission and activation are real API
  mutations.
- The history panel shows actual `Created`, `CodeChanged`, `TypeChanged`,
  `VerificationChanged` and `StatusChanged` events.
- Duplicate warnings are displayed for review; they are not auto-merged.
- The account workspace does not expose or edit cases, production, quality,
  shipment, finance or portal state.

## Not captured

- Account merge/split (not implemented).
- Portal account context / portal suspension (not implemented).
- Account-level service requests or conversations (not implemented).
- Persian RTL account workspace (translated keys exist; no dedicated screenshot
  was captured in this slice).
- Tablet/mobile account workspace (layout uses shared responsive shell; no
  dedicated capture).
- Commercial/feedback/analytics screens (not implemented for accounts).
