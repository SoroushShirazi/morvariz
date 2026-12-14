# Demo Account & Permission Matrix (Batch108)

Source of truth: `GET /roles/permissions` (live catalog) intersected at seed time; roles below as seeded in Demo DB.

| Capability | demo.owner (Owner) | demo.tech (Technician) |
|---|---|---|
| cases.read/create/update | full (owner bypass) | read only (`cases.read`) |
| cases submit/accept/revise/complete | yes | no (409/403 — real SoD) |
| tasks read/create/update + comments | full | yes (`tasks.read/create/update`) |
| production assign/operations | full | assign via tasks; ops under task scope |
| quality read/inspect | full | yes (`quality.read`, `quality.inspect`) |
| quality override | owner (audited) | no |
| inventory read/receive | full | read only (`inventory.read`) |
| finance read/invoice issue | full | no |
| shipping dispatch/confirm | full | no |
| catalog/pricing read | full | no (Technician has no catalog grant — deliberate least privilege) |
| users read/invite/manage | full | read only (`users.read` — roster names) |
| roles/audit/saas | full | no |
| notifications | full | read |

Evidence: live matrix — owner-cases-foreign-org→403, tech-cases-own-org→200, tech-members-list→200 (users.read), anon→401. Technician login verified in mobile FA screenshot (`demo-fa-tech-mobile.png` shows scoped bottom nav).
