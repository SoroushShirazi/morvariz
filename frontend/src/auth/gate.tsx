// Session gate: single decision point after any login.
// tokens+org → workspace · tokens without org (memberless) → create org · nothing → login
// (with ?next= for post-login resume of the originally requested protected route).

import { Link, Navigate, useLocation } from 'react-router';
import { useAuth } from '../auth/session';
import { useLang } from '../i18n/lang';
import { LoadingScreen } from '../components/ui/loading-screen';
import { landingPath, readLanding } from '../components/navMeta';

export function safeNext(value: string | null): string | null {
  if (!value) return null;
  if (!value.startsWith('/')) return null;
  if (value.startsWith('//')) return null;
  return value;
}

/** Boot/restore loading: explanatory (never blank), announced via role=status,
 *  focusable + focused on mount so reload-with-cookie and gate waits never
 *  strand keyboard/screen-reader users on <body>. Redirects themselves leave
 *  focus to the destination page (out of gate scope to edit). */
function BootLoading() {
  return (
    <main aria-busy="true" tabIndex={-1} ref={(el) => { el?.focus({ preventScroll: true }); }}>
      <LoadingScreen variant="boot" />
    </main>
  );
}

export function Gate() {
  const session = useAuth();
  if (!session.ready) return <BootLoading />;
  if (!session.tokens) return <Navigate to="/login" replace />;
  // G06-S2: clinic-scoped (dentist-portal) principals land in the portal
  // shell, never the lab workspace. Single-membership scoped login carries
  // the scope on its summary; multi-membership selection resolves per org.
  const scoped = session.memberships.find((m) => m.orgId === session.activeOrgId)?.portalClinicId
    ?? (session.memberships.length === 1 ? session.memberships[0]?.portalClinicId : undefined);
  if (scoped) return <Navigate to="/portal" replace />;
  // MP02 preferred landing: validated module key → in-org path. Unknown or
  // cleared keys fall back to the workspace home; the destination page itself
  // enforces authorization, so a stale preference can never expose anything.
  // Stale activeOrg (removed membership, revoked org) must never loop against
  // the AppShell forbidden wall: fall back to the first live membership, and
  // only memberless sessions reach /orgs/new.
  const activeValid = session.activeOrgId && session.memberships.some((m) => m.orgId === session.activeOrgId)
    ? session.activeOrgId
    : null;
  const targetOrg = activeValid ?? session.memberships[0]?.orgId ?? null;
  if (targetOrg) {
    const suffix = landingPath(readLanding());
    return <Navigate to={`/org/${targetOrg}${suffix ?? ''}`} replace />;
  }
  return <Navigate to="/orgs/new" replace />;
}

export function RequireSession({ children }: { children: React.ReactNode }) {
  const session = useAuth();
  const location = useLocation();
  if (!session.ready) return <BootLoading />;
  if (!session.tokens) {
    // Offline, not signed out: boot had prior-session metadata but the server
    // is unreachable. Keep the shell mounted so each surface reports its own
    // honest error state with retry — bouncing to /login would blame the
    // user's credentials for a dead network. A 401 (reachable server, dead
    // session) still redirects below.
    if (session.offline) return <>{children}</>;
    // First-org onboarding is a one-shot screen: after signing in, a member is
    // always routed to their organization, so carrying /orgs/new as `next`
    // would bounce them back to an empty create form.
    const next = location.pathname === '/orgs/new' ? '' : `${location.pathname}${location.search}`;
    return <Navigate to={next ? `/login?next=${encodeURIComponent(next)}` : '/login'} replace />;
  }
  return <>{children}</>;
}

/** Portal eligibility wall: a lab membership without a linked clinic must see
 *  ONE localized denial state — never the portal pages themselves. Mounting
 *  them would fire every portal query (cases, updates, account, …) into 403s
 *  and spray console errors. Children stay unmounted, so zero portal API
 *  calls fire. The server remains the authority; this is navigation honesty,
 *  not a security boundary (same contract as the AppShell forbidden wall). */
export function RequirePortal({ children }: { children: React.ReactNode }) {
  const session = useAuth();
  const { t } = useLang();
  if (!session.ready) return <BootLoading />;
  const eligible = session.memberships.some(
    (m) => (m.orgId === session.activeOrgId || session.memberships.length === 1) && m.portalClinicId,
  );
  if (eligible) return <>{children}</>;
  return (
    <main className="mx-auto flex min-h-dvh w-full max-w-xl flex-col items-center justify-center gap-3 p-6 text-center">
      <h1 className="font-display text-xl font-bold">{t.trkNoAccessTitle}</h1>
      <p className="text-sm st-mute">{t.trkNoAccessBody}</p>
      <Link
        to="/gate"
        className="min-h-[44px] rounded-[var(--r-md)] bg-[var(--accent)] px-4 py-2 text-sm font-semibold text-[var(--on-accent)] hover:opacity-90"
      >
        {t.trkBackToWorkspace}
      </Link>
    </main>
  );
}
