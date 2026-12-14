# Release Artifact & Build Reproducibility (Batch99 — built, never deployed)

- HEAD `bacb410`; SDK .NET 10.0.402; Node v26.4.0; target net10.0.
- `dotnet publish src/DentalLab.Api -c Release -o b99-release` (exit 0) → `DentalLab.Api.dll`, SHA256 `D83105453C56C64026A226F270DFE788585FD5AC0AC42051AC86B3026F129FF3`.
- Frontend: `vite build` green (same tree). Excluded: secrets, patient data, dev DB files, credentials, backups, filestore content.
- Reproducibility: single build only — NOT claimed independently reproduced (needs second builder). No tag, no commit, no deploy.
