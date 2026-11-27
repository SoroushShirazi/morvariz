# Organization & Identity Review

Classification: VERIFIED | FIXED (Batch 57 note-guard completes REQ-ORG-01)

Provisioning (memberless first-org → owner + 3 seeded roles), admin assignment, membership lifecycle (invite/hash/TTL/roster/ceiling → accept → suspend/remove/re-activate-Suspended-only → TokenVersion invalidation), roles (non-escalation, ceiling), clinic associations (dentist roster + portal scope), configuration (time zone, branches), suspension (writes blocked incl. Batch 52 5-service + Batch 57 note fix; reads preserved; HR/identity admin intentionally unguarded with recovery rationale), reactivation (no API — direct-store/test-only; decision open), subscription association (absent — manual process), revocation (status + TokenVersion → 401; refresh-reuse family revoke). Switching = re-login per org (no privilege carryover — suite-proven). No impersonation, no platform admin capability, no second provisioning system. All actions audited + exportable.
