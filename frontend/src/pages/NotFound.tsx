// Unknown-route fallback. Replaces the old silent redirect to /gate: the user
// keeps the URL they typed, sees a real page with an h1, and has one clear way
// back. Rendered inside AppShell for /org/:orgId/* so the workspace chrome and
// its own organization home stay available.

import { Link, useLocation, useParams } from 'react-router';
import { Page } from '../components/ui';
import { useLang } from '../i18n/lang';

export function NotFoundPage() {
  const { t } = useLang();
  const { orgId } = useParams<{ orgId: string }>();
  const location = useLocation();
  const home = orgId ? `/org/${orgId}` : '/';
  const attempted = `${location.pathname}${location.search}`;
  return (
    <Page title={t.notFoundTitle} eyebrow={orgId ? t.navGroupWorkspace : undefined}>
      <div className="max-w-xl rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-4 shadow-[var(--shadow-1)]">
        <p className="text-sm st-mute">{t.notFoundBody}</p>
        <p className="mt-3 break-all rounded-[var(--r-sm)] bg-[var(--surface-tint)] px-2.5 py-2 font-mono text-xs st-faint" dir="ltr">
          {attempted}
        </p>
        <Link
          to={home}
          className="mt-4 inline-flex min-h-[44px] items-center rounded-[var(--r-md)] bg-[var(--accent)] px-4 py-2 text-sm font-semibold text-[var(--on-accent)] hover:opacity-90"
        >
          {t.home}
        </Link>
      </div>
    </Page>
  );
}
