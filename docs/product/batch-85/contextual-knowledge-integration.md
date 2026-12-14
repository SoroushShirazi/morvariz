# Batch85 — Contextual Knowledge Integration (implemented)

`GET /orgs/{id}/knowledge/context?targetKind&targetId` returns linked
docs (deterministic: Released first, then Verified, then title) with
per-doc source refs plus gap notes. Rendered inline by the reusable
`LinkedDocs` panel in:

- Inventory item detail (material → manufacturer docs, IFUs, SDS),
- Equipment detail (machine → manuals, calibration certificates),
- Knowledge Center doc detail (reverse: all linked records).

No irrelevant documents: only explicit operator-created links appear.
No name-similarity matching, no automatic procedure selection, no
clinical guidance. Forged/foreign targets are blind 404s (existence
validated same-org). Real-E2E verified on both inventory and
equipment pages.
