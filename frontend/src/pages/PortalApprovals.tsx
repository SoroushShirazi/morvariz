// Feature 01 — Clinic Portal pending approvals worklist. Lists laboratory
// files shared with the clinic whose exact version has no clinic decision yet.

import { Link } from 'react-router';
import { useLang } from '../i18n/lang';
import { formatDateTime } from '../i18n/format';
import { Empty, ErrorBox, Page, Pill, Section, Skeleton } from '../components/ui';
import { Button as PrimaryButton } from '@/components/ui/button';
import { useApi } from '../components/useApi';

interface PendingApproval {
  caseId: string;
  caseNumber: string;
  assetId: string;
  fileName: string;
  assetVersion: number;
  sharedAtUtc: string;
}

export function PortalApprovalsPage() {
  const { t, lang } = useLang();
  const queue = useApi<PendingApproval[]>('/portal/approvals/pending');

  return (
    <Page
      title={t.pDashPendingApprovals}
      eyebrow={t.portal}
      description={t.pApprovalsHint}
      actions={
        <PrimaryButton asChild variant="secondary">
          <Link to="/portal">{t.portalBack}</Link>
        </PrimaryButton>
      }
    >
      <Section title={t.pDashPendingApprovals} hint={t.pApprovalsHint}>
        {queue.loading && !queue.data ? (
          <Skeleton lines={3} />
        ) : queue.error && !queue.data ? (
          <ErrorBox error={queue.error} onRetry={queue.refresh} />
        ) : (queue.data ?? []).length === 0 ? (
          <Empty>{t.pApprovalsEmpty}</Empty>
        ) : (
          <ul className="flex flex-col gap-2">
            {(queue.data ?? []).map((item) => (
              <li key={`${item.caseId}-${item.assetId}`} className="rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-1)]">
                <div className="flex flex-wrap items-start justify-between gap-2">
                  <div className="min-w-0">
                    <p className="flex flex-wrap items-center gap-2">
                      <Link
                        to={`/portal/cases/${item.caseId}`}
                        className="tnum inline-flex min-h-[32px] items-center font-semibold text-[var(--accent-ink)] underline underline-offset-4"
                      >
                        {item.caseNumber}
                      </Link>
                      <Pill tone="warn">{`v${item.assetVersion}`}</Pill>
                    </p>
                    <p className="mt-1 break-all text-sm font-semibold" dir="auto">
                      <span className="sr-only">{t.pApprovalsFile}: </span>
                      {item.fileName}
                    </p>
                    <p className="tnum mt-1 text-xs st-mute">{formatDateTime(item.sharedAtUtc, lang)}</p>
                  </div>
                  <PrimaryButton asChild variant="secondary">
                    <Link to={`/portal/cases/${item.caseId}?tab=approvals`}>{t.pApprovalsOpenCase}</Link>
                  </PrimaryButton>
                </div>
              </li>
            ))}
          </ul>
        )}
      </Section>
    </Page>
  );
}
