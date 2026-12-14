# Batch86 — Printer & Milling Device Integration (blocked)

No printer or mill SDK, sandbox, credential, or hardware access
exists. No device-specific connector was built; no job handoff to
hardware, no status polling, no error retrieval, no completion
acknowledgment, no firmware interaction of any kind. Tests never
operate machines (nothing in the test suite addresses hardware).

The registry can record a mill/printer as an `ExternalSystem`
(category Mill/Printer3D/SinterFurnace) with its vendor, model
(context), and an optional equipment link — registration only, with
"never exchanged" until a real, authorized, documented channel
exists. Test mode is the labeled loopback adapter, which actuates
nothing by construction.
