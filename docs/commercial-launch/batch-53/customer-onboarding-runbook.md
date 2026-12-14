# Customer Onboarding Runbook (Repeatable Process)

For each stage: owner | information | permission | application function | external dependency | completion evidence | failure/recovery. No real organizations created in-batch (all DECISION REQUIRED authorizations pending).

1. Customer authorization + commercial agreement — Owner: Product/Finance/Legal (DECISION REQUIRED). Evidence: signed agreement on file. Failure: stop; no provisioning without it.
2. Organization provisioning — Owner: platform operator. Function: `POST /api/v1/orgs/` (memberless) or operator-executed `CreateAsync`. Evidence: `orgId` + `organization.created` audit. Recovery: verify uniqueness (`NameExists` 409 path); never hand-edit.
3. Initial administrator setup — Owner: operator + customer admin. Function: owner membership + `Administrator` role seed. Evidence: membership row + role grants audit. Failure: re-invite (removed members must be re-invited; no un-remove).
4. Organization profile — Owner: customer admin. Function: legal name, time zone, branches. Evidence: read-back + audit.
5. Memberships — Owner: customer admin (`users.invite`). Evidence: invite/accept audit rows. Failure: expired token → re-invite; wrong clinic scope → revoke + re-invite with roster match.
6. Roles — Owner: customer admin (`roles.manage`; non-escalation enforced). Evidence: `role.*` audit.
7. Clinics — Owner: customer admin (`crm.write`). Evidence: clinic rows + dentist roster. Failure: deactivate (blocked while open orders exist).
8. Laboratory configuration — catalog items, price lists, skills, equipment, locations. Evidence: list-backs. Limits: no per-site stock, no QC templates (do not promise).
9. Integrations — none available; record N/A explicitly (do not attempt provider setup).
10. Operational verification — smoke: login → org read → case read → queue depths; one negative probe (cross-org 404). Evidence: checklist sign-off.
11. Administrator orientation — training package walkthrough (Batch 51 guides). Evidence: sign-off.
12. First case submission — clinic draft → submit (portal). Evidence: case ID + event trail.
13. First supported workflow — full path per §7 Batch 51 map. Evidence: terminal state + complete trail.
14. Handover — credentials rotated to customer ownership, operator access removed/re-scoped, support channel opened. Evidence: membership audit + handover record.
