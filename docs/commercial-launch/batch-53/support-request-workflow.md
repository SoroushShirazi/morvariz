# Support Request and Incident Workflow

Classification: DESIGN DECISION (no code built) | VERIFIED (existing surfaces mapped)

A real customer-visible support feature does not exist. The existing `SupportTicket` (case-bound lab complaints: Request/Complaint/Correction/DeliveryFollowUp, org+clinic scoped, blind 404s, `support.*` perms, audited) is a LABORATORY workflow object — repurposing it as a customer helpdesk would corrupt its domain meaning and tenant/clinic semantics. Do not extend it for this purpose.

Decision: NO new customer-visible ticketing subsystem in Batch 53 (would duplicate Job/Case/ProductionTask concepts without approved data model, ownership, permissions, and audit contract — all required before building). Support intake runs on the operator's external tracker (EXTERNAL decision) with mandatory fields: org reference, reporter role, severity, record IDs, correlation IDs, reproduction, impact. Internal engineering issues, security incidents, infrastructure incidents, feature requests, and commercial inquiries are triaged into separate classes with separate owners (support ≠ incident command ≠ product). Support impersonation stays forbidden (no capability exists).
