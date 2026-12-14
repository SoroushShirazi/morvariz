# Morvariz Content Studio

Self-contained workspace for the Morvariz content production system. It mirrors the verified Instagram package from `artifacts/instagram/` and keeps the evidence separated from application source.

## Structure

```
00-Brand-System/       Brand palette, typography, framing, templates A–F, attribution
01-Product-Evidence/   Product inventory, feature evidence, workflows, capture plan, claim verification
02-Raw-Captures/       Genuine raw screenshots, derived crops, and raw workflow videos
03-Processed-Assets/   Instagram posts (EN/FA) and stories (EN/FA)
04-Content-Projects/   Strategy, calendar, backlog, UX audit, video notes
05-Publishing/         Approval checklist and publishing rules
06-Reports/            Final report, manifests, capture logs, accessibility scan
```

## Rules

- This is a **content workspace**, not application source.
- Do not edit product code or the running UI here.
- All captures are from the live Demo app and are synthetic-data only.
- Every processed asset must remain traceable to a raw screenshot and crop.
- Approval and publication are separate human decisions.
- Nothing here is approved for publishing yet.

## Running instance

- Web: `http://127.0.0.1:5390`
- API: `http://127.0.0.1:5399`
- Stop only the Demo stack: `scripts/demo/stop-demo.ps1`
- Demo credentials: `%TEMP%/demo-credentials.json` (outside the repo, not included)

## Source of truth

- `ASSET-MANIFEST.json` (root and `06-Reports/`)
- `06-Reports/SCREENSHOT-MANIFEST.md`
- `06-Reports/UX-AUDIT.md`
- `06-Reports/MARKETING-CLAIM-VERIFICATION.md`

## Known blockers

- Digital Studio 3D viewport crashes on model load.
- Mobile dental chart clips half the mouth.
- Persian operational UI has English leaks.
- Landing product gallery uses stale “DentalLab OS” screenshots.

Do not publish assets that depend on these blocked or incomplete surfaces.
