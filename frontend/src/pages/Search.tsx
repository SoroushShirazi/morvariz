// Global search across cases, customers and members. Results are real and
// organization-scoped; the backend applies permissions per entity.

import { useEffect, useState } from 'react';
import { Link, useParams, useSearchParams } from 'react-router';
import { useLang, tx } from '../i18n/lang';
import { Page, Section, Pill, Empty, ErrorBox, Skeleton, Field, TextInput, StatusText } from '../components/ui';
import { useApi } from '../components/useApi';

interface GlobalSearchResult {
  cases: { caseId: string; caseNumber: string; status: string }[];
  customers: { accountId: string; clinicName: string; customerCode: string | null; status: string }[];
  members: { membershipId: string; displayName: string; email: string | null; roleNames: string }[];
  total: number;
}

export function SearchPage() {
  const { t } = useLang();
  const { orgId } = useParams<{ orgId: string }>();
  const [searchParams, setSearchParams] = useSearchParams();
  const [q, setQ] = useState(searchParams.get('q') ?? '');
  // Debounce so every keystroke does not fire a request; the URL holds the
  // committed query so results are shareable and survive refresh/back-nav.
  const [debounced, setDebounced] = useState(q.trim());
  useEffect(() => {
    const timer = window.setTimeout(() => setDebounced(q.trim()), 300);
    return () => window.clearTimeout(timer);
  }, [q]);
  // Adopt browser back/forward navigation: if the URL query changed without
  // typing (q and the committed value both disagree), follow the URL.
  const urlQ = searchParams.get('q') ?? '';
  useEffect(() => {
    if (urlQ !== q && urlQ !== debounced) setQ(urlQ);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [urlQ]);
  useEffect(() => {
    const current = searchParams.get('q') ?? '';
    if (debounced !== current) {
      if (debounced.length === 0) {
        searchParams.delete('q');
        setSearchParams(searchParams, { replace: true });
      } else {
        setSearchParams({ q: debounced }, { replace: true });
      }
    }
    // Sync URL only; searchParams identity changes every render otherwise.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [debounced]);

  const result = useApi<GlobalSearchResult>(
    orgId && debounced.length >= 2 ? `/orgs/${orgId}/search?q=${encodeURIComponent(debounced)}` : null,
  );

  if (result.loading && result.data === null) return <Skeleton lines={4} />;
  if (result.error && !result.data) return <ErrorBox error={result.error} onRetry={() => result.refresh()} />;

  const trimmed = q.trim();

  return (
    <Page title={t.gsTitle} eyebrow={t.search} description={t.gsDesc}>
      <Section title={t.gsSearch} hint={t.gsHint}>
        <Field label={t.search}>
          <TextInput
            value={q}
            onChange={(e) => setQ(e.target.value)}
            placeholder={t.gsSearch}
            maxLength={100}
          />
        </Field>
      </Section>
      {trimmed.length > 0 && trimmed.length < 2 ? <Empty>{t.gsTypeMore}</Empty> : null}
      {trimmed.length >= 2 && result.data ? (
        <Section title={t.gsResults} hint={tx(t.gsTotal, { total: result.data.total })}>
          <div className="space-y-3">
            {result.data.cases.map((c) => (
              <Link key={c.caseId} to={`/org/${orgId}/cases/${c.caseId}`} className="block px-3 py-2.5 border border-[var(--border)] rounded-[var(--r-md)] bg-[var(--surface)] hover:border-[var(--border-strong)]">
                <div className="flex items-center justify-between gap-2 min-w-0">
                  <div className="flex items-center gap-2 min-w-0">
                    <Pill tone="info">{t.gsCaseKind}</Pill>
                    <span className="font-medium truncate flex-1 tnum" dir="ltr">{c.caseNumber}</span>
                  </div>
                  <Pill tone={c.status === 'Completed' ? 'ok' : 'info'}><StatusText code={c.status} /></Pill>
                </div>
              </Link>
            ))}
            {result.data.customers.map((c) => (
              <Link key={c.accountId} to={`/org/${orgId}/customer-accounts/${c.accountId}`} className="block px-3 py-2.5 border border-[var(--border)] rounded-[var(--r-md)] bg-[var(--surface)] hover:border-[var(--border-strong)]">
                <div className="flex items-center justify-between gap-2 min-w-0">
                  <div className="flex items-center gap-2 min-w-0">
                    <Pill tone="craft">{t.gsCustomerKind}</Pill>
                    <span className="font-medium truncate flex-1">{c.clinicName}</span>
                  </div>
                  {c.customerCode ? <span className="tnum text-xs st-mute shrink-0" dir="ltr">{c.customerCode}</span> : null}
                </div>
                <Pill tone={c.status === 'Active' ? 'ok' : 'mute'}><StatusText code={c.status} /></Pill>
              </Link>
            ))}
            {result.data.members.map((m) => (
              <Link key={m.membershipId} to={`/org/${orgId}/members`} className="block px-3 py-2.5 border border-[var(--border)] rounded-[var(--r-md)] bg-[var(--surface)] hover:border-[var(--border-strong)]">
                <div className="flex items-center justify-between gap-2 min-w-0">
                  <div className="flex items-center gap-2 min-w-0">
                    <Pill tone="mute">{t.gsMemberKind}</Pill>
                    <span className="font-medium truncate flex-1">{m.displayName}</span>
                  </div>
                  {m.email ? <span className="tnum text-xs st-mute shrink-0">{m.email}</span> : null}
                </div>
                <Pill tone="info">{m.roleNames}</Pill>
              </Link>
            ))}
            {result.data.cases.length === 0 && result.data.customers.length === 0 && result.data.members.length === 0 ? (
              <Empty>{t.gsNoResults}</Empty>
            ) : null}
          </div>
        </Section>
      ) : null}
    </Page>
  );
}
