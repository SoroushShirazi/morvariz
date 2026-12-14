# Feature 40 — SECURITY-REVIEW.md

## Threat scenarios and mitigations (all verified by tests unless noted)

1. **Cross-org read/write** — blind 403/404s on every endpoint; tested both
   directions (staff GET/PUT/publish, logo assign of foreign asset → 404).
2. **Cross-org logo access** — asset org revalidated on assign/preview/
   download/publish; portal serves published refs revalidated per request.
3. **Cross-org domain claim** — global unique index + blind 409; same
   message whether owned by us or another org (no enumeration); tested.
4. **Domain enumeration** — list is org-scoped; resolve endpoint has no
   public surface (only the guarded portal check).
5. **Host-header spoofing** — Host never selects content; spoofed Host to an
   unknown domain returns own branding (tested); to another org's domain
   would 403 (Active domains cannot exist here, so only the null path is
   live-tested; resolver unit-tested for the Active mapping).
6. **Forwarded-host spoofing** — `X-Forwarded-Host` never read (no forwarding
   trust configured); tested implicitly (no code path exists).
7. **DNS rebinding / unsafe resolution** — bounded 8s timeout, exact-match
   only, no CNAME chasing logic of our own (DnsClient default policy).
8. **SSRF** — no server fetch of org-supplied URLs anywhere (no external
   logo URLs; DNS only to the challenge name).
9. **Stored XSS** — display/welcome/footer rendered as text (React escaping
   + `dir=auto`); email bodies plain text; no HTML injection surface.
10. **CSS injection** — hex-only colors (`^#[0-9a-fA-F]{6}$`), normalized
    server-side; tokens applied as CSS variables, never as rules/selectors.
11. **SVG/script payload** — SVG rejected (no sanitizer exists); raster only
    via signature-sniffed pipeline; dimension bounds parsed, not executed.
12. **Asset IDOR** — blind 404s on foreign/missing/deleted assets at every
    assignment, publish, preview and download step.
13. **Cache leakage** — no shared caches (API is no-store; provider state is
    per-component and cleared on context change/logout).
14. **Domain takeover** — takeover requires Active; Active unreachable
    without the infra flag; re-verification required after any change
    (challenge rotates per registration).
15. **Duplicate concurrent claim** — pre-check + unique index + blind 409.
16. **Expired verification token** — 48h TTL enforced; expired ⇒ Failed.
17. **Token reuse** — single challenge per domain row; attempts capped at 5.
18. **Org-switch race** — provider state keyed to caller's org per request;
    frontend clears branding on context change/unmount; E2E switches orgs
    and asserts no leakage.
19. **Stale frontend permission** — server revalidates per request; UI 403s
    surface the forbidden state (tested with a no-permission role).
20. **Unverified custom-domain access** — unverified domains never resolve
    (resolver only maps Active); portal falls back to canonical.
21. **Public endpoint leakage** — no anonymous branding endpoint exists.
22. **Unsafe email sender config** — no sender customization offered.
23. **Information disclosure** — error responses are problem+json without
    stack traces; challenge values only on Pending/Failed staff views.

## Remaining risks

- DNS resolver availability: verification depends on outbound DNS; failure
  mode is honest (Failed + reason), never a false success.
- Logo pipeline relies on store allowlist config; misconfiguration fails
  closed (upload rejected).
- No CSP header exists deployment-wide (pre-existing, deliberate); branding
  adds no new script/style vectors (variables + text only).
