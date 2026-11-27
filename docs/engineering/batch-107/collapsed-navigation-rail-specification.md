# Collapsed Navigation Rail Specification (Batch107)

Trigger: viewport < 1280px (forced) or user collapse on wide screens (persisted `navCollapsed`, per-account).

- 76px icon rail, all 39 permitted links reachable (group headings hidden, links flattened per group with `aria-label` = module name).
- Active item: same `is-active` treatment (accent fill + inline-start indicator), obvious without labels.
- Native `title` tooltips on every icon; no custom tooltip system (no hover-cost, no focus traps).
- Nested/group navigation stays accessible: nothing is nested deeper than group → link; drawer offers the expanded equivalent on demand.
- Collapse control mirrors in RTL; state persists per account via user-scoped prefs; anonymous fallback preserved.
- No route becomes unreachable: rail exposes every permitted dest; labels available via tooltip + drawer.
