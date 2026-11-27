# Product Information Architecture (Batch109)

Unchanged from the Batch107 IA (8 workflow groups, single NAV_GROUPS registry) — re-verified against the 43-route App.tsx: every route maps to exactly one group or is a detail route inheriting parent context (cases/:id, chart, job-pack, clinics/:id, catalog/:id). No orphan routes. Portal has its own minimal shell (cases/order/detail) — intentionally outside the lab nav.

Cross-module links (contextual, all live): CaseDetail → Studio (caseId deep link), Studio → Back to case, dashboard cards → filtered queues, queue → case, case tabs → production/shipments/invoices/quality histories, shipment → case, invoice PDF → case, audit → resource refs. Browser back/forward + refresh safe everywhere (no router state dependency).
