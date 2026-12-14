# Test Pyramid & Boundaries (Batch104)

Base: unit 113 (invariants/calculations/validators, no I/O). Middle: arch 10 (layer rules with reasons + remediation guidance) + service behavior via integration 559 (real stores+SQL, not mocked — mocking the behavior under test is banned by review). Narrow top: frontend unit 27; mocked browser 97 (UI behavior only — explicitly NOT persistence/SQL/auth-infra); real browser 6+ per run on isolated E2E (workflows only, not small logic rules). No screenshot-only business assertions. Pyramid holds: logic at bottom, journeys at top.
