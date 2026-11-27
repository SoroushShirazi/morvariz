# Batch86 — Integration Monitoring (recorded data only)

The Monitor tab shows: connector count, succeeded/failed counts
computed from recent recorded jobs (labeled as such), per-connector
last success/failure timestamps, and a static blocked-vendors notice
(vendors/SDKs/DICOM/ISO — documented, not live data). No uptime
percentages, no fabricated availability, no simulated connector
presented as live (SIMULATED badges everywhere the test adapter
appears).

Diagnostics for operators: per-job result summaries and redacted
errors, per-connector last-error, attempt counts, and full history
lists. Failures link to the retry action where safe; anything else
directs to manual reconciliation.
