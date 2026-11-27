# UAT-02 Laboratory Intake (actor: intake user, `cases.update` + `orders.approve`)

Steps: new order appears in queue → details visible → missing info identified (preflight findings) → clarification via existing message workflow → accept (`Submitted→Accepted`) or reject with reason.
Expected: only valid transitions (guards + 409s), other clinics invisible (blind-404), history written.
Actual: transitions EXECUTED (batch97 submit/accept live); missing-info judgment is HUMAN. Cross-clinic denial EXECUTED (E2E-10).
