# MP24 Document Intelligence evidence

Captured from the real application (isolated Test DB + real file store) on the
MP24 implementation. Synthetic documents only; no patient data. 19 screenshots.

| File | Evidence |
|---|---|
| `doc-entry-en.png` | Document Intelligence entry point, live metrics and inventory |
| `doc-search-en.png` | Keyword search results with page reference + excerpt |
| `doc-processing-en.png` | Processing queue view |
| `doc-detail-en.png` | Document detail: identity, verification and provenance |
| `doc-fields-en.png` | Extracted fields with original text, normalization, page and method |
| `doc-text-en.png` | Extracted text with page filter/navigation |
| `doc-relationships-en.png` | Explicit case link + proposed manufacturer/product links |
| `doc-versions-en.png` | Asset version chain with declared revisions and supersession |
| `doc-comparison-en.png` | Deterministic version comparison (added/removed/unchanged, metadata diff) |
| `doc-verification-en.png` | Human verification pinned to exact content hash |
| `doc-classification-en.png` | Classification review history after a human correction |
| `doc-unsupported-en.png` | Unsupported image format: original retained, OCR explicitly unavailable |
| `doc-injection-en.png` | Prompt-injection text indexed as untrusted data, not executed |
| `doc-noresults-en.png` | Authorized no-results state |
| `doc-copilot-en.png` | Copilot document intent with source links and limitations |
| `doc-mobile-en.png` | Mobile inventory layout with compact metrics and tabs |
| `doc-detail-mobile-en.png` | Mobile detail layout |
| `doc-rtl-fa.png` | Persian RTL workspace |
| `doc-persian-text-fa.png` | Persian extracted text preserved verbatim in RTL detail |

Defects corrected during visual review:

- version card could show "Current" and "Superseded" on the same row; current now
  means the newest chain element;
- extracted-field table clipped its action column at desktop split width; replaced
  with a readable evidence card layout;
- mobile metrics used one column and pushed the inventory below the fold; now a
  two-column compact grid;
- language basis rendered a raw heuristic token; now a labeled script hint.
