# Configuration & Environment Review (Batch100)

Sources: appsettings.json (structure only) + Development example + env vars + out-of-repo secret store (ADR-0014). Fail-fast: Jwt ≥32 chars, Otp pepper ≥16 (`ValidateOnStart` — host refuses to start otherwise). No committed secrets (verified pattern); no insecure defaults; no prod↔test crossover (loopback dev, per-launch Test/E2E connection strings). No invented vault; rotation unverified (recorded). No changes needed.
