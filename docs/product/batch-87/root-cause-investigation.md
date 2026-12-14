# Batch87 — Root-Cause Investigation (implemented, non-inferential)

`QualityInvestigation` (one per NCR) separates symptom (the NCR),
findings (observed facts), and cause (with explicit status
Unknown/Possible/Confirmed — never auto-derived). Rules: findings
required to close; a non-confirmed cause requires reviewer sign-off;
partial updates never blank fields (null = no change); closed
investigations are immutable.

No root-cause inference exists anywhere: correlation (shared
equipment, shared lot, shared revision) is displayed as linked
records for the investigator; the confirmed cause is a human
assertion with an identity and timestamp attached.
