# Batch86 — Capability Declaration Model (implemented)

Vocabulary (`IntegrationCapabilities`): `package.export`,
`import.validate`, `status.query`, `connection.test`. Both shipped
connectors declare all four; the declaration is stored per registry
row (`Capabilities` CSV) so history shows what was claimed when the
job ran.

Rules: capabilities are never inferred from names; services refuse
operations the connector doesn't declare (`Supports` gate, tested via
invalid-operation rejection); the simulated flag travels with every
result so a loopback pass can never be mistaken for external proof.
Status queries never create jobs (reads, not executions).
