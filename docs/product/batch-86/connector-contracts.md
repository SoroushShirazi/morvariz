# Batch86 — Connector Contracts (implemented)

`IIntegrationConnector.CheckAsync` is the only operation contract:
safe connection verification returning `(Ok, Detail, Simulated)`.
File-based checks validate configuration shape only; the test adapter
returns a labeled loopback pass. Nothing actuates, moves, or cures.

Deliberately absent (unsupported methods are not forced): submit-data,
retrieve-result, cancel, status-poll, artifact-download-beyond-assets.
Physical operations (CAM submit, machine commands, firmware access)
have no contract surface at all — there is no licensed engine or
authorized channel to bind them to, and inventing one would fake
manufacturing.

Job operations (`TestConnection`, `ExportPackage`,
`ValidateImport`, `StatusQuery`) live in services, not connectors:
connectors declare capabilities; services enforce them.
