// Onboarding checklist: computed from real system state, never hardcoded.

import { Link, useParams } from 'react-router';
import { useLang, tx } from '../i18n/lang';
import { serverText } from '../i18n/serverText';
import { Page, Section, Pill, Empty, ErrorBox, Skeleton } from '../components/ui';
import { useApi } from '../components/useApi';

interface OnboardingItem {
  key: string;
  label: string;
  description: string | null;
  isComplete: boolean;
  nextActionUrl: string | null;
  labelCode?: string | null;
  descriptionCode?: string | null;
}

interface OnboardingChecklist {
  items: OnboardingItem[];
  completedCount: number;
  totalCount: number;
  percentComplete: number;
}

export function OnboardingPage() {
  const { t } = useLang();
  const { orgId } = useParams<{ orgId: string }>();

  const checklist = useApi<OnboardingChecklist>(orgId ? `/orgs/${orgId}/onboarding-checklist` : null);

  if (checklist.loading && !checklist.data) return <Skeleton lines={4} />;
  if (checklist.error && !checklist.data) return <ErrorBox error={checklist.error} onRetry={() => checklist.refresh()} />;
  if (!checklist.data) return <Empty>{t.obTitle}</Empty>;

  const data = checklist.data;
  const pct = Math.round(data.percentComplete * 100);

  return (
    <Page title={t.obTitle} eyebrow={t.obChecklist} description={t.obDesc}>
      <Section title={t.obProgressTitle} hint={tx(t.obCount, { done: data.completedCount, total: data.totalCount })}>
        <div className="bg-[var(--surface)] border border-[var(--border)] rounded-[var(--r-md)] p-3">
          <div className="flex items-center justify-between mb-2">
            <span className="font-medium">{t.obChecklist}</span>
            <span className="tnum font-bold">{pct}%</span>
          </div>
          <div
            className="w-full bg-[var(--bg-deep)] rounded-full h-2"
            role="progressbar"
            aria-label={t.obProgressTitle}
            aria-valuemin={0}
            aria-valuemax={100}
            aria-valuenow={pct}
          >
            <div className="bg-[var(--accent)] h-2 rounded-full" style={{ width: `${data.percentComplete * 100}%` }} />
          </div>
        </div>
      </Section>
      <Section title={t.obItemsTitle} hint={t.obItemsHint}>
        {data.items.length === 0 ? <Empty>{t.obEmpty}</Empty> : (
          <div className="space-y-2">
            {data.items.map((item) => (
              <div key={item.key} className="flex items-center justify-between gap-3 px-3 py-2.5 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)]">
                <div className="flex items-center gap-2 flex-1 min-w-0">
                  <Pill tone={item.isComplete ? 'ok' : 'mute'}>{item.isComplete ? t.obDone : t.obPending}</Pill>
                  <span className="font-medium truncate">{serverText(t, item.labelCode, item.label)}</span>
                  {item.description && (
                    <span className="ms-auto text-xs st-mute max-w-[26rem] truncate">
                      {serverText(t, item.descriptionCode, item.description)}
                    </span>
                  )}
                </div>
                {item.nextActionUrl ? (
                  <Link
                    to={item.nextActionUrl}
                    className="shrink-0 min-h-[44px] inline-flex items-center px-3 py-1.5 rounded-[var(--r-sm)] border border-[var(--border)] text-xs text-[var(--ink-2)] hover:border-[var(--accent)]"
                  >
                    {item.isComplete ? t.obReview : t.obDo}
                  </Link>
                ) : null}
              </div>
            ))}
          </div>
        )}
      </Section>
    </Page>
  );
}
