# Batch84–96 Reconciliation (Batch97 — source-verified, not report-copied)

| Batch | Domain | Claimed | Source-verified | Tests executed this batch | Remaining gaps |
|---|---|---|---|---|---|
| 84 dental | Case/Production/Equipment/Inventory/Studio fields + traveler/QC/calibration | Prescription integrity, odontogram, traveler, observations | `ManufacturingService`, `QualityObservationService`, chart endpoint, `Odontogram`, M77 | Integration 559 (incl `DentalOperationsTests`), mocked batch84 2/2, chart deep-link NEW 1/1 mocked + dental-chart 2/2 real | None blocking; chart shareability closed this batch |
| 85 knowledge | Manufacturer/Product/TechDoc + advisor | Verbatim products, revision-preserved docs, human verification | `TechDocService` (16 methods), M78, Knowledge page | Integration incl `KnowledgeTests`, mocked batch85 (in 97-suite) | None |
| 86 connectivity | File-based + labeled-simulated connectors | No live dispatch, idempotent jobs | `IntegrationService`, M79, connectors | `ManufacturingIntegrationTests` + unit connectors, mocked batch86 | No vendor SDK/DICOM (by design) |
| 87 quality | Templates/NCR/investigation/CAPA/holds/genealogy | Stamp current revision, SoD verification | 6 quality services, M80 | `ProductGenealogyTests` + transition units, mocked batch87 | None |
| 88 enterprise | Branches/workcells/transfers/agreements | Branch = routing scope, lot-preserving transfers | `EnterpriseService`, M81 | `EnterprisePlatformTests`, mocked batch88 | None |
| 89 CRM | Contacts/notes/timeline/commercial/portal refs | Contacts ≠ permissions, internal-only notes | 6 Crm services, M82 | `CustomerPlatformTests`, mocked batch89 | None |
| 90 supply | Suppliers/maps/receipts/availability/risk | Match-only receipts, no supplier AP | `SupplyServices/Insights`, M83+M83b | `SupplyChainTests`, mocked batch90 | No live prices/ratings (by design) |
| 91 workforce | Evidence/courses/assessments/auth/acks | Provenance, revision-pinned, SoD | 2 services, M84 | `WorkforceAcademyTests`, mocked batch91 | None |
| 92 governance | Scopes/sources/risks/changes/controls/incidents/privacy/retention/requests/reviews | Evidence mgmt, no certification claims | `GovernanceServices/Insights`, M85 | `GovernanceRecordsTests`, mocked batch92 | Web research blocked (documented) |
| 93 partners | Identity/credentials/scopes/V1/webhooks/callbacks | Hash-only keys, SSRF guard, simulated dispatch | 5 integration services, M86 | `PartnerPlatformTests` 8/8, mocked batch93 | No live dispatch (by design) |
| 94 analytics | MetricCatalog v1 + 10 surfaces + saved reports + data quality | Units never mixed, currencies never converted | 5 analytics services, M87 | `AnalyticsTests`, mocked batch94 | None |
| 95 reliability | Ops/health/logging/outbox/migration/backup/CI/secret/runbooks | No prod claims, scratch-only restore | `OpsService`, MapOps, no migration | `OpsReliabilityTests` 7/7, mocked batch95 NEW 2/2 | No staging/prod/CI service (external) |
| 96 SaaS | Registry/subscriptions/entitlements/usage/exports | OrgId boundary, no platform admin, no invented terms | 5 SaaS services, M88 | `SaasPlatformTests` 7/7, mocked batch96, real saas 2/2 | No billing provider (blocked by design) |

No failed claims found; 3 prior UX gaps (breadcrumb, palette record search, chart deep-link, batch95 mock) closed with evidence in `batch-84-96-ux-closure.md`.
