# Frontend Hook Test Catalog (Batch104)

useApi: loading→data/error triple, refresh re-fetch, null-path idle, unmount-safe (cancelled flag). useMutation: busy gating (no double-submit — asserted), error surfacing. useAuth/session: boot restore, logout clears. useLang/theme/display: persistence + switching (fa/en suites). RequireSession gate: redirect when unauthenticated. No hook tests internal timers/handles; observable behavior only.
