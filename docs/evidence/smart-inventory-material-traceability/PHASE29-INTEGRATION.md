# Phase 29 integration — Production Control Tower

Status: **contract only; not wired.** No Control Tower read model or event
consumer was added in Phase 33. Phase 29 remains the owner of production-wide
visibility and must not grow a second inventory dashboard.

## Available authoritative facts

| Fact | Source |
|---|---|
| On-hand / reserved / available | `GET /inventory-center/shortages`, balances endpoint |
| Quarantined / expired / awaiting inspection | `GET /inventory-center/lots?status=…` |
| Expiring lots | `GET /inventory-center/lots?expiringOnly=true` |
| Open material issues | `GET /inventory-center/issues?status=Issued` |
| Active quality holds | overview counters / quality holds |
| Recall impact foundation | `GET /inventory-center/lots/{id}/impact` |

## Future contract (not implemented)

Control Tower should consume typed signals rather than query inventory tables:

```jsonc
{
  "type": "inventory.shortage | inventory.quarantine | inventory.expiry |
           inventory.recall-impact | inventory.issue-open | inventory.lot-inspection",
  "orgId": "guid", "branchId": "guid|null",
  "itemId": "guid", "lotId": "guid|null",
  "severity": "info|warning|critical",
  "quantity": 0, "unit": "pc",
  "reason": "derived explanation",
  "source": { "endpoint": "…", "calculatedAtUtc": "…" }
}
```

No such events are published yet. Do not claim Control Tower displays Phase 33
signals.
