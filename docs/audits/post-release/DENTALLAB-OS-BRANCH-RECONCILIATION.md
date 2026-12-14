# Morvariz — Branch Reconciliation (2026-11-08)

## 1. Final source decision

| Item | Value |
|---|---|
| Canonical release source | `C:\Users\sydev01\.local\share\opencode\worktree\897258\proud-wolf` |
| Branch | `release/dentallab-os-1.1.0-final` |
| Release commit | `ca609e7136b4cefa6afea6021ca5e0a7e2ad085a` |
| Tag | `v1.1.0` (annotated, local only) → `ca609e7` |
| Parent baseline | `acf5eea` (`feature/product-suite-mp01-mp17`) |
| Build clean? | Yes at artifact build time |
| Included in installer? | Yes |

## 2. All refs and worktrees

| Ref / worktree | Commit | Status |
|---|---|---|
| `master` (main checkout) | `0488c56` | Dirty: Twin/M97 + `docs/audits` untracked at audit time |
| `snapshot/master-twin-20261108` | `e0c9a63` | Local snapshot of main Twin changes; not released |
| `feature/product-suite-mp01-mp17` | `acf5eea` | Feature baseline |
| `release/dentallab-os-1.1.0` | `e23489c` | Pre-UI-label release build (historical) |
| `release/dentallab-os-1.1.0-final` | `ca609e7` | Final 1.1.0 release; tag `v1.1.0` |
| `master-complete` | `aef5cfd` | Historical feature milestone |
| `backup/master-local-pre-feature` | `0cfca47` | Historical backup |
| `calm-wolf` worktree | `19f5ad3` detached | Not modified |

## 3. What was preserved

1. **Main Twin work**: committed on `snapshot/master-twin-20261108` (`e0c9a63`).
   - `frontend/src/pages/Twin.tsx`
   - `src/DentalLab.Api/Endpoints/TwinEndpoints.cs`
   - `src/DentalLab.Application/Twin/**`
   - `src/DentalLab.Domain/Twin/**`
   - `src/DentalLab.Infrastructure/Twin/**`
   - `TwinConfigurations.cs`, `M97_LabDigitalTwin*`, `TwinDigitalTwinTests.cs`
   - All associated modified wiring files.
2. **Feature worktree dirty work**: committed into release snapshots:
   - `bb6c089` — 1.1.0 source snapshot (126 changed/untracked paths)
   - `e4ba159` — release notes/rollback/evidence
   - `2ae9922` — installer/version
   - `d52cd27` — M103 unique email + installer
   - `8f2c348` — evidence refresh
   - `d551d2d`, `de385e5`, `e23489c` — build fixes
3. **Post-freeze Prompt 28 work**: **not committed, not released**. Backup:
   `C:\Users\sydev01\DentalLabOS-Backups\20261108-pre-release\post-freeze-automation`
   Contains `git-status.txt`, `automation-dirty.patch`, `untracked-files.txt`, and copies of the changed/untracked files.

## 4. Migration reconciliation

- Main (A): `20261107115627_M97_LabDigitalTwin`.
- Feature (B): `20261108093659_M97_CaseIntake` … `20261108161343_M101_QualityIntelligence`, then M102 Knowledge Assistant and M103 UniqueEmail.
- The two M97s have different timestamps, classes, and snapshots. They were **not merged**.
- Release 1.1.0 uses B’s M97–M103 chain.
- Dev DB before upgrade: M101. After upgrade: M103.
- Twin’s M97 remains in the A snapshot; it must be renumbered/merged in a future release if Twin is to ship.

## 5. Safety record

- No `git reset --hard`.
- No `git clean -fd`.
- No forced worktree removal.
- No branch deletion.
- No remote push.
- No production deployment.
- Database reset was not used on the installed Dev DB.
- Scratch restore database was created and dropped only for verification.

## 6. Current caveat

The release worktree is no longer clean after the tag because a **concurrent Prompt 28 / M104 Automation Builder** workstream is writing new files (`Automation*`, M104, `AutomationBuilder.tsx`, tests, wiring). The final tag is `v1.1.0` → `ca609e7` (UI-label-corrected 1.1.0); the installed app is that release and does not contain M104. The prior `e23489c` build is preserved in the pre-release backup for rollback comparison.
