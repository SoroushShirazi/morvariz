# Dependency & Supply-Chain Review (Batch105)

Backend: EF SqlServer/Design, Identity EF, Hosting, HealthChecks, Options, SkiaSharp/HarfBuzz (PDF) — all used, none redundant. Frontend: react 19.2, three 0.186 (lazy), TS 5.9, vite 7.2, vitest/playwright (dev). No duplicate icon/query libs; no MediatR/CQRS; no fashionable additions. Vulnerability DB unavailable from sandbox → status UNVERIFIED (never claimed clean). Blocked upgrades: none established. No changes (blind updates banned).
