# Roles & Permissions — Morvariz

**Authority:** this file owns the *permission catalog and role matrix*. Permission strings here are
normative (`area.verb`); code policies MUST reference these exact strings. Role names are defaults —
organizations may rename roles but MUST NOT invent semantics outside this catalog without an ADR.
`[C]` confirmed · `[P]` proposal. Scoping (INV-001/003): role ≠ access; every check =
`permission + tenant + (branch/dept scope) + resource ownership`.

## 1. Permission catalog (verbs separated by design)

| Area | Read | Create | Update | Delete/Retire | Approve/Gate | Assign/Manage | Export |
|---|---|---|---|---|---|---|---|
| cases | `cases.read` | `cases.create` | `cases.update` | `cases.cancel` | `orders.approve` | `cases.assign` | `cases.export` |
| catalog | `catalog.read` | `catalog.manage` | `catalog.manage` | `catalog.retire` | `pricing.approve` | — | `catalog.export` |
| pricing | `pricing.read` | `pricing.manage` | `pricing.manage` | — | `pricing.approve` | — | — |
| assets | `assets.read` | `assets.upload` | `assets.version` | `assets.delete` | — | `assets.share` / `assets.retention-manage` | — (+`assets.download` separate grant) |
| workflow | `workflow.read` | `workflow.manage` | `workflow.manage` | — | `workflow.publish` | `production.assign` | `production.export` |
| tasks | `tasks.read` | `tasks.create` | `tasks.update` | `tasks.cancel` | `minutes.approve` | `tasks.assign` | — |
| meetings | `meetings.read` | `meetings.organize` | `meetings.organize` | `meetings.cancel` | `minutes.approve` | — | — |
| design | `design.read` | `design.upload` | `design.review` | — | `design.decide` (internal) / `portal.approve` (dentist) | `messages.internal` / `messages.customer` | — |
| quality | `quality.read` | `quality.inspect` | `quality.inspect` | — | `quality.override` (audited) | `capa.manage` | `quality.export` |
| inventory | `inventory.read` | `inventory.receive` / `procurement.request` | `inventory.adjust` (audited) | — | `procurement.approve` | `procurement.order` | `inventory.export` |
| equipment | `equipment.read` | `equipment.manage` | `maintenance.execute` | `equipment.retire` | — | `downtime.record` | — |
| finance | `finance.read` | `finance.quote` / `finance.invoice.issue` | — (issued immutable) | — (`credit` path) | `finance.credit.issue` / `finance.refund` | `finance.payment.record` / `finance.payment.allocate` | `finance.export` |
| shipping | `shipping.read` | `shipping.dispatch` | `shipping.confirm` | — | `shipping.claim-manage` | — | `shipping.export` |
| crm/support | `crm.read` | `crm.write` | `crm.write` | `crm.deactivate` | `support.manage` | `support.assign` | `crm.export` |
| notifications | `notifications.read` | `notifications.manage-templates` | `notifications.manage-templates` | — | `notifications.broadcast` | — | — |
| automation | `automation.read` | `automation.manage` | `automation.manage` | `automation.disable` | `automation.approve-gate` | — | `automation.export` |
| ai | `ai.read` | `ai.execute` | — | — | `ai.approve-actions` | — | — |
| reports | `reports.view` | `reports.schedule` | `reports.schedule` | — | — | — | `reports.export` (audited) |
| knowledge | `knowledge.read` | `knowledge.manage` | `knowledge.manage` | — (archive instead of delete) | `knowledge.approve` | `knowledge.verify` | — |
| subscriptions | `subscription.view` | — | `billing.manage` (platform) | — | — | — | — |
| saas | `saas.read` | `saas.manage` (provision/subscription/entitlement/export per-org) | — | — | — | — | — |
| integrations | `integrations.read` | `integrations.manage` | `integrations.manage` | `integrations.revoke` | `imports.execute` | `webhooks.manage` | — |
| partners | `partners.read` | `partners.manage` | `partners.manage` | — | — | `webhooks.manage` (subscriptions/deliveries) | — |
| users/org | `users.read` | `users.invite` | `users.manage` | `users.suspend` | `roles.manage` / `ownership.transfer` | `organization.manage` / `branches.manage` | `users.export` |
| audit/platform | `audit.read` | — | `retention.manage` | — | `platform.admin` | — | `audit.export` |

Notes: `*.delete` on business/history aggregates is intentionally absent — retire/cancel/credit paths
replace physical deletion (INV-014/019). `assets.download` is a per-grant check, not just a role flag.

## 2. Role matrix (default bundles; R read · C create · U update · A approve/gate · S assign/share · X export)

| Capability group | SysAdmin (platform) | Lab Owner | Lab Manager | Production Mgr | Reception/Intake | Customer Service | Dentist/ClinicMgr (portal) | CAD Designer | Technician/DeptLead | Quality Inspector | Inventory/Procurement | Equipment Tech | Accountant/Finance | Shipping Op | Meeting Organizer | Auditor (read-only) | Integration Svc | AI principal |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| cases R/C/U | — | R/C/U | R/C/U | R | R/C/U | R/U-notes | R own-clinic/C | R assigned | R assigned | R | — | — | R | R dispatch-set | — | R | scoped | scoped-retrieval |
| cases cancel/assign | — | S+A | S+A | assign | — | — | — | — | — | — | — | — | — | — | — | — | — | — |
| orders.approve | — | A | A | — | — | — | — | — | — | — | — | — | — | — | — | — | — | proposal only |
| catalog/pricing | — | R+A | R/U | R | R | R | R applicable | R | R | R checklist | — | — | — | — | — | R | — | — |
| assets up/dl/share | — | full | U/share | R | upload+R | R cust-vis | upload+R own/dl own | upload+R | R assigned | R evidence | — | — | — | — | R attach | — | scoped | redacted |
| workflow/production | — | R | R | full+publish-prop | — | — | — | — | R/U assigned | gate-read | — | downtime-in | — | — | — | R | — | — |
| tasks/meetings | CU org-wide | full | full | full | C/U own | C/U own | C portal-msgs | C/U own | C/U own | C/U own | C/U own | C/U own | C/U own | C/U own | organize+A-minutes | R | — | propose |
| design decide | — | A-internal | A-internal | — | — | — | A-portal own | submit | — | — | — | — | — | — | — | R | — | — |
| quality inspect/override | — | inspect+A-over | inspect | — | — | — | — | rework-exec | rework-exec | inspect (override separate) | — | — | — | — | — | R | — | — |
| inventory/procure | — | full | approve | — | — | — | — | — | consume-report | — | full | parts-use | — | — | — | R | — | — |
| finance | — | R | R | — | — | R balance-view | R own-invoices | — | — | — | invoice-match | — | full (refund separate A) | — | — | R | scoped-events | proposal only |
| shipping | — | R | R | — | — | R track | R own-track | — | — | — | — | — | — | full | — | R | carrier-scoped | — |
| notify/auto/ai | — | manage | manage | manage-tasks | — | broadcast-prop | preferences | — | — | — | low-stock-rule | due-rule | — | — | reminders | R | — | execute-scoped |
| reports/audit | platform-health | view+X | view+X | view | view | view | view own+X own | — | — | view+X | view+X | view | view+X | view | view | R+X-audit | — | — |
| users/org/subscr | platform-admin | owner-xfer | invite/manage | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — |

Portal rule **[C]**: dentist sees ONLY own clinic's cases/orders/visible messages/files/invoices/notifications;
internal notes, non-shared files, other clinics' data are invisible AND unreachable (API-enforced, tested).
Service/AI principals get minimal scopes + expiry + audit; AI write = proposal (INV-025).

## 3. Scoping rules
1. Membership scope may narrow to branch/department: a technician in Dept A cannot transition Dept B stages
   even with `production.assign` unless cross-scope granted + audited.
2. Resource ownership: `technician` acts on assigned cases/tasks; `dentist` on own clinic; `accountant` on
   org finance (all clinics) but never cross-tenant.
3. Separation of duties **[P]**: `quality.inspect` ≠ `quality.override`; `finance.payment.record` ≠
   `finance.refund` approve; `workflow.manage` ≠ `workflow.publish` (publisher = second pair of eyes).
   Final SoD pairs locked in M04.
4. Export is never implied by read: every X above needs its own grant + audit (INV-022).

## Examples
- **Success:** lab manager with `cases.assign` + Dept scope A assigns zirconia case to senior ceramist; history + event recorded.
- **Failure (escalation):** technician calls `quality.override` → 403 (not held), audit `authorization.denied`; inspector with override + reason succeeds, NCR references override ID.
- **Edge:** dentist is also lab owner of a DIFFERENT tenant → portal shows clinic data only under clinic membership; owner powers apply only in own tenant session (membership selected per session, INV-001).
- **Concurrency:** two managers grant `roles.manage` conflicting edits → second 409; permission set never half-written.
