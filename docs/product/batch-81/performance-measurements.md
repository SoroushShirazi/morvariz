# Batch81 — Performance Measurements (observed only, no inventions)

Environment: Windows 11, Node vite dev + `dotnet run` API, headless
Chromium via Playwright (SwiftShader software GL), worktree
`proud-wolf`, HEAD `bacb410` dirty-by-design.

| # | What | Command / dataset | Result |
|---|---|---|---|
| P1 | Frontend typecheck | `npx tsc --noEmit --pretty false` (frontend/) | clean, exit 0 |
| P2 | Frontend build | `npm run build` (frontend/) | success; largest chunks: `index-*.js` ~1358 KB, `ModelViewport-*.js` ~674 KB, `Studio-*.js` ~155 KB (pre-existing split; no new chunk introduced by Batch81) |
| P3 | Geometry unit | `npm run test:unit` | 27/27 in ~179 ms |
| P4 | Backend integration | `dotnet test DentalLab.IntegrationTests` | 426/426 in 1 m 57 s |
| P5 | Unit + arch | `dotnet test UnitTests` / `ArchitectureTests` | 77/77 (85 ms) + 8/8 (1 s) |
| P6 | Mocked browser (full) | `npx playwright test --config playwright.mock.config.ts` | 62/62 in ~2.5 min, 0 pageerrors |
| P7 | Real isolated stack | `studio.spec.ts + design.spec.ts` on `:5299/:5290` + `DentalLabOs_Test_E2E` | 12/12 in 59.6 s (studio 10/10, design 2/2) |
| P8 | Deviation bound | 100-src × 100k-target synthetic in vitest | capped=true, distances==sampled, <200 ms (would have been O(100×100k) full scan before B81-01) |

Not measured (stated, not faked): real-GPU frame times, 50 MB+ model
loads, mobile-device timings, low-memory behavior. No blind
optimization performed; the single perf fix (B81-01 pair budget) was a
demonstrated algorithmic defect, not a benchmark-driven tune. Bundle
split unchanged; no new heavy dependency added by Batch81.
