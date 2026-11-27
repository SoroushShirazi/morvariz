# UAT Scenario Catalog (Batch98)

12 scenarios below (uat-01…uat-12). Status key: EXECUTED (live, this or prior batch, isolated env) · TRACED (green suites, no hands-run) · HUMAN (requires qualified human on real UI) · BLOCKED (external prerequisite missing).

| ID | Scenario | Actor | Status | Evidence |
|---|---|---|---|---|
| UAT-01 | Clinic order submission | Clinic user | EXECUTED | batch97 E2E-01 + portal.spec 8/8 |
| UAT-02 | Laboratory intake | Intake user | EXECUTED (transitions) + HUMAN (judgment) | batch97 accept + CaseService guards |
| UAT-03 | Digital design | Design tech | TRACED + HUMAN | Studio mocked; GPU equivalence open |
| UAT-04 | Handoff | Reviewer/tech | TRACED + HUMAN | ProductGenealogyTests; preflight live in workbench specs |
| UAT-05 | Production execution | Operator | TRACED + HUMAN | ManufacturingService tests; no machine activation ever |
| UAT-06 | Quality inspection | Inspector | TRACED + HUMAN | Template-revision stamping tests |
| UAT-07 | Rework | Prod/QC | TRACED + HUMAN | NCR transition units + integration |
| UAT-08 | Inventory/procurement | Inventory user | TRACED + HUMAN | SupplyChainTests; PILOT98 supplier approved live |
| UAT-09 | Shipment | Shipping user | EXECUTED | billing-journey 2/2 (proof of delivery + PDF) |
| UAT-10 | Finance | Finance user | EXECUTED (sums) | billing-journey; no live billing ever |
| UAT-11 | Org/branch access | Scoped users | EXECUTED | batch97 E2E-10 blind denials |
| UAT-12 | Platform/integration | Partner/sandbox | EXECUTED | partner specs + PartnerPlatformTests 8/8 |

No scenario is marked complete by automation alone where human judgment (clinical suitability, tolerances, design quality) is required — those stay HUMAN.
