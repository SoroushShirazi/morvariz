# Batch86 — CAD Software Integrations (file-based only, honest labels)

Investigated exocad / 3Shape / scanner-platform routes: no public
integration documentation, SDK access, test environment, license, or
credentials are available to this project. No CAD connector was
built; no direct, assisted-API, or live integration is claimed.

What exists (labeled **manual file exchange**):

- Export: handoff-pinned design versions leave the lab as versioned
  exchange packages (manifest + byte-identical downloads).
- Import: uploaded scans/models validate against server-verifiable
  facts and link to their case explicitly.
- The UI never presents these flows as integrations — the
  Integration Center distinguishes FileBased (real local work, no
  external calls) from TestAdapter (SIMULATED) and documents
  automated/API/live routes as blocked.

Vendor contact log remains an external dependency (Batch84 carry).
