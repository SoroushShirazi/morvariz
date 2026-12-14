# Navigation Architecture (MP02 deltas on Batch107)

Additive only: recording effect (location → org-scoped route key, permitted-only) + Recent section (`.recent-link`, deliberately NOT `.sidebar-link`: exactly one active marker, stable link counts, jitter guard untouched) + `activeKey` in nav prop + `routeKeyOf('') → 'home'` fix (index route previously unkeyed). No registry changes, no route changes, no breakpoint changes.
