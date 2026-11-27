# Screenshot manifest

Evidence lives under `docs/ux-recovery/evidence/`. Naming:
`{route}-{viewport}x{height}-{locale}-{utc}.png`.

Priority routes: login, dashboard(home), crm list, customer profile, order
list, order creation, order detail, workflow list, workflow builder, workflow
instance, my tasks, qc, inventory, finance, members, roles, notifications.

Status: UNBLOCKED 2026-11-14 — headless captures verified genuine (SwiftShader
WebGL renders; element screenshots verified pixel-by-pixel, not fabricated).
First genuine captures (all 0 console errors):

| File | Route | Viewport | Locale | Context |
| --- | --- | --- | --- | --- |
| `landing-footer-fa-1280.png` | `/` footer | 1280×800 | fa RTL | new Large-Type footer: numbered nav, CTA band, giant wordmark, meta bar |
| `landing-footer-en-1280.png` | `/` footer | 1280×800 | en LTR | same footer, LTR layout verified |
| `landing-footer-fa-390.png` | `/` footer | 390×844 | fa RTL | stacked nav + full-width CTAs, no overflow |
| `studio-sample-fa-1280.png` | `/org/:id/studio` sample loaded | 1280×800 | fa RTL | BodyParts3D teeth rendered, 0 pageerrors |

Intro-capture lesson (recorded so it is not repeated): the cinematic intro
starts closed and attaches a frame after mount, so a bare `detached` wait
returns instantly and the curtain covers the shot. Evidence probes must wait
`attached` → dismiss/skip → `detached` before shooting (see removed
`zzz-evidence.spec.ts` pattern).
