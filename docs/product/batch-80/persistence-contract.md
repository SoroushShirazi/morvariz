# Batch80 — Persistence Contract

## Classification of Studio state

| State | Home | Refresh | Logout | Device change | Org-scoped | Case/version-scoped |
|---|---|---|---|---|---|---|
| Loaded models (local/sample) | memory | ✗ lost | ✗ | ✗ | n/a (local) | n/a |
| Loaded case assets | memory | ✗ (reload via deep link/bookmark) | ✗ | ✗ | via case auth | yes |
| Measurements (server) | DB | ✓ | ✓ | ✓ | yes | yes (assetId) |
| Review notes | DB (case notes) | ✓ | ✓ | ✓ | yes | yes (case + attachment) |
| Pins/angles/lines/layers | localStorage (scopeKey) | ✓ | ✓ | ✗ | no | scope = case:asset or local |
| Viewpoints/snapshots/sessions | localStorage | ✓ | ✓ | ✗ | no | snapshots reference ids only |
| Prefs (grid/axes/lighting/nav/assumeMm) | localStorage | ✓ | ✓ | ✗ | no | no |
| Import queue / selection / modes | memory | ✗ | ✗ | ✗ | — | — |

## Reliability rules implemented

- Save confirmations: measurement/note POST awaits server 200/201
  before clearing drafts and refreshing lists; failures surface in
  ErrorBox with the draft preserved (no silent loss).
- No autosave claims: local stores write synchronously with try/catch
  (quota failures degrade to non-persistence, never fake success).
- No duplicate creation: collections/pins/lines use unique ids;
  measurement save disables while saving; review post disables while busy.
- Concurrency: server records carry RowVersion where the domain defines
  it (measurements are append/delete-only, no edit conflicts by design).
- Stale sessions: case switch wipes workspace (no cross-case leakage);
  deleted/inaccessible assets degrade to explicit errors, never ghosts.
- Exports are point-in-time artifacts with a stated scope (not live views).
