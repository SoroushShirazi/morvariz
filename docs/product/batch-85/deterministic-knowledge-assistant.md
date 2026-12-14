# Batch85 — Deterministic Knowledge Assistant (implemented, P3)

`KnowledgeAdvisor` extends the Batch47 copilot precedent with no
model calls and no new AI surface:

- `SearchAsync`: federated directory+document search (sources are the
  rows themselves).
- `GetContextAsync`: linked docs + source refs + count-derived notes
  (linked/total, verified/total). Gaps are stated ("No linked
  documents are recorded"), never filled.

Every answer cites `knowledge-doc` / `knowledge-revision` /
`link-target` refs with ids and labels. Forbidden outputs (diagnosis,
treatment, material choice, compatibility, compliance, procedural
invention) have no code paths. If retrieval is ungrounded the
response is the gap note — the authoritative source is always the
revision itself.
