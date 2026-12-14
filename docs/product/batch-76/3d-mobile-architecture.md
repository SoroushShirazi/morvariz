# Batch76 — 3D Mobile Architecture (Pillar B)

## Gesture ownership (ModelViewport.tsx)
- `touch-action: none` restricted to the WebGL canvas (page keeps default
  manipulation; no global zoom/accessibility breakage).
- Explicit `OrbitControls` mapping: one finger ROTATE, two fingers DOLLY_PAN
  (previously defaults — now a documented contract; single-finger pan
  deliberately unbound so orbit never fights scroll intent).
- Pointer handlers unchanged (down/up ≤4px tap detection); dblclick → fit
  (skipped while measuring so a rapid second point never reframes).

## Viewport lifecycle (same file)
- Pixel ratio: capped `min(dpr, coarse?1.5:2)`, re-evaluated on every resize
  (previously fixed at mount — stale after cross-monitor moves).
- Suspend on hidden tab / off-screen (`visibilitychange` +
  `IntersectionObserver`); RAF chain ends cleanly and resumes; reduced-motion
  on-demand path untouched.
- Cleanup extended: `dblclick`/visibility/observer listeners removed;
  Line/LineSegments geometries+materials disposed on unmount (grid, axes,
  overlay lines previously leaked); overlay groups disposed on model
  remove/replace (previously bare `.clear()`).

## Mobile workspace (Studio.tsx)
- Tools panel collapsible on phones (`Show/Hide tools`, `lg:` always open);
  viewport stays full-width first.
- Camera toolbar: single scrollable row with edge fade on mobile, wraps on lg.
- Last-applied preset indicated (dot + `aria-pressed`); Fit/Frame/Screenshot
  unchanged; Fullscreen toggle with inline unavailable note on denial.
- Canvas keyboard focus ring (`.studio-canvas:focus-visible`); mount keeps its
  localized `viewportLabel`.
