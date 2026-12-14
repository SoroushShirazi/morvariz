# UAT-07 Rework & Reinspection (Batch99 closure)

Purpose: failure → NCR → rework → reinspection without losing history. Actor/perm: prod/QC roles. API: NCR create, rework task, new handoff, reinspection; InvestigationService/HoldService; records NCR/ReworkTask/Revision refs.
Expected: original preserved, NCR linked, revised asset identifiable, reinspection references correct revision. Actual: TRACED (transition units + integration). Approval judgment HUMAN.
