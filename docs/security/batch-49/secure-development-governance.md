# Secure Development and Supply-Chain Governance

Classification: VERIFIED | DECISION REQUIRED (CI gates)

- Dependencies: central NuGet versions + `NuGetAudit=true` (build gate); `package-lock.json` committed; Batch 49 results: `dotnet list package --vulnerable --include-transitive` 0 vulnerable (all 7 projects), `npm audit --omit=dev` 0, solution build 0 warnings/0 errors. Transitive `System.Security.Cryptography.Pkcs` pinned (NU1902/03).
- Secrets: empty placeholders committed (`SigningKey ""`, `Pepper ""`, local `Trusted_Connection`); env/user-secrets-only with `ValidateOnStart` fail-fast; test-only keys labeled; `.gitignore` covers local overrides/keys/env/logs/filestore/dev-inbox/dist. Batch 49 secret scan (private-key markers, token prefixes, password assignments, hardcoded keys): no hits in `src/`.
- Review/release: migrations code-first reviewed (compat 150 asserted in tests); no CI workflows in-repo (no secret-scan workflow, no Dependabot/Renovate, no migration gate) — DECISION REQUIRED before claiming gated releases. Provenance: no signing/attestation today.
- Gates assessment: vulnerable-dependency gate EXISTS via NuGetAudit (build fails on known vulns); secret-scan gate MISSING in CI (local grep only); unreviewed-change gate MISSING as automation (process-only); insecure-config gate PARTIAL (`ValidateOnStart` fail-fast on keys/pepper/file caps); debug-exposure gate MANUAL (dev-only OpenAPI/dev-inbox flagged + logged, production 404s).
- Do not mandate tooling without compatibility/false-positive review; do not blindly upgrade (pin + audit first).
