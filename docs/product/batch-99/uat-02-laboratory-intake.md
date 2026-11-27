# UAT-02 Laboratory Intake (Batch99 closure)

Purpose: staff triages new orders. Actor/perm: intake `cases.update` + `orders.approve`. Entry: `/org/:id/queue` + case detail. API: GET cases, POST submit/accept/reject + notes; CaseService + preflight; records Case/CaseEvent/CaseNote.
Expected: correct org/clinic/dentist/revision; missing-info path; clarification thread; accepted state + audit. Actual: transitions EXECUTED live (batch97); cross-clinic denial EXECUTED (E2E-10). Gap: missing-info judgment HUMAN.
