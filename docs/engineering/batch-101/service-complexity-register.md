# Service Complexity Register (Batch101)

Flagged by size: ProductionService (28), InventoryService (23), CaseService (20), ProcurementService (18), EquipmentService (17), TechDocService (16), MembershipService (12), AuthService (13). Verdict each: cohesive single-aggregate ownership, uniform internal pattern, no unrelated responsibilities — NO SPLIT (documented with evidence; splitting needs a demonstrated defect). Ctor-size flags (EnterpriseService 24 etc.) are read-only composition — not a defect. No action taken; register kept for future triggers.
