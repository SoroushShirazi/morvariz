# Case, shipment, supplier, customer and document integration

## Case

Product release reads the authoritative Case status, branch and identity and
records Case history events. Release does not complete or cancel the Case.

## Shipment

Not integrated. An approved quality release does not dispatch a shipment; the
shipment workflow remains authoritative. Future work may gate dispatch on release
status, but no such integration is claimed.

## Supplier / procurement

Existing supplier, receiving and lot records are available to quality
investigation references. Phase 35 did not add supplier quality profiles,
supplier corrective-action requests or external supplier access.

## Customer / complaint

No complaint/returned-product workflow was added. Existing case/customer data is
not duplicated into quality records. Complaint/CAPA linkage is future work.

## Documents / evidence

Inspection and NCR evidence use the existing versioned asset/case-link checks.
Template-required evidence is validated at review approval. No new document
storage or signature system was introduced.
