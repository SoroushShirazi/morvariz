# File Format Support Matrix (Batch106 — verified, no new claims)

STL (ASCII+header-sniffed binary): IMPORT+RENDER verified (real 2 MB fixture + 20k-tri synthetic mocked). OBJ: parse verified (formats.ts; MTL ignored, declared). PLY: parse verified (encoding variants per frontend tests). glTF/GLB: explicitly NOT supported — UI says so instead of failing silently (faq + noCaseModels). `model/stl|obj|ply` allowlisted server-side; spoofed content rejected (M07 tests); size caps enforced. No 3MF/STEP/native CAD (honest gap, no connector exists). No format invented.
