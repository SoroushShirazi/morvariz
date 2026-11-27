# Batch86 — Scanner Integration (file-based, no clinical claims)

No intraoral-scanner API, platform credential, or hardware is
available: direct scanner connectivity is not claimed. The supported
route is manual file exchange — uploaded scans validate
(format/integrity/case-linkage) and attach to their case and
prescription explicitly, preserving scanner-originated files byte for
byte.

Not built and not implied: scan-quality scoring, accuracy judgments,
arch inference, or any conversion of raw scans into clinical
findings. A scan file in the library is evidence of receipt, nothing
more — stated in validation details (`studio-parsable` means
previewable geometry, never clinical validity).
