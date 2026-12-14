# State-Machine Consistency Audit (Batch97 — source-verified)

Enumerated enums (45 in Domain): Case{5}, CaseLine{1}, Handoff{2}, ProdOp{3}, Task{4}+Kind/Priority, Inspection{1}, Ticket{5}, Shipment{5}+Method{2}, Equipment{2}+Maint{2}, Invoice{4}, Membership{2}+Invite{2}+Leave{4}, Org{2}, StockMovement{8}+Reservation{2}, PR{4}+PO{5}, Template{5}, NCR{6}+Investigation/Cause/CAPA/Hold{2+3}, TechDoc{5}+Access/Verification, Connector{2}+Status/Direction/JobOp/JobStatus{5}, ImportJob{3}. String-status aggregates use `*.IsSupported` allowlists (RiskStatus verified at write site).

Case lifecycle (inline guards, no central table — convention + tests): Draft→Submitted→Accepted→Completed; Submitted→Rejected; Submitted|Accepted→Submitted (revise); Draft|Submitted|Accepted→Cancelled. Every write: org check + permission + EnsureWritable + ConcurrencyConflict→409 + CaseEvent.

Spot-checked write sites: `DesignRevisionService.CloseAsync` (private, constants only — safe); `MembershipService.SetStatusAsync` (private, typed enum, self-change + owner guards — safe); `EquipmentService.ChangeStatusAsync` (typed enum, Retired terminal, reason rules — safe); `GovernanceServices.SetStatusAsync` (allowlist `RiskStatus.IsSupported` — safe). No unguarded `.Status =` on reachable paths found.

Terminal states respected: Retired/Completed/Cancelled/Archived block further transitions (verified per service). No giant merged status field; UI never writes status directly (all via endpoints).
