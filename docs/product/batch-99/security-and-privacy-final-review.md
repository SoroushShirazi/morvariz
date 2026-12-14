# Security & Privacy Final Review (Batch99 — fresh, independent)

Tenant isolation re-verified live (batch97 E2E-10 4/4 this stack) + backend cross-org suites in 559. Permissions: admin/member/branch/dentist/tech/operator/inspector/inventory/procurement/finance/partner exercised across suites; no new grants; `platform.admin` still capability-free; portal ceiling intact (portal 8/8).
Files: allowlist + sniffing + org namespace + ownershipLIVE (portal file specs); traversal/enumeration guarded by key construction; export perm-gated. Privacy: URLs carry IDs only; logs redacted + correlation IDs; notifications recipient-pinned; exports scoped; webhooks carry narrow projections; no support backdoor; AI deterministic-local.
Open: pen-test/vuln scan, DPO/legal review (HR-05/06), rotation ceremony, grandfathering removal. No compliance claims; real-patient pilot requires human reviews first.
