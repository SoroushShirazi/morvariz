// Organization structure: units/departments/teams + job positions + member
// assignments. Structure is descriptive; permissions remain role-only. Every
// call is organization-scoped and server-authoritative.

import { useEffect, useState, type FormEvent } from 'react';
import { useParams } from 'react-router';
import { api } from '../api/client';
import { useLang, tx } from '../i18n/lang';
import { Page, Section, Pill, Button, SecondaryButton, Dialog, Empty, ErrorBox, Skeleton, Field, TextInput, Select, useMutation } from '../components/ui';
import { useApi } from '../components/useApi';
import { usePermissions } from '../auth/usePermissions';

interface OrgUnit {
  orgUnitId: string;
  parentId: string | null;
  name: string;
  kind: string;
  description: string | null;
  managerMembershipId: string | null;
  managerName: string | null;
  sortOrder: number;
  isActive: boolean;
  memberCount: number;
  members: { membershipId: string; displayName: string; email: string | null; isLead: boolean; joinedAtUtc: string }[];
}

interface JobPosition {
  jobPositionId: string;
  title: string;
  code: string | null;
  description: string | null;
  isActive: boolean;
  assignedCount: number;
}

function kindLabel(kind: string, t: Record<string, string>): string {
  switch (kind) {
    case 'Unit': return t.ouKindUnit;
    case 'Team': return t.ouKindTeam;
    default: return t.ouKindDepartment;
  }
}

export function OrgStructurePage() {
  const { t } = useLang();
  const { orgId, unitId } = useParams<{ orgId: string; unitId?: string }>();
  const permissions = usePermissions(orgId);
  const canManage = permissions.ready && permissions.can('org.structure.manage');

  const units = useApi<OrgUnit[]>(orgId ? `/orgs/${orgId}/org-units` : null);
  const positions = useApi<JobPosition[]>(orgId ? `/orgs/${orgId}/job-positions` : null);

  const { run: runUnit, busy: busyUnit, error: unitError } = useMutation();
  const { run: runPosition, busy: busyPosition, error: positionError } = useMutation();

  const [openUnit, setOpenUnit] = useState(false);
  const [openPosition, setOpenPosition] = useState(false);
  const [unitName, setUnitName] = useState('');
  const [unitKind, setUnitKind] = useState('Department');
  const [positionTitle, setPositionTitle] = useState('');
  const [positionCode, setPositionCode] = useState('');

  const kinds = [
    { value: 'Unit', label: t.ouKindUnit },
    { value: 'Department', label: t.ouKindDepartment },
    { value: 'Team', label: t.ouKindTeam },
  ];

  async function createUnit(event: FormEvent) {
    event.preventDefault();
    const ok = await runUnit(async () => {
      await api(`/orgs/${orgId}/org-units`, {
        method: 'POST',
        body: JSON.stringify({
          name: unitName.trim(),
          kind: unitKind,
          description: null,
          sortOrder: 0,
          isActive: true,
        }),
      });
      setUnitName('');
      units.refresh();
    });
    if (ok) setOpenUnit(false);
  }

  async function createPosition(event: FormEvent) {
    event.preventDefault();
    const ok = await runPosition(async () => {
      await api(`/orgs/${orgId}/job-positions`, {
        method: 'POST',
        body: JSON.stringify({
          title: positionTitle.trim(),
          code: positionCode.trim() || null,
          description: null,
          isActive: true,
        }),
      });
      setPositionTitle('');
      setPositionCode('');
      positions.refresh();
    });
    if (ok) setOpenPosition(false);
  }

  const unitList = units.data ?? [];
  const positionList = positions.data ?? [];
  const activeUnits = unitList.filter((u) => !u.parentId);
  const unitChildren = (id: string) => unitList.filter((u) => u.parentId === id);
  // Deep link: /org/:orgId/org-structure/:unitId highlights that unit and
  // reveals its roster. Unknown ids fall through to the plain list (no fake
  // detail), and nested units resolve via a flattened lookup.
  const selectedUnit = unitId ? unitList.find((u) => u.orgUnitId === unitId) ?? null : null;

  // Bring a deep-linked unit into view once its row exists.
  useEffect(() => {
    if (!unitId || units.loading || !units.data) return;
    document.getElementById(`unit-${unitId}`)?.scrollIntoView({ block: 'nearest' });
  }, [unitId, units.loading, units.data]);

  function renderRoster(unit: OrgUnit) {
    return (
      <div className="mt-2 border-t border-[var(--border)] pt-2">
        <div className="text-xs font-semibold st-mute mb-1">{t.ouMembers}</div>
        {unit.members.length === 0 ? (
          <div className="text-xs st-faint">{tx(t.ouMemberCount, { count: 0 })}</div>
        ) : (
          <ul className="space-y-1">
            {unit.members.map((m) => (
              <li key={m.membershipId} className="flex items-center gap-2 text-sm">
                <span className="truncate flex-1">{m.displayName}</span>
                {m.isLead ? <Pill tone="info">{t.ouManager}</Pill> : null}
                {m.email ? <span className="text-xs st-faint truncate">{m.email}</span> : null}
              </li>
            ))}
          </ul>
        )}
      </div>
    );
  }

  if ((units.loading && !units.data) || (positions.loading && !positions.data)) return <Skeleton lines={6} />;
  if ((units.error && !units.data) || (positions.error && !positions.data)) {
    return <ErrorBox error={units.error ?? positions.error} onRetry={() => { units.refresh(); positions.refresh(); }} />;
  }

  return (
    <Page title={t.ouTitle} eyebrow={t.navGroupOrganization} description={t.ouUnitsHint}>
      {unitError ? <div className="mb-3"><ErrorBox error={unitError} onRetry={() => units.refresh()} /></div> : null}
      {unitId && !selectedUnit && !units.loading ? (
        <div className="mb-3"><Empty title={t.ouTitle}>{t.errNotFound}</Empty></div>
      ) : null}
      <Section title={t.ouUnits} hint={t.ouUnitsHint}>
        {activeUnits.length === 0 ? (
          <Empty>{t.ouNoUnits}</Empty>
        ) : (
          <div className="space-y-1">
            {activeUnits.map((unit) => (
              <div key={unit.orgUnitId} id={`unit-${unit.orgUnitId}`} className={`scroll-mt-4 border rounded-[var(--r-md)] bg-[var(--surface)] p-3 ${selectedUnit?.orgUnitId === unit.orgUnitId ? 'border-[var(--accent)]' : 'border-[var(--border)]'}`}>
                <div className="flex items-center gap-2 mb-1">
                  <Pill tone="mute">{kindLabel(unit.kind, t)}</Pill>
                  <span className="font-medium truncate flex-1">{unit.name}</span>
                  <span className="ms-auto tnum text-xs st-mute">{tx(t.ouMemberCount, { count: unit.memberCount })}</span>
                  {unit.isActive ? null : <Pill tone="mute">{t.ouInactive}</Pill>}
                </div>
                {unit.managerName ? <div className="text-xs st-mute">{t.ouManager}: {unit.managerName}</div> : null}
                {selectedUnit?.orgUnitId === unit.orgUnitId ? renderRoster(selectedUnit) : null}
                {unitChildren(unit.orgUnitId).length > 0 ? (
                  <div className="mt-2 ps-4 border-s border-[var(--border-strong)] space-y-1">
                    {unitChildren(unit.orgUnitId).map((child) => (
                      <div key={child.orgUnitId} id={`unit-${child.orgUnitId}`} className="scroll-mt-4">
                        <div className={`flex items-center gap-2 text-sm rounded px-1 ${selectedUnit?.orgUnitId === child.orgUnitId ? 'bg-[var(--surface-tint)] font-medium' : ''}`}>
                          <Pill tone="mute">{kindLabel(child.kind, t)}</Pill>
                          <span className="truncate flex-1">{child.name}</span>
                          <span className="ms-auto tnum text-[0.75rem] st-faint">{tx(t.ouMemberCount, { count: child.memberCount })}</span>
                        </div>
                        {selectedUnit?.orgUnitId === child.orgUnitId ? renderRoster(selectedUnit) : null}
                      </div>
                    ))}
                  </div>
                ) : null}
              </div>
            ))}
          </div>
        )}
        <div className="mt-4 flex items-center gap-2">
          {canManage ? <Button onClick={() => setOpenUnit(true)}>{t.ouAddUnit}</Button> : null}
        </div>
      </Section>

      {positionError ? <div className="mb-3"><ErrorBox error={positionError} onRetry={() => positions.refresh()} /></div> : null}
      <Section title={t.ouPositions} hint={t.ouPositionsHint}>
        {positionList.length === 0 ? (
          <Empty>{t.ouNoPositions}</Empty>
        ) : (
          <div className="border border-[var(--border)] rounded-[var(--r-md)] bg-[var(--surface)]">
            <div className="border-b border-[var(--border)] bg-[color-mix(in_srgb,var(--surface-tint)_84%,transparent)] px-3 py-2">
              <div className="flex gap-4 text-xs font-semibold">
                <span className="flex-1">{t.posTitle}</span>
                <span className="tnum text-end w-[8rem]">{t.posCode}</span>
                <span className="tnum text-end w-[6rem]">{t.wfeTask}</span>
                <span className="text-end w-[6rem]">{t.status}</span>
              </div>
            </div>
            <div className="divide-y divide-[var(--border)]">
              {positionList.map((p) => (
                <div key={p.jobPositionId} className="px-3 py-2.5 text-sm">
                  <div className="flex gap-4 items-center">
                    <span className="flex-1 truncate">{p.title}</span>
                    <span className="tnum text-end w-[8rem] text-[var(--ink-3)]" dir="ltr">{p.code ?? '—'}</span>
                    <span className="tnum text-end w-[6rem] text-[var(--ink-3)]">{p.assignedCount}</span>
                    <span className="text-end w-[6rem]">{p.isActive ? <span className="text-[var(--ok)]">{t.ouActive}</span> : <span className="text-[var(--err)]">{t.ouInactive}</span>}</span>
                  </div>
                </div>
              ))}
            </div>
          </div>
        )}
        <div className="mt-4 flex items-center gap-2">
          {canManage ? <Button onClick={() => setOpenPosition(true)}>{t.ouAddPosition}</Button> : null}
        </div>
      </Section>

      {openUnit && (
        <Dialog title={t.ouAddUnit} onClose={() => setOpenUnit(false)}>
          <form onSubmit={createUnit} className="space-y-3">
            <Field label={t.wfName}>
              <TextInput value={unitName} onChange={(e) => setUnitName(e.target.value)} required />
            </Field>
            <Field label={t.ouKind}>
              <Select value={unitKind} onChange={(e) => setUnitKind(e.target.value)}>
                {kinds.map((k) => (<option key={k.value} value={k.value}>{k.label}</option>))}
              </Select>
            </Field>
            <div className="mt-4 flex items-center justify-end gap-2">
              <SecondaryButton onClick={() => setOpenUnit(false)} type="button">{t.cancel}</SecondaryButton>
              <Button type="submit" disabled={busyUnit || !unitName.trim()}>{t.ouAddUnit}</Button>
            </div>
          </form>
        </Dialog>
      )}

      {openPosition && (
        <Dialog title={t.ouAddPosition} onClose={() => setOpenPosition(false)}>
          <form onSubmit={createPosition} className="space-y-3">
            <Field label={t.posTitle}>
              <TextInput value={positionTitle} onChange={(e) => setPositionTitle(e.target.value)} required />
            </Field>
            <Field label={t.posCode}>
              <TextInput value={positionCode} onChange={(e) => setPositionCode(e.target.value)} dir="ltr" className="tnum" />
            </Field>
            <div className="mt-4 flex items-center justify-end gap-2">
              <SecondaryButton onClick={() => setOpenPosition(false)} type="button">{t.cancel}</SecondaryButton>
              <Button type="submit" disabled={busyPosition || !positionTitle.trim()}>{t.ouAddPosition}</Button>
            </div>
          </form>
        </Dialog>
      )}
    </Page>
  );
}
