# Participant and Authorization Plan

Classification: DECISION REQUIRED (all authorizations) | VERIFIED (role model)

## Role mapping to the actual model (no invented roles)

| Pilot role | Actual permission basis | Access |
|---|---|---|
| Laboratory administrator | owner / `Administrator` (`users.*`, `roles.manage`, `organization.manage`, `branches.manage`, `audit.read`) | Full org admin within pilot org |
| Laboratory manager | custom role (non-escalating grants) | Cases/tasks/production oversight |
| Designer | `cases.read/update`, `design.*`, `assets.*` | Studio, approvals, revisions |
| Production operator | `tasks.*`, `production.*` | Task queue, status transitions |
| QC operator | `quality.read/inspect` (+`override` only if explicitly granted) | Inspections, fails with reasons |
| Inventory personnel | `inventory.*` (as granted) | Stock, reservations, receipts |
| Clinic administrator | portal `Dentist` ceiling + roster match | Own-clinic cases/orders/files |
| Clinic user | `portal.read` (+`orders.create` for drafts) | Own-clinic visibility + drafts |

No department layer, no support/impersonation roles (do not invent). `platform.admin` unenforced — no cross-org admin exists.

## Required authorizations (all DECISION REQUIRED — none granted)

Product-owner approval for: pilot itself, laboratory selection/contact, real account creation, invitations, any data beyond synthetic demo fixtures, payment touch, provider enablement, on-site observation consent, feedback collection scope, communication templates. Training needs per role are outlined in `user-training-package.md` (guides only — no sessions scheduled, no participants contacted).

## Guardrails

Least privilege (ceiling for clinic users; no owner grants to pilot users unless the lab admin is the owner by provisioning); no shared credentials; access revoked via suspend/remove + `TokenVersion` invalidation at pilot end; every grant audited.
