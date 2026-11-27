# Cross-Layer Quality Matrix (Batch104 — per capability, no single score)

| Capability | Domain | Service | SQL | API | Frontend | Browser | Verdict |
|---|---|---|---|---|---|---|---|
| AuthN/Z, tenant | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ live | Verified |
| Case lifecycle | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ live | Verified |
| Assets/versions/chart | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ live | Verified |
| Production/tasks | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ mocked | Partially verified |
| Material/inventory | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ mocked+live approval | Partially verified |
| Quality/NCR/rework | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ mocked | Partially verified |
| Shipment/finance | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ live | Verified |
| Subscription/entitlement | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ live | Verified |
| Portal ceiling | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ live | Verified |
| Knowledge/training | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ mocked | Partially verified |
| Analytics | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ mocked | Partially verified |
| Webhooks/outbox | ✓ | ✓ | ✓ | ✓ | n/a | mocked | Partially verified |

"Verified" = automated + browser-live where interaction exists; "Partial" = backend-proven + mocked-UI, hands-on/3D/staging legs open. Nothing marked verified on a single layer alone.
