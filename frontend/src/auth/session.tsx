// Session: access token in runtime memory ONLY (never web storage); refresh token
// in the HttpOnly cookie (never JS-readable). Org context and selection state are
// UI metadata (re-validated server-side on every request) and may persist in
// sessionStorage; they grant nothing by themselves. Silent refresh on boot
// restores the session from the cookie; logout revokes server-side first.

import { createContext, useCallback, useContext, useEffect, useMemo, useState } from 'react';
import type { ReactNode } from 'react';
import { api, apiUrl, logoutRequest, setAccessToken, silentRefresh, type LoginResponse, type MembershipSummary, type Tokens } from '../api/client';
import { notifyPrefsUserChanged } from '../theme/prefs';

interface Session {
  tokens: Tokens | null;
  memberships: MembershipSummary[];
  requiresSelection: boolean;
  activeOrgId: string | null;
  /** False while the boot silent-refresh is still settling (reload with a
   *  live HttpOnly cookie). Guards must wait instead of redirecting to login. */
  ready: boolean;
  /** True when boot had prior-session metadata but the restore failed AND a
   *  reachability probe proved the server itself is unreachable (network down,
   *  not a 401). Guards keep the shell mounted so pages surface their honest
   *  ErrorBox states with retry, instead of bouncing to /login and blaming
   *  the user's credentials for a dead network. Cleared on the next login or
   *  successful refresh. */
  offline: boolean;
}

interface AuthContextValue extends Session {
  login: (userOrEmail: string, password: string, organizationId?: string) => Promise<LoginResponse>;
  loginWithOtp: (mobile: string, nationalCode: string, code: string, organizationId?: string) => Promise<LoginResponse>;
  loginWithEmailOtp: (email: string, code: string, organizationId?: string) => Promise<LoginResponse>;
  /** Sign out and revoke the refresh family. `immediate` clears the local
   *  session without waiting for the server round-trip; use it only when the
   *  current token can no longer open the next screen (first-organization
   *  creation), never for a normal user-initiated sign-out. */
  logout: (options?: { immediate?: boolean }) => Promise<void>;
}

const AuthContext = createContext<AuthContextValue | null>(null);

const initial: Session = { tokens: null, memberships: [], requiresSelection: false, activeOrgId: null, ready: true, offline: false };

interface StoredMeta {
  memberships: MembershipSummary[];
  requiresSelection: boolean;
  activeOrgId: string | null;
}

function readMeta(): StoredMeta | null {
  try {
    // Shared across tabs on purpose. This record holds UI metadata only
    // (membership/org ids, names, roles) — never a token. Keeping it in
    // sessionStorage made every *new tab* look signed-out even though the
    // HttpOnly refresh cookie was still valid, so RequireSession bounced to
    // /login. The credential itself still lives only in the HttpOnly cookie.
    const raw = localStorage.getItem('dl.session') ?? sessionStorage.getItem('dl.session');
    if (!raw) return null;
    const parsed = JSON.parse(raw) as Partial<StoredMeta>;
    if (!Array.isArray(parsed.memberships)) return null;
    // An "empty" meta (no memberships, no pending selection) carries no session
    // at all — treat it as absent so a fresh load never stalls in `ready=false`
    // (logout writes nothing; see writeMeta).
    if (parsed.memberships.length === 0 && parsed.requiresSelection !== true) return null;
    return {
      memberships: parsed.memberships,
      requiresSelection: parsed.requiresSelection === true,
      activeOrgId: typeof parsed.activeOrgId === 'string' ? parsed.activeOrgId : null,
    };
  } catch {
    return null;
  }
}

function writeMeta(s: Session): void {
  try {
    // Persist UI metadata only while it describes a session worth restoring.
    // After logout (empty memberships, no selection) remove the key entirely:
    // a stale empty record would make the next load wait on a restore that
    // can never come instead of redirecting to /login.
    if (s.memberships.length === 0 && !s.requiresSelection) {
      localStorage.removeItem('dl.session');
      sessionStorage.removeItem('dl.session');
      return;
    }
    const meta: StoredMeta = {
      memberships: s.memberships,
      requiresSelection: s.requiresSelection,
      activeOrgId: s.activeOrgId,
    };
    localStorage.setItem('dl.session', JSON.stringify(meta));
    // Drop the per-tab copy left by older builds.
    sessionStorage.removeItem('dl.session');
  } catch {
    /* storage may be unavailable; memory is the source of truth */
  }
}

/** Reachability probe for boot restore: GETs a side-effect-free endpoint. Any
 *  HTTP response (even 401/500) proves the server is reachable; ONLY a thrown
 *  network error (DNS/refused/aborted route) proves it is down. Never sends
 *  credentials that rotate state — CSRF mint is read-only server-side. */
async function isServerUnreachable(): Promise<boolean> {
  const controller = new AbortController();
  const timer = setTimeout(() => controller.abort(), 6000);
  try {
    await fetch(apiUrl('/auth/csrf'), { credentials: 'include', signal: controller.signal });
    return false;
  } catch {
    return true;
  } finally {
    clearTimeout(timer);
  }
}

export function AuthProvider({ children }: { children: ReactNode }) {
  const [session, setSession] = useState<Session>(() => {
    const meta = readMeta();
    if (!meta) return initial;
    // Tokens are NOT restored from storage (nothing credential-bearing is kept there).
    // apply() after login/refresh populates them; boot effect below tries silent refresh.
    // Until it settles, guards must show loading — never bounce to /login.
    return { tokens: null, ...meta, ready: false, offline: false };
  });

  useEffect(() => {
    writeMeta(session);
  }, [session]);

  // Boot: if UI metadata shows a prior session, try one silent rotation to
  // restore it. Logged-out visitors (no metadata) make no request at all.
  // (No mounted-once ref: StrictMode double-invokes this effect in dev and a
  // stale ref would strand `ready=false` on the second mount. Concurrent
  // restores are deduped by the client's single-flight refresh.)
  // Race guard: a login/logout that commits first flips `ready=true`, and this
  // stale restore must NOT overwrite it (logout → late success would resurrect
  // a revoked session; login → late success would swap in a superseded token).
  useEffect(() => {
    const meta = readMeta();
    if (!meta || (meta.memberships.length === 0 && !meta.requiresSelection)) return;
    let cancelled = false;
    void (async () => {
      try {
        const restored = await silentRefresh();
        if (cancelled) return;
        if (!restored) {
          // Metadata says "returning user" but no session came back. A 401
          // means the session is honestly dead (→ login redirect). A network
          // failure means the server is unreachable (→ keep the shell, show
          // error states). The refresh helper swallows that distinction, so
          // probe a side-effect-free endpoint: any HTTP response proves
          // reachability, only a thrown network error proves the server is down.
          if (await isServerUnreachable()) {
            if (cancelled) return;
            setSession((s) =>
              s.ready ? s : { ...s, offline: true },
            );
          }
          return;
        }
        // Phase 62: boot restore also adopts the account's scoped prefs.
        notifyPrefsUserChanged();
        setSession((s) =>
          s.ready ? s : { ...s, tokens: { accessToken: restored.accessToken, expiresAtUtc: restored.expiresAtUtc } },
        );
      } finally {
        if (!cancelled) setSession((s) => ({ ...s, ready: true }));
      }
    })();
    return () => {
      cancelled = true;
    };
  }, []);

  useEffect(() => {
    const onUnauthorized = () => {
      // Phase 62: session is gone — providers fall back to anonymous prefs.
      notifyPrefsUserChanged();
      setSession(initial);
    };
    const onRefreshed = (event: Event) => {
      const detail = (event as CustomEvent).detail as { accessToken?: string } | undefined;
      if (!detail?.accessToken) return;
      setSession((s) =>
        s.tokens
          ? { ...s, tokens: { ...s.tokens, accessToken: detail.accessToken! } }
          : s.offline
            ? {
                ...s,
                tokens: { accessToken: detail.accessToken! },
                offline: false,
              }
            : s,
      );
    };
    window.addEventListener('dl:unauthorized', onUnauthorized);
    window.addEventListener('dl:refreshed', onRefreshed);
    return () => {
      window.removeEventListener('dl:unauthorized', onUnauthorized);
      window.removeEventListener('dl:refreshed', onRefreshed);
    };
  }, []);

  const apply = useCallback((data: LoginResponse, orgId: string | null) => {
    // The client keeps the access token in runtime memory only — seed it here
    // so the very next request (e.g. first-org creation on a memberless
    // token, which has no cookie to refresh) is already authenticated.
    setAccessToken(data.tokens?.accessToken ?? null);
    // Phase 62: adopt this account's persisted display prefs (scoped keys win,
    // unscoped legacy keys stay readable as fallback), then tell providers.
    notifyPrefsUserChanged();
    setSession({
      tokens: data.tokens ?? null,
      memberships: data.memberships,
      requiresSelection: data.requiresSelection,
      activeOrgId: data.tokens && !data.requiresSelection ? (orgId ?? data.memberships[0]?.orgId ?? null) : null,
      ready: true,
      offline: false,
    });
  }, []);

  const login = useCallback(
    async (userOrEmail: string, password: string, organizationId?: string) => {
      const data = await api<LoginResponse>('/auth/login', {
        method: 'POST',
        body: JSON.stringify({ userOrEmail, password, organizationId: organizationId ?? null }),
      });
      apply(data, organizationId ?? null);
      return data;
    },
    [apply],
  );

  const loginWithOtp = useCallback(
    async (mobile: string, nationalCode: string, code: string, organizationId?: string) => {
      const data = await api<LoginResponse>('/auth/otp/verify', {
        method: 'POST',
        body: JSON.stringify({ mobile, nationalCode, code, organizationId: organizationId ?? null }),
      });
      apply(data, organizationId ?? null);
      return data;
    },
    [apply],
  );

  const loginWithEmailOtp = useCallback(
    async (email: string, code: string, organizationId?: string) => {
      const data = await api<LoginResponse>('/auth/email-otp/verify', {
        method: 'POST',
        body: JSON.stringify({ email, code, organizationId: organizationId ?? null }),
      });
      apply(data, organizationId ?? null);
      return data;
    },
    [apply],
  );

  const logout = useCallback(async (options?: { immediate?: boolean }) => {
    // Revoke the refresh family server-side (the cookie is sent automatically;
    // antiforgery is enforced by the endpoint). logoutRequest never rotates, so
    // no orphaned family can survive. The request is started before local state
    // clears because the cookie, not the memory token, authorizes it.
    const revoke = logoutRequest();
    const clearLocal = (confirmed: boolean | null) => {
      setAccessToken(null);
      // Phase 62: the token is gone, so providers fall back to the anonymous
      // (unscoped) prefs; the next account resolves its own scoped keys.
      notifyPrefsUserChanged();
      if (confirmed === false) {
        try {
          sessionStorage.setItem('dl.logoutDirty', '1');
        } catch {
          /* ignore */
        }
      }
      try {
        localStorage.removeItem('dl.session');
        sessionStorage.removeItem('dl.session');
        sessionStorage.setItem('dl.signedOut', '1');
      } catch {
        /* ignore */
      }
      setSession(initial);
    };

    if (options?.immediate) {
      // A screen transition is waiting on this: clear now so guards render the
      // signed-out state, then record a failed revocation out of band.
      clearLocal(null);
      if (!(await revoke)) {
        try {
          sessionStorage.setItem('dl.logoutDirty', '1');
        } catch {
          /* ignore */
        }
      }
      return;
    }

    // Normal sign-out: local state clears regardless (offline logout still signs
    // this tab out), but a network failure is recorded, never presented as a
    // clean server-side logout.
    clearLocal(await revoke);
  }, []);

  const value = useMemo(() => ({ ...session, login, loginWithOtp, loginWithEmailOtp, logout }), [session, login, loginWithOtp, loginWithEmailOtp, logout]);
  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuth(): AuthContextValue {
  const ctx = useContext(AuthContext);
  if (!ctx) throw new Error('useAuth must be used inside AuthProvider');
  return ctx;
}
