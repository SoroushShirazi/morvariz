# Known Limitations (honest, no fix invented)

1. **Full E2E gate still blocked** (`scripts/run-e2e.ps1` untouched): foreign `:5173` occupant
   (calm-wolf worktree, PID 17168) + shared-Test-DB fixtures without cleanup. Coverage comes
   from the safe mocked-interaction layer (9 tests) + backend integration tests — classified as
   UI interaction tests, never as full backend E2E.
2. **Case-number filter is single-match**: the case search resolves `pageSize=1`, so an ambiguous
   number filters to its first match. Multi-case disambiguation UI was not built.
3. **Uploader names are roster-gated**: without `users.read` the library shows an id-prefix
   (same convention as Desk). No backend join exists and none was added.
4. **Version panel is predecessor-only**: immediate predecessor name/version via the existing
   file endpoint; no successor lookup (internal-only `HasSuccessor`) and no version list.
   The `Latest` heuristic is not shown — only persisted `Version` numbers.
5. **No asset classification store**: image/document/model/other are display labels derived
   from `ContentType`, never persisted; QC-evidence / design-source / export distinctions do
   not exist in the data and are labeled unspecified (`—`), not guessed.
6. **`.gltf` stays preview-only**: no server content-type/sniff support, so the Studio link is
   offered only for parsable formats (`isParsableModel`); no second renderer was built.
7. **No bulk delete**: per-asset soft delete with confirm only; multi-file download is the
   sole bulk operation (per-file authorization preserved).
8. **Support Desk comments/attachments**: the ticket model exposes no comment thread on this
   surface and no separate attachment store; nothing was invented. Ticket attachments remain
   case attachments in the asset system.
9. **Elapsed-time claim**: the four-hour budget is active-development effort, not a verifiable
   wall-clock meter; only completed verification is reported (no simulated hours).
