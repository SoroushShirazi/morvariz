# Batch84 — Tooth Numbering & Dental Chart

- Stored system: `Case.NumberingSystem` (default "FDI"); intake accepts
  FDI only (`^([1-4][1-8]|[5-8][1-5])$`); `CaseChartService.Fdi`
  constant remains the catalog reference.
- Chart: derived `Odontogram` (quadrant layout, LTR islands, `aria-pressed`
  per tooth, unmapped-lines list) over the 52-code set; `numberingSystem`
  displayed from the stored value.
- Tooth-level work: lines carry tooth + optional group/role/implant;
  `TaskComment`/`Measurement` may carry optional tooth context (FDI-validated).
- No conversion tables, no alternate-system claims, no "ISO conformity"
  statement (2-digit fields ≠ conformity). Unsupported/unmapped codes
  surface as `unmappedLines`, never silently dropped.
