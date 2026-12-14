# Role-Based Product Experience (All Actually-Existing Roles)

Classification: VERIFIED (each role maps to real perms + suites; no platform admin exists)

- Platform administrator: DOES NOT EXIST (no capability; nothing to review).
- Organization administrator (owner/`Administrator`): full per-org control incl. transfer (owner-only), roles, branches, audit — suites green.
- Laboratory manager: workload/queue/case/task/manufacturing/QC/analytics visibility — all readable; assignment/mutations perm-gated and understandable.
- Designer: studio + measurements + threads + revisions + approvals with exact versions — version context always shown.
- Production operator: assigned work, transitions with reason/note guidance, failure 422s explain the rule, rework linkage visible.
- QC operator: pending lists, record flow (fail-needs-reason), history preservation, summary rates.
- Inventory personnel: items/locations/balances/movements/demand/reservations/lots with UQ/OpKey safety nets.
- Clinic administrator/user: own-clinic cases/orders/files/notes/approvals; redacted DTOs; no staff internals; next actions (submit, approve, request-revision) clear from states.
Every role can determine its next step from states + validation messages; error recovery paths documented in troubleshooting guide. No role confusion found.
