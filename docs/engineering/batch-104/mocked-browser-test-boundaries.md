# Mocked Browser Test Boundaries (Batch104 — honest classification)

97/97 verify: UI behavior, state transitions, API error handling (incl. 403/404/409/422 shapes), form submission flows, navigation incl. deep links, permission presentation (hidden nav), loading/empty/error states. They DO NOT verify: real persistence (route mocks), real SQL, real auth infra (test mailbox + dev-inbox stand-ins), real integrations (simulated dispatch), full E2E. Mocked ≠ production E2E — stated in every related report; never conflated in readiness claims.
