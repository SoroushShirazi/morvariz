// Session gate: single decision point after any login.
// tokens+org → workspace · tokens without org (memberless) → create org · nothing → login
// (with ?next= for post-login resume of the originally requested protected route).

import { Navigate, useLocation } from 'react-router';
import { useAuth } from '../auth/session';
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
    // First-org onboarding is a one-shot screen: after signing in, a member is
    // always routed to their organization, so carrying /orgs/new as `next`
    // would bounce them back to an empty create form.
    const next = location.pathname === '/orgs/new' ? '' : `${location.pathname}${location.search}`;
    return <Navigate to={next ? `/login?next=${encodeURIComponent(next)}` : '/login'} replace />;
  }
  return <>{children}</>;
}
