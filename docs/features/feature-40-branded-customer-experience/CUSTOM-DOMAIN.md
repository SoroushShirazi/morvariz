# Feature 40 — CUSTOM-DOMAIN.md

## Lifecycle

`Draft` (not used as a stored state; registration starts at `Pending`) →
`Pending` (challenge issued, 48h TTL) → `Verified` | `Failed` (attempt
recorded, retry allowed up to 5 attempts) → `Disabled` → `Removed`.
`Active` exists in the state machine but is unreachable while
`Branding:CustomDomainActivationEnabled` is false (default; no flag exists
in any shipped config). Activation is refused with an explicit 409 message.

## DNS verification

1. Server generates 32 random bytes (base64url challenge value).
2. UI shows `_brandverify.<host> TXT "<value>"` + expiry.
3. On verify: attempt++ → real `DnsClient` TXT lookup of the challenge name
   (8s timeout) → exact-value match ⇒ Verified (audit), else Failed with
   `dns-error`/`mismatch`/`expired` (audit).
4. Retries allowed; attempts capped; challenge expires after 48h.

Only an exact record match verifies — NXDOMAIN/timeouts fail honestly.
No DNS response is ever treated as success without the expected value.

## Host resolution

`BrandingHostResolver.ResolveOrgIdAsync(host)`: normalize (lowercase, strip
port/trailing dot) → look up `Active` rows only → owning org or null.
The portal branding endpoint ignores untrusted Host for content and 403s
when the host maps to a *different* org. `X-Forwarded-Host` is never read
(no forwarding trust configured — single-host deployment).

## Infrastructure requirements (external gap)

Activation additionally needs: DNS routing to the app, reverse-proxy
hostname registration, per-host TLS issuance, and host-based request
routing. None exist in this deployment (single host, no proxy trust, no
cert automation). Status: **environment-blocked**; the lifecycle up to
Verified is fully implemented and tested, activation honestly refused.

## Security

Hostnames normalized (IDN→punycode, reject scheme/path/port/IP/
localhost/private/reserved/platform suffixes); global uniqueness via
unique index + blind 409 on concurrent claim (no enumeration — same message
whether we own it or another org does); challenge values public-by-design
(DNS) but never on public endpoints; audit on add/verify/fail/disable/
remove; rate cap 5 attempts; host-header and forwarded-host spoofing tested.
