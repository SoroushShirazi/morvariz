# Demo Integration Safety (Batch108)

Reviewed integrations for external side effects in Demo (`Development` profile, Demo DB):

| Integration | Configured in Demo? | Behavior | Guest sees |
|---|---|---|---|
| Email delivery | No provider (dev-inbox file sink) | confirm/invite tokens land in API `dev-inbox/` — used by seed, never sent | real UI state (pending invitations listed) |
| SMS/OTP | Dev pepper only | no real SMS; mobile-link UI shows linking state honestly | no fake "sent" claims |
| Payments/finance gateways | None | invoices + server PDF only; record-payment is ledger math, no PSP call | no fake charges possible |
| Shipping carriers | None | manual `CourierManual` + tracking ref; no carrier API | honest manual flow |
| Partner webhooks | No subscriptions seeded | nothing fires | Integrations page shows disconnected state |
| CAD/CAM machines, printers | None | no connectors exist in product | nothing presented |
| Cloud storage / AI | None in Demo path | assets on local filestore; AI endpoints unconfigured | no simulated AI output |
| PWA push | Not wired | in-app notifications only | not advertised |

Rule enforced: anything marked F in the readiness matrix renders its real disconnected/empty state with explanation — no simulated provider responses anywhere (searched: no mock success toasts in demo-reachable flows).
