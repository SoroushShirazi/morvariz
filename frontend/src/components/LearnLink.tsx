// MP05 contextual entry point: a quiet "Learn" link from real work areas into
// the matching academy journey. The destination enforces authorization; the
// link itself carries no record data.
import { Link } from 'react-router';
import { useLang } from '../i18n/lang';

export function LearnLink({ orgId, journey }: { orgId: string; journey: string }) {
  const { t } = useLang();
  return (
    <Link
      to={`/org/${orgId}/academy?tab=learn&journey=${journey}`}
      className="inline-flex min-h-[44px] items-center gap-1 rounded-[var(--r-sm)] px-3 py-2 text-sm font-semibold underline underline-offset-4 hover:text-[var(--accent-ink)]"
    >
      {t.learn}
    </Link>
  );
}
