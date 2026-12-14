# Security Findings Register

Classification: VERIFIED | FIXED | POTENTIAL | INFORMATIONAL (no CONFIRMED P0/P1)

No P0 (critical compromise/auth-bypass/severe privesc) and no P1 (confirmed cross-tenant exposure/unauthorized high-impact integrity break) were confirmed. One P3 hardening FIXED in-batch; two P2/P3 items remain decision-gated; rest INFORMATIONAL.

| ID | Severity | Component / source | Reproduction | Evidence | Impact if exploited | Regression test |
|---|---|---|---|---|---|---|
| F-01 | P3 FIXED | `SecurityHeadersMiddleware.cs` — API cacheability | `GET /info` → check `Cache-Control` | Before: absent; after: `no-store, max-age=0` + `Pragma: no-cache`; static bundles unaffected (served pre-routing); zero `ResponseCache/ETag` usage | Shared/disk cache retains case/portal/financial payloads | `SecurityAssuranceTests.Api_Responses_Carry_NoStore_Cache_Control` (+ error variant) |
| F-02 | INFO VERIFIED | Auth anti-enumeration | login unknown vs bad-pw | Both `401 authentication.failed`, identical code | No oracle | `SecurityAssuranceTests.Login_Does_Not_Reveal_Whether_Identity_Exists` |
| F-03 | INFO VERIFIED | Upload sniff + traversal | spoof `image/png` w/ text; `../../evil.png` | 422 spoof; sanitized stored name (no `../:/\`) | Malware masquerade / path escape blocked | `SecurityAssuranceTests.Staff_Upload_Rejects_Mime_Spoof_And_Sanitizes_Traversal_Name` |
| F-04 | INFO VERIFIED | Cross-org file download | org B reads org A asset | 404 meta + content | No IDOR | `SecurityAssuranceTests.CrossOrg_File_Download_Is_Blind_404` |
| F-05 | P3 POTENTIAL (gated) | `POST /portal/.../notes` under `portal.read` | dentist posts with read perm | By-design thread, own-clinic scoped + audited | Scope-confined misuse only | Existing `DentistPortalTests` blindness/403 matrix; change needs Product decision |
| F-06 | P2 POTENTIAL (gated) | No AV/malware scan | N/A (capability absent) | Allowlist + sniff only (acknowledged) | Malicious content hosted, not executed server-side | Scanner verdict test required when built; needs Product+infra |
| F-07 | P3 POTENTIAL (gated) | No CSP / no HSTS | headers absent by documented deferral | Vite HMR eval / TLS-at-proxy | XSS/clickjacking residual accepted-small (React escaping + SAMEORIGIN active) | Per-env policy + page verification before enforcing |
| F-08 | INFO | `/info` + health anonymous; `AllowedHosts:*`; 120/min auth limits | probe responses | Ops-needed version/environment; host filter ≠ auth boundary | Fingerprinting only | None (accepted) |

Hypothetical-but-unconfirmed items (SSRF via webhooks, SSTI in PDF renderer, parser RCE) were NOT listed as findings: no webhooks exist, no user fonts/templates reach the renderer, no server-side mesh parsing exists.
