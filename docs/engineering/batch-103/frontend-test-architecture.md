# Frontend Test Architecture (Batch103)

Vitest 27 (utils/format/validators/redaction — behavior, not snapshots). Component: mocked-browser 97 (route interception + real auth/org seeding; tabs/forms/dialogs/loading/empty/error/nav/permission/keyboard/RTL). API contracts: PartnerContractTests (backend) + narrow-DTO verification doc. Browser: real suites on isolated Test_E2E (run-tagged synthetics; no shared-Test full runs). Boundaries: mocked ≠ real E2E (never conflated); screenshots only for failure forensics. This batch: 97/97 mocked + 16/16 real (portal+saas+batch97+chart) green.
