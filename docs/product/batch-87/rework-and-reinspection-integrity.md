# Batch87 — Rework & Reinspection Integrity (verified + extended)

Existing rework (idempotent per failed inspection, `SourceInspectionId`
link, original never mutated) is reused unchanged. Batch87 adds the
integrity chain around it: NCR→rework explicit link validation,
rework-completion gating for verification, and a required passing
reinspection (timestamp-ordered after rework creation) before an NCR
can resolve. Multiple rework iterations link to the same grounding
inspection without overwriting earlier tasks; genealogy shows the
full chain (fail → NCR → [rework → reinspect]* → resolve → close)
with original versions intact.

Reinspection is an ordinary inspection (template-stamped on demand),
distinguishable by its timestamp and task reference — never by
rewriting the failed record.
