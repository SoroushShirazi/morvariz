# Dental Workflow Visibility (Batch109)

Every saved artifact is inspectable where it was created AND from its parent context:
- Measurements → Studio list + case history; Review notes → Studio thread + case notes; Handoffs → Studio list + JobPack/production; Inspections → QC + case; Shipments → case shipments tab + dispatch list; Invoices → case + finance; Movements → inventory + case materials; Invites/roles → members + audit; Asset versions/roles → Studio manifest + case files + history.

Nothing persists invisibly: the audit trail (`AuditEvents`, TenantId-scoped) records authz denials, role changes, issues, handovers, payments. No toast-only confirmations exist in audited flows (mutations refresh lists + timelines).
