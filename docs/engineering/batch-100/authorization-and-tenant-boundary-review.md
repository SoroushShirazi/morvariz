# Authorization & Tenant Boundary Review (Batch100 — fresh)

UI visibility ≠ authz (nav hides, server decides) — verified. Endpoint authz (group RequireAuthorization + per-route perms) + service perm/resource checks + org anchor + EF filters + blind-404s — verified live (E2E-10 pattern re-run this batch via batch97 spec). Cross-resource chains validated (case→asset→version→handoff→task→inspection→NCR→invoice→shipment→tenant→branch→warehouse). `platform.admin` capability-free; portal ceiling intact. No new bypass; the two new arch rules lock the boundary statically (10/10 green).
