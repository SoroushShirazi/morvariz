// Feature 01 — Clinic Portal delivery list: clinic-scoped shipments with
// status, tracking reference and links to the owning case.

import { Link } from 'react-router';
import { useLang } from '../i18n/lang';
import { formatDateTime } from '../i18n/format';
import { Empty, ErrorBox, Page, Pill, Section, Skeleton, StatusText, type PillTone } from '../components/ui';
import { Button as PrimaryButton } from '@/components/ui/button';
import { useApi } from '../components/useApi';

interface PortalShipmentRow {
  shipmentId: string;
  shipmentNumber: string;
  caseId: string;
  caseNumber: string;
  status: string;
  method?: string | null;
  trackingRef?: string | null;
  createdAtUtc: string;
  handedOverAtUtc?: string | null;
  deliveredAtUtc?: string | null;
}

function shipmentTone(status: string): PillTone {
  if (status === 'Delivered') return 'ok';
  if (status === 'Failed' || status === 'Returned') return 'err';
  if (status === 'Ready' || status === 'HandedOver') return 'info';
  return 'mute';
}

export function PortalShipmentsPage() {
  const { t, lang } = useLang();
  const shipments = useApi<PortalShipmentRow[]>('/portal/shipments');

  return (
    <Page
      title={t.shipments}
      eyebrow={t.portal}
      description={t.portalShipmentsHint}
      actions={
        <PrimaryButton asChild variant="secondary">
          <Link to="/portal">{t.portalBack}</Link>
        </PrimaryButton>
      }
    >
      <Section title={t.shipments} hint={t.portalShipmentsHint}>
        {shipments.loading && !shipments.data ? (
          <Skeleton lines={3} />
        ) : shipments.error && !shipments.data ? (
          <ErrorBox error={shipments.error} onRetry={shipments.refresh} />
        ) : (shipments.data ?? []).length === 0 ? (
          <Empty>{t.noShipments}</Empty>
        ) : (
          <ul className="flex flex-col gap-2">
            {(shipments.data ?? []).map((s) => (
              <li key={s.shipmentId} className="rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-1)]">
                <div className="flex flex-wrap items-start justify-between gap-2">
                  <div className="min-w-0">
                    <p className="tnum text-sm font-bold">{s.shipmentNumber}</p>
                    <p className="mt-1 text-xs st-mute">
                      <Link
                        to={`/portal/cases/${s.caseId}`}
                        className="inline-flex min-h-[32px] items-center font-semibold text-[var(--accent-ink)] underline underline-offset-4"
                      >
                        {s.caseNumber}
                      </Link>
                    </p>
                  </div>
                  <Pill tone={shipmentTone(s.status)}><StatusText code={s.status} /></Pill>
                </div>
                <p className="mt-1 flex flex-wrap gap-x-3 gap-y-0.5 text-xs st-mute">
                  {s.method ? <span>{s.method}</span> : null}
                  {s.trackingRef ? <span className="break-all" dir="ltr">{s.trackingRef}</span> : null}
                </p>
                <p className="tnum mt-1 flex flex-wrap gap-x-3 gap-y-0.5 text-xs st-faint">
                  <span>{formatDateTime(s.createdAtUtc, lang)}</span>
                  {s.handedOverAtUtc ? <span>{formatDateTime(s.handedOverAtUtc, lang)}</span> : null}
                  {s.deliveredAtUtc ? <span>{formatDateTime(s.deliveredAtUtc, lang)}</span> : null}
                </p>
              </li>
            ))}
          </ul>
        )}
      </Section>
    </Page>
  );
}
