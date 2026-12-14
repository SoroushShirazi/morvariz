# Customer Security Acceptance (Pre-onboarding Revalidation)

Classification: VERIFIED (all probes green on current tree; Batch 52 guards included)

Direct-API verification (not frontend navigation): cross-org case/asset/file reads → blind 404 (`CrossOrg_File_Download_Is_Blind_404`, `EnterpriseTenantIsolationTests`, `AiCopilotTests` isolation); cross-clinic portal access → 404 + scope-forced IDs; admin boundaries (owner per-org only; `platform.admin` unenforced = no capability); file access (`assets.download` + link + `IsDeleted` gates; no public URLs); exports (perm-gated + truncated + injection-guarded); job/outbox tenant context (explicit `TenantId`; empty rejected); notifications/automation (absent — nothing to abuse); AI context (permission-aware retrieval, minimization, validator, no shared memory); subscription admin (absent — nothing to leak); integration credentials (none exist).

Suspended-org containment now covers all business-data services (Batch 52: 3/3 regression tests + full suite 361/361). Support operations must follow the same probes before touching customer data (run the 46-test security selection against the provisioned host). No weakening for support convenience was or will be accepted.
