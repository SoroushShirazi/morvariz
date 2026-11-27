# File-Format Matrix (MP11 — verified)

| Format | Upload | Persist | Parse | Render | Metadata | E2E verified |
|---|---|---|---|---|---|---|
| STL (binary/ASCII) | yes (sniffed) | yes | STLLoader in-browser | yes | triangles/vertices/dims/preflight | yes (mp11, 800-tri grid) |
| OBJ | yes (sniffed) | yes | OBJLoader + matrix bake + merge | yes | same pipeline | code path (parser shared) |
| PLY | yes (sniffed) | yes | PLYLoader + uchar→float norm | yes | same pipeline | code path (parser shared) |
| GLB (self-contained) | yes (sniffed) | yes | GLBLoader.parseAsync, geometry-only | yes | same pipeline | code path (parser shared) |
| glTF JSON | local preview only | no (not in allowlist) | GLBLoader.parseAsync | yes (local files) | preflight only | no (by design) |
| PNG/JPEG/PDF | yes (sniffed) | yes | n/a (not 3D) | file list / native dialog | file metadata | yes (unsupported-state test uses txt) |
| ZIP/TXT | yes (sniffed) | yes | n/a | never in viewport | file metadata | yes (txt → honest "not a 3D model") |
| 3MF | yes (sniffed: PK + 3D/3dmodel.model entry) | yes | ThreeMFLoader + matrix bake + merge (geometry only; production extensions such as slices/materials not interpreted) | yes | same pipeline | yes (minimal single-triangle 3MF + renamed-zip rejection, studio.spec) |
| STEP/IGES/DICOM/Draco | no | no | no | no | no | n/a (correctly absent) |

Server validates (allowlist + magic bytes + 200 MiB cap); browser parses only the 4 mesh types; external GLB references fail honestly; `LOCAL_PREVIEW_MAX_BYTES` (100 MiB) < server cap documented.
