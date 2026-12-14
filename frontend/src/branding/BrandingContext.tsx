// Feature 40: single source of truth for published portal branding.
// Fetches the caller's own published configuration (or the safe platform
// fallback), applies validated design tokens as scoped CSS variables, and
// clears everything when the portal context changes or unmounts. Drafts
// never flow through this provider. Backend remains authoritative.

import { createContext, useCallback, useContext, useEffect, useMemo, useRef, useState } from 'react';
import type { ReactNode } from 'react';
import { api, apiDownload } from '../api/client';
import { useLang } from '../i18n/lang';

export interface PublishedBranding {
  orgId: string;
  displayName: string;
  shortName?: string | null;
  welcomeText?: string | null;
  primaryLogo?: { assetId: string } | null;
  darkLogo?: { assetId: string } | null;
  compactLogo?: { assetId: string } | null;
  favicon?: { assetId: string } | null;
  primaryColor?: string | null;
  secondaryColor?: string | null;
  accentColor?: string | null;
  themeMode: string;
  emailDisplayName?: string | null;
  emailFooterText?: string | null;
  emailUseBrandAccent: boolean;
  version: number;
  publishedAtUtc: string;
  isFallback: boolean;
}

interface BrandingState {
  branding: PublishedBranding | null;
  loading: boolean;
  error: unknown;
  logoUrl: string | null;
  refresh: () => void;
}

const BrandingContext = createContext<BrandingState | null>(null);

function isHex(value: string | null | undefined): value is string {
  return typeof value === 'string' && /^#[0-9a-fA-F]{6}$/.test(value);
}

export function BrandingProvider({ children }: { children: ReactNode }) {
  const { lang } = useLang();
  const [branding, setBranding] = useState<PublishedBranding | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<unknown>(null);
  const [logoUrl, setLogoUrl] = useState<string | null>(null);
  const [nonce, setNonce] = useState(0);
  const logoObjectUrl = useRef<string | null>(null);

  const refresh = useCallback(() => setNonce((n) => n + 1), []);

  useEffect(() => {
    let cancelled = false;
    setLoading(true);
    setError(null);
    api<PublishedBranding>('/portal/branding')
      .then((value) => {
        if (cancelled) return;
        setBranding(value);
      })
      .catch((err: unknown) => {
        if (cancelled) return;
        setError(err);
        setBranding(null);
      })
      .finally(() => {
        if (!cancelled) setLoading(false);
      });
    return () => {
      cancelled = true;
    };
  }, [nonce]);

  useEffect(() => {
    if (logoObjectUrl.current) {
      URL.revokeObjectURL(logoObjectUrl.current);
      logoObjectUrl.current = null;
    }
    setLogoUrl(null);
    if (!branding || branding.isFallback || !branding.primaryLogo) return;
    let cancelled = false;
    void apiDownload('/portal/branding/logos/primary/content')
      .then((blob) => {
        if (cancelled) return;
        const url = URL.createObjectURL(blob);
        logoObjectUrl.current = url;
        setLogoUrl(url);
      })
      .catch(() => {
        // Missing/unreadable logo falls back to the text identity — the
        // portal must never render a broken image as the normal state.
        if (!cancelled) setLogoUrl(null);
      });
    return () => {
      cancelled = true;
      if (logoObjectUrl.current) {
        URL.revokeObjectURL(logoObjectUrl.current);
        logoObjectUrl.current = null;
      }
    };
  }, [branding?.orgId, branding?.version, branding?.primaryLogo?.assetId]);

  // Scoped design tokens: validated hex only, lowercase; nothing else can
  // reach the stylesheet (no arbitrary CSS, no inline scripts).
  const tokens = useMemo(() => {
    const style: Record<string, string> = {};
    if (branding && !branding.isFallback) {
      if (isHex(branding.primaryColor)) style['--brand-primary'] = branding.primaryColor.toLowerCase();
      if (isHex(branding.secondaryColor)) style['--brand-secondary'] = branding.secondaryColor.toLowerCase();
      if (isHex(branding.accentColor)) style['--brand-accent'] = branding.accentColor.toLowerCase();
    }
    return style;
  }, [branding]);

  // Organization-enforced light mode applies inside the portal wrapper only
  // (never the whole document), so user preferences elsewhere are untouched.
  const forceLight = branding !== null && !branding.isFallback && branding.themeMode === 'Light';

  const value = useMemo(
    () => ({ branding, loading, error, logoUrl, refresh }),
    [branding, loading, error, logoUrl, refresh],
  );

  return (
    <BrandingContext.Provider value={value}>
      <div
        data-brand={branding && !branding.isFallback ? 'org' : 'platform'}
        data-theme={forceLight ? 'light' : undefined}
        style={tokens}
        className="contents"
        lang={lang}
      >
        {children}
      </div>
    </BrandingContext.Provider>
  );
}

export function useBranding(): BrandingState {
  const ctx = useContext(BrandingContext);
  if (!ctx) throw new Error('useBranding must be used inside BrandingProvider');
  return ctx;
}
