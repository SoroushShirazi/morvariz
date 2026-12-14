# Observability & Logging (Batch100)

Serilog console+file (14-day rolling) with CorrelationId enrichment; per-request LogContext; audit trail (same-UoW, redacted); relay/runner batch+item logs; GlobalExceptionHandler logs with kind+correlation+path. Redaction at AuditPipeline + AI boundary (secret markers → `[redacted]`); file sink has no field redactor — caller discipline documented (unchanged risk). No distributed-tracing claims (local correlation only). No changes needed.
