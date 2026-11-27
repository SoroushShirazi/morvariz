# Case360 Completeness (Batch109)

CaseDetail (`/cases/:id`) unifies: header (ref, clinic link, status pill, lifecycle stepper, latest events), tabs — Operations overview (stage, blockers, reason-gated next actions, readiness warnings), Details, Case lines (teeth/shade/material), Production (tasks+operations), Service desk, Invoices (issue + server PDF), Shipments (ready/handover chain), Status, Files (preview/download/delete/role + supersede lineage), Design approvals, Review requests, History (timeline + category filter). Digital Studio deep-links with `?caseId=` and links back.

Verified on DEMO-1006 (Completed, terminal gating correct) and DEMO-1004 (asset + revision + review). No duplicate Case360 exists. No completed case event lacks a surface: revisions, handoffs, inspections, shipments, invoices, notes, comments, movements all render in their tabs + the unified timeline.
