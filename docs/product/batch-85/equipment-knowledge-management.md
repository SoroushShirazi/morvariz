# Batch85 — Equipment Knowledge Management (implemented)

Same link mechanism with `TargetKind=Equipment`: manuals, handling
instructions, and calibration certificates attach to the Batch84
equipment registry without duplicating it. The equipment detail
(calibration section) renders `LinkedDocs` — verified manuals surface
first; gap notes otherwise.

Recorded, not invented: no capability inference, no connectivity
claims, no calibration-validity derivation (Batch84 calibration
records stay the evidence; the document only references them).
Maintenance procedures link as `MaintenanceInstruction` docs; actual
maintenance events keep their existing flow and may cite the
applicable revision by id.
