// Command Center — case files panel (exact-asset resume).
//
// Lists the selected case's real attachments via GET /cases/{caseId}/
// attachments and offers the reversible resume primitive: a deep link of the
// form /studio?caseId=&assetId= into the single existing Studio renderer.
// This panel never embeds a second 3D viewer — geometry stays in Studio.
// Measurement, note, and handoff counts are deliberately NOT shown here:
// they are per-asset or per-case reads owned by Studio and the Activity
// panel, and inventing counts from the attachment record would be fake.

import { Link } from 'react-router';
import { Lock } from 'lucide-react';
import { useLang } from '../../../i18n/lang';
import { formatDateTime } from '../../../i18n/format';
import { useApi } from '../../useApi';
import { Empty, ErrorBox, Section, Skeleton } from '../../ui';
import { isForbidden, type CommandAttachment } from './types';

function formatBytes(bytes: number): string {
  if (bytes < 1024) return `${bytes} B`;
  if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`;
  return `${(bytes / (1024 * 1024)).toFixed(1)} MB`;
}

function PermissionState({ scope }: { scope: string }) {
  const { t } = useLang();
  return (
    <div role="status" className="flex items-start gap-3 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 text-sm">
      <Lock aria-hidden className="mt-0.5 h-4 w-4 shrink-0 text-[var(--ink-3)]" />
      <div className="min-w-0">
        <p className="font-semibold">{t.ctNoAccess}</p>
        <p className="mt-0.5 text-xs st-mute">
          {t.ctScope}: <span className="tnum" dir="ltr">{scope}</span>
        </p>
      </div>
    </div>
  );
}

export function FilesPanel({
  orgId,
  caseId,
  caseNumber,
}: {
  orgId: string;
  caseId: string | null;
  caseNumber: string | null;
}) {
  const { t, lang } = useLang();
  const files = useApi<CommandAttachment[]>(caseId ? `/cases/${caseId}/attachments` : null);
  const rows = files.data ?? [];

  return (
    <Section
      title={t.files}
      hint={caseNumber ? <span className="tnum" dir="ltr">{caseNumber}</span> : undefined}
    >
      {!caseId ? (
        <Empty>{t.empty}</Empty>
      ) : files.loading && rows.length === 0 ? (
        <Skeleton lines={3} />
      ) : files.error ? (
        isForbidden(files.error) ? (
          <PermissionState scope="cases.read" />
        ) : (
          <ErrorBox error={files.error} onRetry={files.refresh} />
        )
      ) : rows.length === 0 ? (
        <Empty>{t.noFiles}</Empty>
      ) : (
        <ul className="flex flex-col gap-2">
          {rows.map((a) => (
            <li
              key={a.assetId}
              className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2.5 shadow-[var(--shadow-1)]"
            >
              <p className="min-w-0 truncate text-sm font-semibold" dir="auto" title={a.fileName}>
                {a.fileName}
              </p>
              <p className="tnum mt-0.5 text-xs st-mute" dir="ltr">
                v{a.version ?? '–'} · {formatBytes(a.sizeBytes)} · {formatDateTime(a.createdAtUtc, lang)}
              </p>
              <div className="mt-1">
                <Link
                  to={`/org/${orgId}/studio?caseId=${caseId}&assetId=${a.assetId}`}
                  className="inline-flex min-h-[44px] items-center text-xs font-semibold text-[var(--accent-ink)] underline underline-offset-4"
                >
                  {t.openInStudio}
                </Link>
              </div>
            </li>
          ))}
        </ul>
      )}
    </Section>
  );
}
