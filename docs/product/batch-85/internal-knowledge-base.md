# Batch85 — Internal Knowledge Base (implemented)

The Knowledge Center (`/org/:orgId/knowledge`, nav item with SVG icon,
EN/FA/AR/DE) is the single operator surface: Manufacturers, Products,
Documents, Verification queue, Search. All pages use the existing
design system (Page/Section/buttons, no emoji, RTL-safe) and render
provenance (`sourceType`, retrieval date), revision (`rN +
verification`), and access badges as ordinary metadata.

Blocked/deferred by design (noted, not faked): training
acknowledgment records, HR/competency tracking, report builders,
notification fan-out for new revisions (existing notification system
untouched), global-search indexing (federated by decision — knowledge
has its own bounded search; portal boundary untouched).
