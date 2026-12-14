# Dependency & Package Audit (Batch100 — no upgrades performed)

Backend: EF Core SqlServer/Design, Identity EF, Hosting, HealthChecks, Options — all used at composition/persistence; SkiaSharp/HarfBuzz for PDF rendering. Frontend: react 19.2, three 0.186 (Studio-only lazy), TS 5.9, vite 7.2, playwright/vitest (dev). No unused major dependency found; no redundant library (single icon set, single client, no MediatR/CQRS). No vulnerability scan available (no scanner wired — recorded gap, not a pass). No upgrades (risk without need); blocked-upgrade list: none established.
