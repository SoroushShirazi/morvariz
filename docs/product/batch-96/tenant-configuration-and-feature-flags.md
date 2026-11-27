# Tenant Configuration & Feature Flags (Batch96)

- Tenant configuration = the registry row (DisplayName, ConfigRevision, ServiceStatus, OffboardingState) + subscription current revision + overrides. Mutations bump ConfigRevision and audit; reads are versioned snapshots.
- Flag taxonomy (never conflated): development flag (code, e.g. dev-inbox), internal release flag (build config), tenant entitlement (plan/override, evaluated per org), user permission (role grant, checked per request), emergency disable (would be an override with reason + expiry — none set).
- Every override carries reason + optional expiry + author; clearing is explicit (`ClearOverrideAsync`). No hidden permanent flags: unknown features are denied, expired overrides ignored, legacy grandfathering labeled.
- Authorization safety: configuration values never grant permissions; permissions never grant entitlements. Both checks stay in backend logic; the UI only explains.
