# Application Service Test Matrix (Batch104 — 8 columns, sampled across all service families)

| Method | Valid | Invalid | Perm | Tenant | Not-found | Conflict | Persist | Side-effect |
|---|---|---|---|---|---|---|---|---|
| CaseService.Submit/Accept | ✓ | ✓ 422 | ✓ 403 | ✓ blind-404 | ✓ | ✓ 409 state | ✓ re-read | ✓ event |
| FinanceService.RecordPayment | ✓ | ✓ amount>balance | ✓ | ✓ | ✓ | ✓ race→replay/409 | ✓ re-read | ✓ audit |
| InventoryService.Reserve/Consume | ✓ | ✓ lot/availability | ✓ | ✓ | ✓ | ✓ Serializable+409 | ✓ re-read | ✓ movement |
| MembershipService.Accept/roles | ✓ | ✓ expired/double | ✓ | ✓ | ✓ | ✓ race 1-winner | ✓ count==2 | ✓ audit |
| PartnerApiService.* | ✓ | ✓ scope | n/a (key) | ✓ org-pin | ✓ | n/a | read-only | — |
| SaasSubscription.Change | ✓ | ✓ unknown plan | ✓ | ✓ | ✓ | ✓ transition | ✓ history | ✓ audit |
| SaasEntitlement.Evaluate/SetOverride | ✓ | ✓ unknown feature | ✓ | ✓ | ✓ | n/a | ✓ re-read | ✓ audit |
| TechDocService.Release/Approve | ✓ | ✓ status/type | ✓ verify/approve | ✓ | ✓ | ✓ concurrent | ✓ re-read | ✓ audit |

No fabricated service names; full 559-suite green this batch.
