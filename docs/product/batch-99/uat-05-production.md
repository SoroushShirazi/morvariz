# UAT-05 Production Execution (Batch99 closure)

Purpose: operator works the correct job with traceable operations. Actor/perm: operator `production.assign` (assigned/branch-scoped). Entry: queue/production pages. API: task start/complete, operation records, equipment link, material batch; ProductionService/ManufacturingService; records ProductionTask/Operation.
Expected: assignment respected, operator attributed, equipment/material linked, audit. Actual: TRACED (traveler tests, mocked ops specs). PROHIBITED: machine activation, telemetry claims.
