# Real Workflow Validation

Classification: INTERNAL SIMULATION (no REAL PILOT EVIDENCE in this batch)

No authorization, no environment, no participants, no real cases exist — nothing below is pilot evidence. Each stage maps to the automated proof that will be repeated with real users when authorized.

| # | Stage | Automated proof (Test DB) | Pilot record when authorized |
|---|---|---|---|
| 1–2 | Clinic submits → lab receives | Portal order/draft/submit suites | Case ID, timestamps, actor roles |
| 3 | Task assigned | Production suites (assign guards) | Task ID, assignee, permissions |
| 4–5 | Asset upload → processing | Sniff/traversal/version suites | Asset IDs + versions + checksums |
| 6–8 | Design → collaboration → approval submission | G09 approval/pin/revision suites | Exact `AssetId+Version` references |
| 9 | Clinic approves / requests revision | Portal approve/revision suites | Decision + reason + actor |
| 10–11 | Manufacturing → evidence | Equipment/shipment status suites | Status trail + handover records |
| 12–13 | QC → rework | Inspection (fail-needs-reason) + idempotent rework suites | Verdicts + reasons + rework linkage |
| 14–15 | Delivery → clinic outcome | Delivery/shipment + portal visibility suites | POD + authorized clinic view |

Stages actually exercised in Batch 51: stages 1–15 as INTERNAL SIMULATION via the 358-test suite (re-run selection green). Domain supports skipping stages (e.g., no-rework path, revision loops) — the pilot must record the path actually taken per case, never force every stage.
