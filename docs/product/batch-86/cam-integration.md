# Batch86 — CAM Integration (blocked, with a safe foundation)

No CAM submission path exists and none was faked: there is no licensed
CAM engine, no machine profile, no toolpath generation, and no
authorized submission channel. The job model reserves
`ExternalJobId` (null for all current executions — never fabricated)
for a future documented connector, and the `Unknown` job state is
reserved for future async outcomes (unreachable today, never faked).

What the foundation provides when a real route appears: pinned source
(asset + version + prescription revision + case), idempotent submit
(keys), attempt-counted retry of safe operations only, redacted
diagnostics, disabled-connector gating, and full history. Physical
operations will additionally require the existing authorized human
workflow — never automatic execution (stated as architecture, not a
toggle).
