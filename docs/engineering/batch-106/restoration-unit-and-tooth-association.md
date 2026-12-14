# Restoration Unit & Tooth Association (Batch106)

Units = case lines (catalog item + tooth code + shade + qty). Multi-tooth: bridge = multiple lines sharing a prosthesis group (existing model, Batch84). Chart deep-link (`cases/:id/chart`) shows per-tooth lines; Studio measurements carry optional validated FDI tooth. NEW: scan roles attach the *scan-level* context (which arch/scan a mesh is) while lines carry the *restoration-level* context (which teeth get what). No forced 1:1 tooth↔mesh mapping; unsegmented arch meshes stay honest (no auto-segmentation claim).
