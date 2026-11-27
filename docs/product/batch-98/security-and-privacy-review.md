# Security & Privacy Review (Batch98 — pre-pilot)

Re-verified live: tenant/branch/clinic/dentist isolation, portal ceiling (own clinic only), file/export/finance/prod/QC perms, credential revocation, suspension (writes blocked/reads kept), session expiry + TokenVersion, no secrets in logs/bundles. Outbound webhooks simulated; callbacks SSRF-guarded + idempotent.
Open: pen-test/vuln scan (none), DPO/legal review (HR-05/06), secret rotation ceremony, grandfathering removal (P2). No legal-compliance claims. Real-patient pilot must not proceed on software tests alone.
