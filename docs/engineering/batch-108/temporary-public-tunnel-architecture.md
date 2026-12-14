# Temporary Public Tunnel Architecture (Batch108)

## Decision
Cloudflare Quick Tunnel is the selected mechanism (temporary hostname, no domain/purchase, HTTPS, local `cloudflared` only). Single public gateway: the Demo WEB (`:5390`) which already gateways the API same-origin. SQL Server, API ports, Swagger, dev internals are never exposed (tunnel targets the web port only).

## Current status: BLOCKED (honest)
`cloudflared` is not installed on this machine (verified 2026-11-05). `scripts/demo/start-demo-tunnel.ps1` therefore fails fast at step 1 with install guidance and opens nothing. This is intentional: never silently substitute an unreviewed free tunnel.

## When installed, the script enforces in order
1. `cloudflared` present; 2. Demo web healthy on `:5390`; 3. prints URL + lifecycle (URL dies with Ctrl+C; hostnames rotate); 4. guest uses least-privilege demo.tech + rotated password; 5. tunnel never auto-starts (explicit command only); 6. stop = Ctrl+C (URL revoked immediately).

## Known limitations (documented for the owner)
Quick Tunnels are dev/test transports: no uptime SLA, no SSE guarantees (the app does not depend on SSE), random hostnames, not a production hosting story. Rate limiting stays on; auth stays mandatory; anonymous demo access is NOT offered.
