# Demo Seed Manifest (Batch108)

Redacted copy of `$env:TEMP/demo-seed-manifest.json` (passwords NEVER recorded here — they live only in `$env:TEMP/demo-credentials.json`).

```json
{
  "seedVersion": 1,
  "database": "DentalLabOs_Demo",
  "org": "Demo Dental Lab",
  "orgId": "3e49f5d0-5822-41b1-3cec-08df3b4490ef",
  "accounts": ["demo.owner@demo.lab", "demo.tech@demo.lab"]
}
```

## Live counts (Demo org, verified 2026-11-05)
cases 8 · tasks 2 · members 2 · clinics 3 · catalog 6 · branches 1 · inventory items 2 · stock locations 1 · shipments 1 · invoices 1 (issued) · inspections 1 · assets 1 · assetLinks 1 · case revisions 1 · revision requests 1 · task comments 1 · case notes 1.

## Reproducibility
Seed script version is the manifest `seedVersion`. Re-running yields `created=0` (verified: second run `created=0 reused=48`). Stable keys: org legalName, user emails, clinic names, catalog codes, inventory SKUs, case patientRefs, task titles, receipt opKey.
