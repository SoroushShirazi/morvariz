# API Contracts & Persistence Design (MP02)

No backend changes were required (verified against the endpoint inventory: effective-permissions read already exists for the 403-aware option filter; login-with-organizationId already selects context; logout already revokes). Hence no new endpoints, no migrations, no API contract doc deltas.

Persistence design (client-side, versioned by construction): `navLanding` = validated key or '' (unknown → home); `navRecent` = array of `{org,key,at}` with shape validation, unknown keys dropped, per-org cap 8, global cap 24, cross-org reads impossible by construction (org filter on read + write). Deletion semantics: record favorites N/A (not built); recent entries referencing revoked modules vanish at render (permitted-dest filter); cleared history is unrecoverable by design (labels only, no business data lost).
