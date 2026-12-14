# Webhooks

## Event discovery (5 v1 events, `PartnerEventTypes`)

| Event | Fan-out call site (same-UoW with the business write) |
|---|---|
| `prescription.submitted` | `CaseService.SubmitAsync` (`Cases/CaseService.cs:192`) |
| `case.status.changed` | `CaseService` accept/reject/complete/cancel (`:258`, `:287`, `:671`, `:739`) |
| `handoff.created` | `DesignHandoffService` create (`Cases/DesignHandoffService.cs:229`) |
| `shipment.status.changed` | `ShipmentService` central transition (`Dispatch/ShipmentService.cs:226`) |
| `invoice.status.changed` | `FinanceService.IssueInvoiceAsync` (`Finance/FinanceService.cs:167`) |

Payloads are minimal (`{caseNumber,status}`, `{shipmentNumber,status}`,
`{invoiceNumber,status,currency}`, `{caseNumber,assetVersion}`) — no
internal entities cross the boundary.

## Envelope

Per `WebhookDispatchRequest` (`Ports/WebhookDeliveryPorts.cs:34`): stable
`EventId` (e.g. `case:{id:N}:Submitted`, never regenerated on retry),
`EventType`, `SchemaVersion` (`v1`), `ResourceRef` (case/shipment/invoice
number), bounded `PayloadJson`, plus correlation via `IntegrationActivity`
`CorrelationId`. Fan-out is idempotent per (org, subscription, eventId) and
skipped for orgs without the `api.access` entitlement.

## Subscribe and SSRF validation

`SubscriptionService.SubscribeAsync` validates via `CallbackUrlValidator`:
blocks non-http(s), embedded credentials, loopback/link-local/private/
reserved hosts and special-use names for live rows; live rows additionally
require `https` + default port + public DNS. Loopback is allowed only for
`IsTestOnly` rows. Live rows fail closed without a configured HMAC master.

## Durable dispatch

`DeliveryService.ProcessOneAsync` claims via `Processing` + `RowVersion`
(concurrent workers lose the race and skip). Live dispatch uses
`HttpWebhookDispatcher`: pooled `SocketsHttpHandler` (5-min lifetime, 20
conns/server), per-attempt timeout (`HttpTimeoutSeconds` 10, clamped 1–60),
payload cap (`MaxPayloadBytes` 65536), response bodies never stored.

## HMAC signing

Headers `X-DentalLab-Signature/Timestamp/Event/Key-Version/Schema`
(`WebhookSigner`). Canonical input `{timestamp}.{eventId}.{sha256(payload)}`,
HMAC-SHA256 hex, constant-time verify, `TimestampToleranceSeconds` 300 (5-min
future skew). Secrets are derived per (subscription, version) and rotated via
`RotateSecretAsync`; old versions stop verifying immediately. Test-only rows
simulate (`DeliveredSimulated`, attempt `Simulated`) — no network, ever.
