# Phase 36 — Partner portal

## Existing portal (audited, reused)

The application already has a dedicated clinic portal at `/portal`:

- `/portal` — clinic-scoped case list.
- `/portal/order` — clinic order draft creation.
- `/portal/cases/:caseId` — customer-safe case detail, notes, files, shipments.
- `/portal/cases/:caseId/presentation` — clinic-audience presentation.
- `/api/v1/portal/*` — server-forced clinic scope, `portal.read` and
  `portal.orders.create`; other clinics are blind 404s.
- Customer-safe fields only: no prices, internal notes, staff identity, workflow
  internals or NCR investigations.

The new account pages are internal CRM only (`/org/{orgId}/customer-accounts`);
they are **not** portal pages and do not grant portal access.

## Phase 36 changes in this slice

- No portal route was added or removed.
- No portal access rule was changed.
- Account lifecycle is deliberately **not** yet wired into portal authorization.
  Current portal authority remains membership + clinic portal scope.
- The existing portal is reused as the future account-context surface.

## Portal account-context gap

The specification expects portal users to see their authorized account, switch
clinics and see only authorized cases. The current portal has one server-forced
clinic scope per membership; multi-clinic switching is not implemented. This is
future Stage 2/3 work.

## Customer-visible production/delivery status

Not changed in this slice. Existing case/shipment projections remain
authoritative; no CRM status was invented and no internal production detail was
exposed.

## Responsive/localization

The existing portal and the new internal account pages use the shared responsive
shell and four-locale dictionary. The Phase 36 account UI supports RTL/LTR and
keyboard-accessible form controls. No new portal screenshot is claimed.

## Not implemented

- Account/clinic switch inside the portal.
- Portal account administration by a clinic administrator.
- Portal service requests.
- Portal conversation center.
- Account-status-driven portal suspension/closure.
- Customer-visible production projection beyond the existing case/shipment data.
