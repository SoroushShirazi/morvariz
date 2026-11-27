# Batch80 — Feature Completion Matrix (deltas on top of Batch79)

| ID | Capability | Status | Evidence |
|---|---|---|---|
| DS-WF-01 | Assets → Studio links | ✅ | per-row + grid-card links with case context; mocked + real click-through |
| DS-WF-02 | Import → review coherence | ✅ | session notice; measurements/notes/reload verified end-to-end (real workflow test) |
| DS-WF-03 | Case 360 → Studio | ✅ | deep link + unknown-asset error + back navigation; mocked + real |
| DS-WF-04 | Version comparison | ✅ | `?compareId=` split deep link; mocked + real (v1/v2 superseded fixtures) |
| DS-WF-05 | Review package | ✅ | org+case context in manifest; asset-anchored notes; mocked + real |
| P0-auth | Measurement HTTP matrix | ✅ | StudioEndpointsTests 3/3 |
| P1-nav | Back navigation + case context | ✅ | `orgId` route param; case/asset context bar links |
| P1-guard | Non-parsable guard (JobPack) | ✅ | isParsableModel gate; plain label otherwise |
| P1-notice | Local-only session notice | ✅ | banner + panel note; mocked |
| P2-notes | Review notes panel | ✅ | post/reply/list per asset; mocked + real persistence |
| P2-export | Manifest context | ✅ | orgId/caseId/caseNumber added |
| P2-i18n | Layer name key | ✅ | `t.defaultLayer` ×4 |
| P3-docs | 15 required docs | ✅ | this folder |
