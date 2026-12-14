# File Processing & Storage Review (Batch105)

Upload → allowlist + sniffing + size caps (Kestrel MaxRequestBodySize = storage cap + 1 MB) → hash → namespaced store → metadata row; download ownership-checked; exports manifest-scoped; temp files none retained (dev-inbox is gitignored local only). No memory buffering defects found (streams disposed; multipart handled by framework limits); no duplicate hash passes; no partial-file acceptance; no path traversal (keys constructed, never raw). No streaming rewrite (validation must precede storage — preserved). No malware scanning claimed.
