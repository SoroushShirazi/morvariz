# Batch84 — Labels & Identification (deferred, reasoned)

No barcode/QR/print infrastructure exists (verified: zero hits; G28
records the device-dependent gap). Unique identifiers already exist
(case numbers, task/operation/inspection ids) and any future label can
reference them — but printing, scanners, and label stock are hardware
dependencies no test environment provides, and QR payloads carrying
patient refs would be a privacy regression. Status: External dependency
+ Human decision (needs hardware + a privacy-reviewed payload design).
No QR library was added to avoid an unusable dependency.
