# SaaS Administration UI (Batch96)

- Route `/org/:orgId/subscription` (nav: Subscription, perm `saas.read`): tabs Subscription (tenant state + current/history + plan catalog + change form), Entitlements (12 features with allowed/denied + source), Usage (live meters with counting rules), Exports (scoped request + manifest list).
- Data: all from `MapSaas` endpoints; no invented prices (plans show feature counts only); unconfigured terms labeled; entitlement ≠ permission explained inline.
- Languages: EN + FA (+ AR, DE) with full key parity (2184 keys each, `check-i18n` green on key-set); RTL/LTR via existing providers; design system reused (Page/Section/Button/Field/TextInput/ErrorBox/Skeleton/Empty).
- Server remains authority: nav hides the entry without `saas.read`, but every action re-checks permission + entitlement + org anchor backend-side.
