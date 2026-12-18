// Module 06: technician directory with search, status filter, pagination,
// org-unit creation and the deep professional record dialog.

import { useEffect, useState } from 'react';
import { Plus, Search } from 'lucide-react';
import { api } from '../../api/client';
import { useApi } from '../useApi';
import {
  Button, Dialog, Empty, ErrorBox, Field, Pill, SecondaryButton, Section, Select,
  Skeleton, TextArea, TextInput,
} from '../ui';
import { useLang } from '../../i18n/lang';
import { formatCount } from '../../i18n/format';
import type {
  TechnicianDirectoryPageView, WorkforceOrgUnitRefView, WorkforceWorkcellRefView,
} from './workforceTypes';
import { PagerBar, StatusPill, WfError } from './workforceBits';
import { pageCount, unitKindLabel } from './workforceUi';
import { TechnicianDetailDialog } from './TechnicianDetailDialog';

const STATUSES = ['Active', 'Invited', 'Suspended', 'Inactive', 'Archived'];

export function WorkforcePeopleTab({ orgId, canManage, orgUnits, workcells, onSharedChanged }: {
  orgId: string;
  canManage: boolean;
  orgUnits: WorkforceOrgUnitRefView[];
  workcells: WorkforceWorkcellRefView[];
  onSharedChanged: () => void;
}) {
  const { t, lang } = useLang();
  const dict = t as unknown as Record<string, unknown>;
  const base = `/orgs/${orgId}/workforce`;
  const [searchInput, setSearchInput] = useState('');
  const [query, setQuery] = useState('');
  const [status, setStatus] = useState('');
  const [page, setPage] = useState(1);
  const [selected, setSelected] = useState<{ membershipId: string; displayName: string } | null>(null);

  const params = new URLSearchParams({ page: String(page), pageSize: '10' });
  if (query.trim()) params.set('query', query.trim());
  if (status) params.set('status', status);
  const directory = useApi<TechnicianDirectoryPageView>(`${base}/technicians?${params.toString()}`);

  useEffect(() => { setPage(1); }, [query, status]);

  // ---- org unit dialog ----
  const [unitOpen, setUnitOpen] = useState(false);
  const [unitDraft, setUnitDraft] = useState({ name: '', kind: 'Team', description: '' });
  const [unitBusy, setUnitBusy] = useState(false);
  const [unitError, setUnitError] = useState<unknown>(null);

  async function createOrgUnit() {
    if (unitDraft.name.trim().length < 2) return;
    setUnitBusy(true); setUnitError(null);
    try {
      await api(`${base}/org-units`, {
        method: 'POST',
        body: JSON.stringify({
          name: unitDraft.name.trim(), kind: unitDraft.kind,
          description: unitDraft.description.trim() || null, parentId: null,
          managerMembershipId: null, sortOrder: 0, isActive: true,
        }),
      });
      setUnitOpen(false);
      setUnitDraft({ name: '', kind: 'Team', description: '' });
      onSharedChanged();
    } catch (e) { setUnitError(e); } finally { setUnitBusy(false); }
  }

  const data = directory.data;
  const pages = pageCount(data?.total ?? 0, data?.pageSize ?? 10);

  return (
    <div className="flex min-w-0 flex-col gap-4">
      <Section
        title={t.wf_tab_people}
        hint={t.wf_desc}
        action={canManage ? (
          <SecondaryButton type="button" onClick={() => { setUnitError(null); setUnitOpen(true); }}>
            <Plus size={14} aria-hidden="true" />{t.wf_people_newOrgUnit}
          </SecondaryButton>
        ) : undefined}
      >
        <div className="mb-3 flex min-w-0 flex-col gap-2 sm:flex-row sm:items-end">
          <form className="flex min-w-0 flex-1 flex-wrap items-end gap-2"
            onSubmit={(e) => { e.preventDefault(); setQuery(searchInput); }}>
            <div className="min-w-0 flex-1 basis-[12rem]">
              <Field label={t.wf_search}>
                <TextInput value={searchInput} placeholder={t.wf_people_searchPlaceholder} maxLength={120}
                  onChange={(e) => setSearchInput(e.target.value)} />
              </Field>
            </div>
            <SecondaryButton type="submit"><Search size={14} aria-hidden="true" />{t.wf_filter}</SecondaryButton>
          </form>
          <div className="min-w-0 sm:w-56">
            <Field label={t.wf_status}>
              <Select value={status} onChange={(e) => setStatus(e.target.value)}>
                <option value="">{t.wf_people_statusAll}</option>
                {STATUSES.map((s) => (
                  <option key={s} value={s}>{t[`wf_st_${s}` as keyof typeof t]}</option>
                ))}
              </Select>
            </Field>
          </div>
        </div>

        {directory.loading && !data ? <Skeleton lines={5} /> : null}
        {directory.error ? <ErrorBox error={directory.error} onRetry={directory.refresh} /> : null}
        {data && data.items.length === 0 ? <Empty>{t.wf_people_noMatch}</Empty> : null}

        {data && data.items.length > 0 ? (
          <div className="min-w-0 overflow-x-auto" role="group" tabIndex={0} aria-label={t.wf_tab_people}>
            <table className="w-full min-w-[56rem] text-start text-sm">
              <caption className="sr-only">{t.wf_tab_people}</caption>
              <thead>
                <tr className="border-b border-[var(--border)] text-xs st-mute">
                  <th scope="col" className="px-2 py-2 text-start font-semibold">{t.wf_people_person}</th>
                  <th scope="col" className="px-2 py-2 text-start font-semibold">{t.wf_people_jobTitle}</th>
                  <th scope="col" className="px-2 py-2 text-start font-semibold">{t.wf_status}</th>
                  <th scope="col" className="px-2 py-2 text-start font-semibold">{t.wf_people_workcell}</th>
                  <th scope="col" className="px-2 py-2 text-start font-semibold">{t.wf_people_verified}</th>
                  <th scope="col" className="px-2 py-2 text-start font-semibold">{t.wf_people_certs}</th>
                  <th scope="col" className="px-2 py-2 text-start font-semibold">{t.wf_people_availability}</th>
                  <th scope="col" className="px-2 py-2 text-start font-semibold">{t.wf_people_workload}</th>
                  <th scope="col" className="px-2 py-2 text-start font-semibold">{t.wf_actions}</th>
                </tr>
              </thead>
              <tbody>
                {data.items.map((item) => (
                  <tr key={item.membershipId} className="border-b border-[var(--border)] align-top">
                    <td className="px-2 py-2.5">
                      <div className="min-w-0">
                        <span className="break-words font-semibold" dir="auto">{item.displayName}</span>
                        <div className="text-xs st-mute" dir="auto">
                          {item.userName}
                          {item.professionalIdentifier ? ` · ${item.professionalIdentifier}` : ''}
                        </div>
                      </div>
                    </td>
                    <td className="px-2 py-2.5">
                      <span className="break-words" dir="auto">{item.jobTitle || '—'}</span>
                    </td>
                    <td className="px-2 py-2.5"><StatusPill code={item.operationalStatus} /></td>
                    <td className="px-2 py-2.5">
                      <span className="break-words" dir="auto">{item.primaryWorkcellName || '—'}</span>
                    </td>
                    <td className="px-2 py-2.5">
                      <div className="flex flex-wrap items-center gap-1">
                        <Pill tone="ok"><span className="tnum">{formatCount(item.verifiedSkillCount, lang)}</span></Pill>
                        {item.pendingVerificationCount > 0 ? (
                          <Pill tone="info"><span className="tnum">{formatCount(item.pendingVerificationCount, lang)}</span></Pill>
                        ) : null}
                      </div>
                    </td>
                    <td className="px-2 py-2.5">
                      <div className="flex flex-wrap items-center gap-1">
                        {item.expiredCertificationCount > 0 ? (
                          <Pill tone="err"><span className="tnum">{formatCount(item.expiredCertificationCount, lang)}</span></Pill>
                        ) : null}
                        {item.certificationWarningCount > 0 ? (
                          <Pill tone="warn"><span className="tnum">{formatCount(item.certificationWarningCount, lang)}</span></Pill>
                        ) : null}
                        {item.expiredCertificationCount === 0 && item.certificationWarningCount === 0 ? (
                          <span className="text-xs st-mute">—</span>
                        ) : null}
                      </div>
                    </td>
                    <td className="px-2 py-2.5">
                      {item.unavailableNow ? (
                        <Pill tone="warn">{t.wf_st_Unavailable}</Pill>
                      ) : (
                        <StatusPill code="Active" tone="ok" />
                      )}
                    </td>
                    <td className="px-2 py-2.5"><StatusPill code={item.workloadIndicator} /></td>
                    <td className="px-2 py-2.5">
                      <SecondaryButton type="button"
                        onClick={() => setSelected({ membershipId: item.membershipId, displayName: item.displayName })}>
                        {t.wf_people_open}
                      </SecondaryButton>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        ) : null}

        {data && data.total > 0 ? (
          <>
            <p className="mt-2 text-xs st-mute">{t.wf_people_total.replace('{count}', formatCount(data.total, lang))}</p>
            <PagerBar page={data.page} pages={pages}
              onPrev={() => setPage((p) => Math.max(1, p - 1))}
              onNext={() => setPage((p) => Math.min(pages, p + 1))} />
          </>
        ) : null}
      </Section>

      <Section title={t.wf_person_orgUnits} hint={t.wf_people_newOrgUnit}>
        {orgUnits.length === 0 ? (
          <p className="text-sm st-mute">{t.wf_unit_empty}</p>
        ) : (
          <div className="flex min-w-0 flex-wrap gap-2">
            {orgUnits.map((u) => (
              <span key={u.orgUnitId} className="inline-flex min-w-0 flex-wrap items-center gap-1.5 rounded-[var(--r-pill)] border border-[var(--border)] px-3 py-1.5 text-xs">
                <span className="break-words font-semibold" dir="auto">{u.name}</span>
                <Pill tone="mute">{unitKindLabel(dict, u.kind)}</Pill>
                <span className="tnum st-mute">{formatCount(u.memberCount, lang)}</span>
              </span>
            ))}
          </div>
        )}
      </Section>

      {unitOpen ? (
        <Dialog title={t.wf_unit_newTitle} onClose={() => setUnitOpen(false)}>
          <form className="flex min-w-0 flex-col gap-3" onSubmit={(e) => { e.preventDefault(); void createOrgUnit(); }}>
            <Field label={t.wf_unit_name}>
              <TextInput value={unitDraft.name} maxLength={150} required
                onChange={(e) => setUnitDraft({ ...unitDraft, name: e.target.value })} />
            </Field>
            <Field label={t.wf_unit_kind}>
              <Select value={unitDraft.kind} onChange={(e) => setUnitDraft({ ...unitDraft, kind: e.target.value })}>
                <option value="Department">{unitKindLabel(dict, 'Department')}</option>
                <option value="Team">{unitKindLabel(dict, 'Team')}</option>
              </Select>
            </Field>
            <Field label={t.wf_unit_description}>
              <TextArea value={unitDraft.description}
                onChange={(e) => setUnitDraft({ ...unitDraft, description: e.target.value })} />
            </Field>
            {unitError ? <WfError error={unitError} /> : null}
            <div className="flex flex-wrap justify-end gap-2">
              <SecondaryButton type="button" onClick={() => setUnitOpen(false)}>{t.wf_cancel}</SecondaryButton>
              <Button type="submit" disabled={unitBusy || unitDraft.name.trim().length < 2}>
                {unitBusy ? t.wf_saving : t.wf_create}
              </Button>
            </div>
          </form>
        </Dialog>
      ) : null}

      {selected ? (
        <TechnicianDetailDialog
          key={selected.membershipId}
          orgId={orgId}
          membershipId={selected.membershipId}
          memberName={selected.displayName}
          canManage={canManage}
          orgUnits={orgUnits}
          workcells={workcells}
          onChanged={() => { directory.refresh(); onSharedChanged(); }}
          onClose={() => { setSelected(null); directory.refresh(); onSharedChanged(); }}
        />
      ) : null}
    </div>
  );
}
