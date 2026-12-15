// MP12 shared tooth detail: one panel used by the full chart page and the case page.
// It shows only persisted case lines plus case-level files. Prosthesis groups and unit roles are
// rendered exactly as supplied; the panel never infers bridge/abutment/pontic relationships and
// never attaches a case file to a specific tooth.

import { Link } from 'react-router';
import { Button, Pill, StatusText } from '../components/ui';
import { tx, useLang } from '../i18n/lang';
import { formatCount } from '../i18n/format';
import {
  activeLineCount,
  cancelledLineCount,
  notationValue,
  toothKindLabel,
  type CaseChart,
  type ChartAsset,
  type ChartLine,
  type ChartTooth,
  type Notation,
} from './Odontogram';

function formatBytes(bytes: number): string {
  if (bytes < 1024) return `${bytes} B`;
  if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`;
  return `${(bytes / (1024 * 1024)).toFixed(1)} MB`;
}

export function scanRoleLabel(t: Record<string, string>, role?: string | null): string {
  switch (role) {
    case 'upper-arch': return t.scanRoleUpperArch;
    case 'lower-arch': return t.scanRoleLowerArch;
    case 'antagonist': return t.scanRoleAntagonist;
    case 'bite-registration': return t.scanRoleBiteRegistration;
    case 'prepared-tooth': return t.scanRolePreparedTooth;
    case 'pre-operative': return t.scanRolePreOperative;
    case 'implant-scan-body': return t.scanRoleImplantScanBody;
    case 'gingival': return t.scanRoleGingival;
    case 'die': return t.scanRoleDie;
    case 'model-scan': return t.scanRoleModelScan;
    case 'wax-up': return t.scanRoleWaxUp;
    case 'existing-restoration': return t.scanRoleExistingRestoration;
    case 'reference': return t.scanRoleReference;
    default: return role?.trim() ? role : t.scanRoleUnassigned;
  }
}

function CaseFiles({ assets }: { assets: ChartAsset[] }) {
  const { t } = useLang();
  return (
    <section aria-labelledby="chart-case-files" className="border-t border-[var(--border)] pt-3">
      <h4 id="chart-case-files" className="text-xs font-bold">{t.chartCaseFiles}</h4>
      <p className="mt-0.5 text-[0.68rem] st-faint">{t.chartCaseFilesHint}</p>
      {assets.length === 0 ? (
        <p className="mt-2 text-xs st-mute">{t.chartNoCaseFiles}</p>
      ) : (
        <ul className="mt-2 flex flex-col gap-1.5">
          {assets.map((asset) => (
            <li key={asset.assetId} className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-2 py-1.5 text-xs">
              <p className="truncate font-medium">{asset.fileName}</p>
              <p className="tnum mt-0.5 flex flex-wrap gap-x-2 st-faint">
                <span>{scanRoleLabel(t, asset.role)}</span>
                <span>· <span dir="ltr">{formatBytes(asset.sizeBytes)}</span></span>
                <span dir="ltr">· v{asset.version}</span>
              </p>
            </li>
          ))}
        </ul>
      )}
    </section>
  );
}

function LineCard({ line }: { line: ChartLine }) {
  const { t, lang } = useLang();
  return (
    <li className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-2.5 py-2 text-xs">
      <div className="flex items-start justify-between gap-2">
        <div className="min-w-0">
          <p className="truncate font-semibold">{line.catalogName}</p>
          <p className="tnum text-[0.65rem] st-faint" dir="ltr">{line.catalogCode}</p>
        </div>
        <Pill tone={line.status === 'Active' ? 'ok' : 'mute'}><StatusText code={line.status} /></Pill>
      </div>
      <p className="tnum mt-1 st-mute">
        {line.shade}
        {line.shadeSystem?.trim() ? ` (${line.shadeSystem})` : ''} · <span dir="ltr">×{formatCount(line.quantity, lang)}</span>
        {line.catalogCategory?.trim() ? ` · ${line.catalogCategory}` : ''}
      </p>
      {line.material?.trim() ? <p className="mt-0.5 st-mute">{t.material}: {line.material}</p> : null}
      {line.implantSystem?.trim() ? (
        <p className="mt-0.5 st-mute">
          {t.implantSystem}: {line.implantSystem}
          {line.implantComponentRef?.trim() ? ` · ${line.implantComponentRef}` : ''}
        </p>
      ) : null}
      {line.unitRole?.trim() ? (
        <p className="mt-0.5 st-mute">
          {t.chartUnitRole}: <bdi>{line.unitRole}</bdi>
        </p>
      ) : null}
      {line.catalogIsActive === false && line.catalogCode !== '—' ? (
        <p className="mt-1 rounded-[3px] bg-[var(--warn-soft)] px-1.5 py-0.5 font-medium text-[var(--warn)]">
          {t.chartCatalogRetired}
        </p>
      ) : null}
      {line.notes?.trim() ? (
        <p className="mt-1 border-t border-[var(--border)] pt-1 st-faint">
          <span className="font-medium">{t.chartLineNotes}:</span> {line.notes}
        </p>
      ) : null}
    </li>
  );
}

export function ToothDetailPanel({
  tooth,
  chart,
  notation,
  orgId,
  caseId,
  onAddItem,
  showCaseFiles = true,
}: {
  tooth: ChartTooth | null;
  chart: CaseChart;
  notation: Notation;
  orgId?: string;
  caseId?: string;
  onAddItem?: (code: string) => void;
  showCaseFiles?: boolean;
}) {
  const { t, lang } = useLang();
  const assets = chart.assets ?? [];
  const workbenchHref = orgId && caseId ? `/org/${orgId}/studio?caseId=${caseId}` : null;
  const addHref = orgId && caseId && tooth
    ? `/org/${orgId}/cases/${caseId}?addLine=1&tooth=${encodeURIComponent(tooth.code)}`
    : null;
  const active = tooth ? activeLineCount(tooth) : 0;
  const cancelled = tooth ? cancelledLineCount(tooth) : 0;

  return (
    <aside
      aria-labelledby="tooth-detail-title"
      className="flex w-full flex-col gap-3 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 lg:w-80 lg:shrink-0"
    >
      <div className="flex items-start justify-between gap-2">
        <div className="min-w-0">
          <p className="eyebrow">{t.chartDetails}</p>
          <h3 id="tooth-detail-title" className="mt-0.5 truncate text-base font-bold">
            {tooth ? t.dentalChart : t.chartDetails}
          </h3>
        </div>
        {tooth ? <Pill tone="info">{toothKindLabel(t, tooth.kind)}</Pill> : null}
      </div>

      {!tooth ? (
        <p className="rounded-[var(--r-sm)] border border-dashed border-[var(--border-strong)] bg-[var(--surface)] px-3 py-4 text-xs st-mute">
          {t.chartSelectTooth}
        </p>
      ) : (
        <>
          <div className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] p-2.5">
            <div className="flex items-baseline justify-between gap-2">
              <bdi className="tnum text-2xl font-bold">{notationValue(tooth, notation)}</bdi>
              <span className="text-[0.65rem] font-semibold uppercase tracking-[0.12em] st-faint">{notation}</span>
            </div>
            <dl className="mt-2 grid grid-cols-3 gap-1.5 text-[0.68rem]">
              <div><dt className="st-faint">{t.chartNotationFdi}</dt><dd className="tnum font-semibold"><bdi>{tooth.code}</bdi></dd></div>
              <div><dt className="st-faint">{t.chartNotationUniversal}</dt><dd className="tnum font-semibold"><bdi>{tooth.universal}</bdi></dd></div>
              <div><dt className="st-faint">{t.chartNotationPalmer}</dt><dd className="tnum font-semibold"><bdi>{tooth.palmer}</bdi></dd></div>
            </dl>
          </div>

          <dl className="grid grid-cols-2 gap-x-3 gap-y-1.5 text-xs">
            <div><dt className="st-faint">{t.chartDentitionLabel}</dt><dd>{tooth.dentition === 'deciduous' ? t.chartDeciduous : t.chartPermanent}</dd></div>
            <div><dt className="st-faint">{t.chartArch}</dt><dd>{tooth.arch === 'maxilla' ? t.jawUpper : t.jawLower}</dd></div>
            <div><dt className="st-faint">{t.chartQuadrant}</dt><dd className="tnum">{formatCount(tooth.quadrant, lang)}</dd></div>
            <div><dt className="st-faint">{t.chartPosition}</dt><dd className="tnum">{formatCount(tooth.position, lang)}</dd></div>
          </dl>

          <p className="text-[0.68rem] st-faint">{t.chartAnatomyNote}</p>

          <div className="border-t border-[var(--border)] pt-3">
            <div className="flex items-center justify-between gap-2">
              <h4 className="text-xs font-bold">{t.chartRecordedItems}</h4>
              <span className="tnum flex gap-2 text-[0.65rem] st-faint">
                {active > 0 ? <span>{tx(t.chartActiveCount, { count: formatCount(active, lang) })}</span> : null}
                {cancelled > 0 ? <span>{tx(t.chartCancelledCount, { count: formatCount(cancelled, lang) })}</span> : null}
              </span>
            </div>

            {tooth.lines.length === 0 ? (
              <p className="mt-2 rounded-[var(--r-sm)] border border-dashed border-[var(--border-strong)] bg-[var(--surface)] px-3 py-3 text-xs st-mute">
                {t.chartNoItems}
              </p>
            ) : (
              <div className="mt-2 flex flex-col gap-2">
                {(() => {
                  const groups: { key: string; groupId: string | null; lines: ChartLine[] }[] = [];
                  for (const line of tooth.lines) {
                    const groupId = line.prosthesisGroupId?.trim() || null;
                    if (groupId) {
                      const found = groups.find((group) => group.groupId === groupId);
                      if (found) {
                        found.lines.push(line);
                        continue;
                      }
                    }
                    groups.push({
                      key: groupId ? `group-${groupId}` : `line-${line.lineId}`,
                      groupId,
                      lines: [line],
                    });
                  }
                  return groups.map((group) => (
                    <div key={group.key} className="flex flex-col gap-1.5">
                      {group.groupId ? (
                        <p className="tnum text-[0.65rem] font-semibold st-faint">
                          {t.chartProsthesisGroup}: <bdi title={group.groupId} dir="ltr">{group.groupId.slice(0, 8)}</bdi>
                        </p>
                      ) : null}
                      <ul className="flex flex-col gap-1.5">
                        {group.lines.map((line) => <LineCard key={line.lineId} line={line} />)}
                      </ul>
                    </div>
                  ));
                })()}
              </div>
            )}
          </div>

          <div className="flex flex-col gap-2 border-t border-[var(--border)] pt-3">
            {onAddItem && chart.canAddItems ? (
              <Button onClick={() => onAddItem(tooth.code)}>{t.chartAddItem}</Button>
            ) : addHref && chart.canAddItems ? (
              <Link
                to={addHref}
                className="inline-flex min-h-[44px] items-center justify-center rounded-[var(--r-sm)] bg-[var(--accent)] px-4 py-2 text-sm font-semibold text-[var(--on-accent)] shadow-[var(--shadow-1)] transition-colors hover:bg-[var(--accent-ink)]"
              >
                {t.chartAddItem}
              </Link>
            ) : null}
            {workbenchHref ? (
              <Link
                to={workbenchHref}
                className="inline-flex min-h-[44px] items-center justify-center rounded-[var(--r-sm)] border border-[var(--border-strong)] bg-[var(--surface)] px-3 py-1.5 text-sm font-medium text-[var(--ink)] shadow-[var(--shadow-1)] transition-colors hover:border-[var(--accent)] hover:text-[var(--accent-ink)]"
              >
                {t.chartOpenStudio}
              </Link>
            ) : null}
          </div>
        </>
      )}

      {showCaseFiles ? <CaseFiles assets={assets} /> : null}
    </aside>
  );
}
