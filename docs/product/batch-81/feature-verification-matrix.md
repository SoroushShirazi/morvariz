# Batch81 — Feature Verification Matrix (independent)

"Verified" = executed in Batch81. Sampling focused on Batch80 claims +
Batch79 load-bearing paths.

| Capability | Verdict | Evidence |
|---|---|---|
| Asset Library → Studio (row/grid/drawer) | Verified | mocked link hrefs + click-through; real click-through + compare flow |
| Deep link ?caseId=&assetId= | Verified | mocked; real (v1/v2) |
| Deep link ?compareId= | Verified | mocked (slot values) + real (split pressed) |
| Unknown asset deep link | Verified | mocked explicit error |
| Back navigation | Verified | mocked href + real URL + content assertions |
| Import queue incl. duplicates/failures | Verified | mocked 2-file + repeat + junk (real: junk + truncated GLB) |
| Preflight + provenance | Verified | mocked SHA-256 + counts; real stats assertions |
| Scale wizard | Partially verified | UI present + math unit-tested; no real-browser calibration E2E |
| Measurements incl. circle/area/probe | Verified | mocked arming; real point-pick + persist + reload (distance); math unit-tested |
| Diagnostics incl. overlays/modes | Verified | toggles render; counts unit-tested; overlays code-reviewed + disposed |
| Alignment + deviation | Verified | unit-tested incl. 1e6-scale; UI present; deviation capped + labeled |
| Layers/lines/snapshots/sessions/export | Verified | mocked (persist + manifest download); sessions/snapshots UI present |
| Review notes + reply | Verified | mocked post + reply; real post + reload persistence |
| Tenant isolation (measurements/files) | Verified | 4 HTTP matrix tests + existing suites |
| WebGL failure handling | Verified by code path | fallback + context-lost UI present; real loss not forced |
| RTL studio chrome | Verified | mocked fa test (headings + dir=rtl) |
| Contour/profile | Blocked | correctly absent; documented |
