# Remaining Demo Blockers (Batch108)

## P1 — blocked, not worked around
1. **No `cloudflared`**: temporary public sharing cannot be exercised or offered until the owner installs it. Script + docs ready; no traffic was exposed anywhere in the meantime.

## P2 — owner-side steps (procedures written, execution needs the owner's hardware)
2. Physical phone pass (login → case → chart → Studio → task → upload photo) on iPhone + Android.
3. PWA install-prompt screenshot + standalone launch check.
4. Windows Firewall private-allow rule for the preview port (one-time, documented).
5. QR scan from a real camera (ASCII QR printed; phone decode untested).

## Accepted limitations (not blockers)
- Guest served by vite dev (not a hardened prod host) — fine for 1:1 trusted demos, not for open exposure.
- No portal/dentist demo account (Dentist role exists; invite flow for a clinic user is unseeded — deliberate scope cut, documented).
- No finance gateway, no email/SMS delivery, no carrier tracking (all F-class, all displayed honestly).
- Pins/recents device-local; dashboard has no push; PWA has no offline data (all by design).
- Backend suite not re-run (shared-DB reset risk; last green cited with provenance).
