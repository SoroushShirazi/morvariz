# Cross-Module Workflow Closure (Batch109)

All V1 workflows traced live on Demo (seeded DEMO-1001…1008 + interaction tests):
- Intake→prescription→submit→accept→revise→complete: states verified in list filters + case stepper; invalid transitions rejected with reason (409/422 surfaced, e.g. "Only draft cases can be submitted").
- Scan→role→Studio→measure/note→revision→review→handoff→production→QC→shipment→invoice: every handoff verified (asset link, measurement POST+GET, note POST+GET asserted in-browser test, handoff preflight+confirm panel, task comment, inspection record, TRK handover, issued invoice + PDF endpoint).
- Invite→accept→role→scoped login: exercised by seed + tech mobile evidence.
- Receipt→balance→movement; quote→invoice→issue→PDF: exercised by seed + Finance page.
- No workflow cuts mid-path: every "next action" on the Completed case explains its gate; blocked states link to their owners (assignee display + member roster).
