# Batch81 — Frontend Failure Recovery (inspected + mocked)

Verified behaviors (source + mocked/real runs):

- API error on any `useApi` read → `ErrorBox` with retry (notes panel,
  measurements, attachments, reviews). No infinite spinners: every
  `Skeleton` branch has an error branch and an empty branch.
- Failed import → per-file `error` state + retry/cancel; scene intact;
  global error box unaffected. Verified mocked (junk STL) + real
  (junk STL, truncated GLB).
- Unknown/inaccessible deep-link asset → explicit error panel with
  the reason (not an empty state). Verified mocked.
- Failed save (measurement/note) → `submitError` shown, draft
  preserved in the input, list untouched. No false success (buttons
  disable while busy; success path requires the awaited response).
- WebGL unavailable → `ViewerFallback` (no canvas, asset metadata
  stays readable). Context lost → overlay with explanation + reload
  action (no dead canvas, no silent freeze). Verified by code path;
  real-context-loss not forced in tests (stated).
- Unmount during load: async completions guard via mounted-ref where
  the pre-existing code had it (`deepLoadedFor`, `fittedCount`);
  `loadCaseAsset` post-unmount `setState` is a React no-op warning at
  worst (React 18+ no-ops safely) — noted, not changed (no defect
  demonstrated).
- No unhandled promise rejections in new flows (`void` + try/catch on
  all fire-and-forget paths); pageerror assertions green across all
  mocked + real Studio runs.
- No duplicate requests: queue serializes imports; export buttons
  disable while exporting; save buttons disable while saving.
- No event-listener leaks added: hover/pointer listeners removed on
  unmount; ResizeObserver/IntersectionObserver disconnected (verified
  in dispose path).
