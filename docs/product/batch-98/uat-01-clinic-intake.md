# UAT-01 Clinic Order Submission (actor: authorized clinic user)

Preconditions: org + clinic + roster dentist + Dentist-role invite accepted (portal membership). Permissions: `portal.orders.create` (own clinic only).
Steps: login → clinic context auto-selected → new prescription → tooth (FDI) + restoration category + shade (A1–D4 incl. system) + instructions + file attach → review → submit → confirmation + case association.
Expected: prescription stored with identity + revision + org + source files; case `Submitted`, event history written.
Actual (EXECUTED): batch97 E2E-01 live (contact General, dentist, invite-accept, item, case submit, events>0) + portal.spec order wizard 2/2. Limitation: file attach covered separately (portal file-size spec); clinical suitability is HUMAN judgment, never asserted.
