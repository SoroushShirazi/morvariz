# ADR-0021 — Delivery service boundary and extraction path

- **Status:** Accepted (owner direction, 2026-11-23)
- **Supersedes:** none
- **Related:** ADR-0001 (Modular Monolith), ADR-0010 (Events/Outbox), ADR-0011
  (Background jobs), ADR-0013 (Audit/observability), ADR-0014 (Secrets),
  ADR-0017 (Authorization)

## Context

Morvariz ships as a per-user Windows application for a single dental laboratory,
with a clean modular monolith (ADR-0001). The delivery subsystem started as a
transactional outbox over the existing durable job queue: business writes and
the "intent to send" commit together, and `JobRunner` performs provider I/O with
retry, backoff, dead-letter and payload redaction.

The owner asked whether the delivery subsystem — and potentially the whole
product — should become an enterprise microservice before the repository is
published to GitHub. The current constraints are material:

- One local installer, one SQL Server database, no container platform and no
  external broker in the supported deployment.
- A small team; a second deployable would add service discovery, a second
  database, cross-service authorization, local installation, backup and
  on-call surface.
- The core domains (cases, production, quality, finance) are transactional and
  benefit from one unit of work. Splitting them now would introduce sagas and
  eventual consistency where the product needs strong consistency.
- The delivery code already has a clean seam: Application-owned contracts,
  `IDeliveryQueue`, `IDeliveryGate`, `IDeliveryThrottle`, `IDeliveryDispatcher`,
  a durable outbox/job row, provider adapters, redaction and a status API.

"Enterprise" is a set of guarantees (idempotency, receipts, observability,
suppression, audit, operator controls), not a process count.

## Decision

1. **Keep delivery in-process for the current product.** It remains a bounded
   module inside the modular monolith. We do not introduce RabbitMQ/Kafka, a
   second service or a second database now.
2. **Make the module extraction-ready.** The Application layer owns the
   contracts; Infrastructure owns EF/providers. No EF or ASP.NET types leak into
   the delivery contracts. The durable job row remains the work item; the new
   `DeliveryMessages` row is the business-readable state.
3. **Harden the guarantees in place** (this ADR's implementation):
   - first-class lifecycle state (`Queued → Sending → Sent/Delivered/Expired/
     Failed/Suppressed/Cancelled`) that survives payload redaction;
   - append-only provider receipts with idempotent `(provider, eventId)` keys;
   - HMAC-authenticated, replay-protected webhook ingress;
   - global channel+recipient-hash suppression for bounce/complaint;
   - provider-agnostic metrics (`enqueued/sent/failed/expired/suppressed/receipts`,
     send latency);
   - platform-operator list/summary/cancel/suppression-removal APIs, gated by
     `platform.admin` **and** the configured operator list (organization
     ownership is not a platform credential), audited.
4. **Extract only when a trigger is met.** Extraction is a new ADR and a
   strangler migration, never a big-bang rewrite.

## Extraction triggers

Extract `Morvariz.Delivery.Service` when at least two of these are true:

- Sustained volume that needs independent scaling (for example tens of
  thousands of messages/day, or queue age/latency that the API tier cannot
  absorb).
- Multiple independent producers (web app, portal, mobile, partner
  integrations) need one central delivery contract.
- Delivery must deploy on a different cadence or be owned by a separate team.
- Provider/compliance isolation (credentials, data residency, vendor audit)
  requires a separate runtime or database.
- A multi-tenant SaaS deployment needs central quotas, suppression and provider
  failover across tenants.

If none is true, extraction adds operational risk without a product benefit.

## Extraction design (when triggered)

- New service `Morvariz.Delivery.Service` with its own `delivery` schema/database
  and the same Application contracts (shared contracts package or generated
  client).
- The monolith keeps its outbox; an outbox relay publishes `delivery.requested`
  to RabbitMQ/Azure Service Bus (or HTTP/gRPC for a first single-node cutover).
  No distributed transaction: the outbox is the handoff, idempotency keys make
  redelivery safe.
- The service owns providers, templates, retries, receipts, suppression and the
  status API; the monolith talks through `IDeliveryClient` (HTTP/gRPC) or an
  event publisher behind the existing `IDeliveryQueue` adapter.
- Migrate with shadow mode → compare status/receipts → cut over; keep the
  in-process path for the Windows installer until a hosted deployment exists.
- Security: mTLS or signed service tokens, per-tenant quotas, separate secrets,
  OpenTelemetry traces across the outbox/service boundary.

## Consequences

**Positive**

- No new runtime for the local installer; backups, upgrades and support stay
  one product.
- Strong consistency for business writes and the delivery intent.
- The state/receipt/suppression model is reusable by a future service; the
  extraction is mostly transport and hosting, not a domain rewrite.
- Operators get real queue/DLQ/receipt visibility now.

**Negative / risks**

- One process still hosts both API and worker; a runaway delivery batch can
  affect API latency. Mitigation: batch size, priority, per-channel throttles,
  and a future worker split before a service split.
- The SQL outbox is single-database; it is not a general event-streaming
  platform. That is deliberate for the current deployment.
- Webhook provider adapters are still thin: vendor-specific payload mapping and
  real SMS/SMTP credentials remain integration work.

## Rejected alternatives

- **Big-bang microservices now.** Rejected: installer complexity, distributed
  transactions, small-team operations, no measured scaling need.
- **Kafka/RabbitMQ now.** Rejected: another stateful component to install,
  back up and monitor; the SQL outbox already provides the required
  at-least-once + idempotency guarantees for this scale.
- **Keep only terminal logs.** Rejected: payload redaction erases secrets, so a
  terminal log cannot answer queued/sending/attempts/receipt questions and
  cannot support a future service cleanly.

## References

- `docs/operations/delivery-broker.md` — operations, webhook contract, metrics.
- `src/DentalLab.Application/Delivery/DeliveryLifecycle.cs` — contracts and
  webhook signature.
- `src/DentalLab.Infrastructure/Delivery/DeliveryLifecycleStore.cs` — EF stores.
- `tests/DentalLab.IntegrationTests/DeliveryLifecycleTests.cs` — state, webhook,
  suppression and operator-cancel acceptance.
- ADR-0001, ADR-0010, ADR-0011, ADR-0013, ADR-0014, ADR-0017.
