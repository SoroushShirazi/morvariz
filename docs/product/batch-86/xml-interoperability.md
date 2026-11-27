# Batch86 — XML & Dental Data Interchange (boundary, not conformance)

Investigated: ISO 18618:2025's scope (XML-based dental CAD/CAM case
transfer) is public knowledge; the complete schema and implementation
resources are not legally available to this project. Per Batch84's
standing decision (no schema access → no adapter, no conformity
claims), Batch86 does not generate, validate against, or claim ISO
XML of any kind — a generated XML file would not be proof of
conformance.

What was built instead (the internal mapping boundary):

- Canonical internal representation: case, prescription revision,
  restoration units, asset + exact version, file manifest with
  hashes, units/scale references, connector identity.
- Versioned envelope: `packageVersion "1.0"` + `mappingVersion
  "internal-v1"` stamped in every manifest, preserved on historical
  packages.
- Separation: internal model (domain records) vs. external form
  (manifest JSON + referenced bytes); unknown future fields can be
  carried in the manifest without touching domain tables.
- No silent data loss: validation reports what cannot be represented
  (e.g. unlinked files) instead of dropping it.

If schema access ever becomes available, the mapping layer is the
documented insertion point — nothing here will need to be unpicked.
