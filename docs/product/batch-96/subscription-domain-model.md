# Subscription Domain Model (Batch96)

- Table `saas.SaasSubscriptions`: SubscriptionId (PK), OrgId, Revision, PlanCode, Status, StartedAtUtc, EndedAtUtc?, ExternalRef? (billing-provider reference, always null — no provider configured), Reason?, CreatedAtUtc, CreatedByMembershipId. Unique `(OrgId, Revision)`; latest revision is current; history preserved (test: `Subscription_Change_Appends_Revision_History`).
- Statuses: Draft, PendingActivation, Active, PastDue, Suspended, CancellationPending, Cancelled, Expired. `PastDue`/`CancellationPending` require a billing provider (none exists) → rejected with Conflict (blocked, not invented).
- Allowed transitions: Draft→Active|Cancelled, PendingActivation→Active|Cancelled, Active→Suspended|Cancelled|Expired|Active, Suspended→Active|Cancelled, *→Expired, same→same. Everything else → Conflict.
- Separate from clinic finance: lab invoices (`billing.*`) record dental work owed by clinics; SaaS subscriptions record platform metadata. No shared tables, no shared sums, no currency conversion (there are no amounts at all).
