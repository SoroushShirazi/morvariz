# Performance & Rendering Review (Batch107)

- No new dependencies; no 3D imports in shell (Studio stays route-lazy).
- Nav list never remounts on route change (app-shell assertion holds); group toggle re-renders only the sidebar subtree; search filters 39 rows in-memory (no API per keystroke).
- Jitter guard intact: `transition-property` excludes transform; links have no translate on hover (pixel-geometry specs green EN+FA).
- Scroll: aside `overflow-y-auto` independent of main; scroll-lock only while drawer open; listeners cleaned up.
- Prefs I/O: localStorage reads on mount + account change only; writes on explicit toggle.
- tsc clean; vite build green (see master report); mocked full suite 3.9 min, no flakes across reruns.
