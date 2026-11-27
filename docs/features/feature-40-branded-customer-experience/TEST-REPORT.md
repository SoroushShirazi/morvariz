# Feature 40 — TEST-REPORT.md

Isolated targets only. Integration runs pointed `DentalLab_TestConnection`
at `DentalLabOs_Test_Mp26`; browser E2E ran against `DentalLabOs_Test_E2E`
(API `127.0.0.1:5299`, web `127.0.0.1:5290`). No production database
touched (`DentalLabOs_Dev` never targeted; E2E specs gate on `*test*` DB
names). Full-suite log: `$env:TEMP\f40-reverify-full.log`.

## New Feature 40 tests

**Unit** `tests/DentalLab.UnitTests/BrandingRulesTests.cs` — **31/31**:
hex validation, contrast math/symmetry, foreground suggestion,
IHDR/JPEG dimension parsing + garbage rejection, hostname
normalization/accept-reject/reserved rules, resolver Active-only mapping.

**Integration** `tests/DentalLab.IntegrationTests/BrandingTests.cs` —
**10/10**:
1. `Draft_Get_Creates_Default_And_Update_Validates`
2. `Validate_Returns_Contrast_Warning_Without_Blocking`
3. `Publish_Snapshots_And_Portal_Reads_Published_Only`
4. `Logo_Upload_Assign_Publish_Flow_With_Validation`
5. `CrossOrg_Branding_Access_Fails_Safely`
6. `Branding_Permissions_Are_Enforced_Server_Side`
7. `Domain_Lifecycle_Validates_Ownership_And_Stays_Honest`
8. `Spoofed_Host_Header_Never_Selects_Another_Tenant`
9. `Email_Preview_Uses_Draft_Published_Or_Fallback`
10. `Published_DisplayName_Brands_Invitations`

**Browser E2E** `frontend/e2e/mp40-evidence.spec.ts` — desktop-1280:
4/4 (journey + isolation/RTL/mobile + portal-integration/read-only/tablet
+ domains/concurrency). mobile-390: skipped by viewport gate (mobile/tablet
coverage lives inside the desktop runs via resizing + overflow assertions).

## Regression

- Unit (full): run with the suite below.
- Architecture: 10/10 (verified this session).
- Related integration slice (portal/collaboration/tracking/prescription):
  covered by the full-suite run below.
- Frontend: `tsc --noEmit` clean; `check-i18n` 0 problems; `vite build` ok.
- Full integration suite: **767/767 passed**, EXIT=0, 5 m 27 s
  (`$env:TEMP\f40-reverify-full.log`). 742 prior + 15 Feature 39 portal +
  10 Feature 40 branding; no regressions.
- No failures, skips (beyond by-design viewport gate), or flakes at report
  time beyond what is recorded here.
