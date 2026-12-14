# Solution & Project Inventory (Batch100 — actual)

- `DentalLab.slnx`: Domain (no deps), Application (→Domain), Infrastructure (→Application,Domain; EF SqlServer/Design, Identity EF, Hosting, HealthChecks, Options, SkiaSharp/HarfBuzz for PDF), Api (→Application,Infrastructure), tests (Unit, Architecture incl. NetArchTest, Integration incl. Respawn/SqlClient).
- Frontend `frontend/package.json`: react 19.2, three 0.186, TS 5.9, vite 7.2, playwright (e2e), vitest (unit). No router lib — `react-router`? (App.tsx uses `react-router`; dependency present — verified by build.)
- Public-surface rule: Domain exposes entities + `Result/Error/IClock`; Application exposes services + ports + `PermissionCatalog`; Infrastructure exposes DI extension + stores; Api exposes `Program` + endpoint maps. No generated code counted as handwritten.
