# Pilot Data Protection

Classification: VERIFIED (controls) | DECISION REQUIRED (policy + authorization)

## Allowed data (without further approval): synthetic demo fixtures only

Seeded names, fake patient refs (`DEMO-*`), generated images/models, test accounts — never derived from development test rows reused as "customers" (fresh synthetic set required; Test DB rows are test evidence, not pilot content).

## Restrictions (all REAL data classes blocked until policy + authorization)

Patient information, clinical records, dental images, production digital assets from real cases, real user accounts, organization details, financial records: BLOCKED. Import of real clinical data requires an approved data-handling policy + explicit authorization + residency/retention answers (Batch 49/50 gates stand).

## Verified controls (ready to enforce when data flows)

Org/clinic blind-404 boundaries, `assets.download` + attachment-link gates, tenant-prefixed storage, backup scope = SQL + `DataDir/files` set, export capability (bounded CSV/PDF with injection guards), deletion = soft-delete + link removal (no purge path — retention owner decides), no external provider flows (nothing to leak), AI local-only with metadata-only audit (no prompts/responses logged).

## Compliance

No legal compliance claimed; qualified review required before any real-data pilot (mirrors Batch 49/50). AI data usage: local templates over authorized records only; external models remain unapproved.
