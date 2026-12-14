# Frontend Dependency Map (Batch103)

pages → components/{ui,layout,FilterViews,AuthFrame} + api/client + hooks/useApi + i18n/lang + theme/display; studio/ModelViewport ← Studio.tsx (lazy import, handle-ref API); landing/* ← LandingPage only; no page→page imports except Cases↔CaseDetail (re-export) and shared bodies (ClinicDetailBody, CatalogItemBody). api/client ← all pages/components (single direction). No cycles; no cross-feature imports; theme/i18n are leaves. Verified by build + grep (no `from '../pages/` outside re-exports).
