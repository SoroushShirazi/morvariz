# Scan Role Catalog (Batch106 — NEW, code-enforced)

`AssetScanRole` (Domain/Files/DigitalAsset.cs): upper-arch, lower-arch, antagonist, bite-registration, prepared-tooth, pre-operative, implant-scan-body, gingival, die, model-scan, wax-up, existing-restoration, reference. Stored on `CaseAssetLink.Role` (nullable nvarchar(32), M89), never on the asset row. Rules: closed allowlist (unknown → 422 Validation); null = Unassigned bucket; change/clear audited (`asset.role-set`); case-scoped (same file may carry different roles in different cases — by design). UI labels: 15 i18n keys × fa/en/ar/de.
