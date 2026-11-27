# Batch81 — Studio Regression Matrix (journeys × layers)

| Journey | Frontend | API | Service | Domain rule | Persistence | AuthZ | Test (Batch81 run) | Result | Risk |
|---|---|---|---|---|---|---|---|---|---|
| A asset opening | Assets.tsx rows/grid + detail | `GET /orgs/{id}/assets`, `GET /files/{id}/content` | DigitalAssetService.Search/Download | allowlist+sniff; case links | SQL + filestore | assets.read/download; blind 404 | mocked 1/1 + real click-through | ✅ | P3 flaky SPA transition (R-shell) |
| B import→inspect | queue + preflight + scale + measure | sniffed upload; no geometry endpoint | parse client-side (three.js) | never assume mm; no silent scale | local-only models | upload perm | mocked 3/3 + real corrupt/truncated | ✅ | P2 dense-target deviation (fixed: strided) |
| C save→reopen | pins/angles/views/snapshots (local) + measurements/notes (server) | measurements + notes CRUD | StudioService/CaseNoteService | append-only notes; server distance | mixed (contract doc) | design.upload / notes perm | mocked reload + real reload | ✅ | P2 local models session-only (disclosed) |
| D compare | compareId deep link → split; Kabsch align | attachments (both versions) | version chains, no auto-attach | alignment never assumed; no tolerance | transforms in-memory | case-scoped assets | mocked + real v1/v2 | ✅ | P2 approximation labeled |
| E review | notes panel + reply | `POST/GET /cases/{id}/notes` | kind validation; threading | append-only; no clinical meaning | SQL case notes | notes perm; org/case scope | mocked post+reply; real post+reload | ✅ | P3 no fan-out (documented) |
| F export | manifest/CSV/PNG builders | none (client-side) | n/a | visible-authorized-state only | download only | data already authorized when rendered | mocked manifest download | ✅ | P3 no PDF (documented) |

No P0/P1 open. "Verified" = executed in Batch81 unless marked.
