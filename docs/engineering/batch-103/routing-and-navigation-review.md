# Routing & Navigation Review (Batch103)

Guards: RequireSession (session) + perm-filtered nav (presentation) + orgId route anchor checked server-side. Direct navigation: deep links work (chart route verified mocked+documented); invalid IDs → blind 404; stale IDs → refetch proves absence. Back/Forward native; logout → gate; unknown → /gate funnel; SPA fallback excludes /api+/health. Navigation during save: allowed, no destructive auto-behavior. No route duplicates; no dead routes (all render; verified by mocked suite visiting key routes). Frontend guards never treated as security boundaries.
