// Module 06: skill catalog, categories, proficiency frameworks, certification
// type lookup and operation qualification requirements.

import { type ReactNode, useMemo, useState } from 'react';
import { Plus, Save, Trash2 } from 'lucide-react';
import { api } from '../../api/client';
import {
  Button, Dialog, Empty, ErrorBox, Field, Pill, SecondaryButton, Section, Select,
  Skeleton, TextArea, TextInput,
} from '../ui';
import { useLang } from '../../i18n/lang';
import { formatCount } from '../../i18n/format';
import type {
  ApiState, CertificationTypeView, ProficiencyFrameworkView, ProficiencyLevelView,
  QualificationRequirementView, SkillCatalogItemView, SkillCategoryView, WorkforceWorkcellRefView,
} from './workforceTypes';
import { FieldError, InlineNotice, StatusPill, WfError } from './workforceBits';
import {
  buildRequirementPayload, buildSkillPayload, methodLabel, modeLabel, relationLabel,
  validateRequirementDraft, validateSkillDraft,
  type RequirementDraft, type SkillDraft,
} from './workforceUi';

const METHOD_OPTIONS = ['Observation', 'Practical', 'WrittenTest', 'Portfolio', 'Interview'];

interface Props {
  orgId: string;
  canManage: boolean;
  skills: ApiState<SkillCatalogItemView[]>;
  categories: ApiState<SkillCategoryView[]>;
  frameworks: ApiState<ProficiencyFrameworkView[]>;
  requirements: ApiState<QualificationRequirementView[]>;
  certTypes: CertificationTypeView[];
  workcells: WorkforceWorkcellRefView[];
  onRefresh: () => void;
}

export function WorkforceSkillsTab({
  orgId, canManage, skills, categories, frameworks, requirements, certTypes, workcells, onRefresh,
}: Props) {
  const { t, lang } = useLang();
  const base = `/orgs/${orgId}/workforce`;

  // ---- skill dialog ----
  const [skillOpen, setSkillOpen] = useState(false);
  const [skillEdit, setSkillEdit] = useState<SkillCatalogItemView | null>(null);
  const [skillDraft, setSkillDraft] = useState<SkillDraft>({
    name: '', code: '', categoryId: '', description: '', defaultAssessmentMethod: '', defaultValidityDays: '',
  });
  const [skillTouched, setSkillTouched] = useState(false);
  const [skillBusy, setSkillBusy] = useState(false);
  const [skillError, setSkillError] = useState<unknown>(null);

  // ---- status toggle dialog ----
  const [statusSkill, setStatusSkill] = useState<SkillCatalogItemView | null>(null);
  const [statusNote, setStatusNote] = useState('');
  const [statusBusy, setStatusBusy] = useState(false);
  const [statusError, setStatusError] = useState<unknown>(null);

  // ---- category dialog ----
  const [catOpen, setCatOpen] = useState(false);
  const [catEdit, setCatEdit] = useState<SkillCategoryView | null>(null);
  const [catDraft, setCatDraft] = useState({ code: '', name: '', description: '', sortOrder: '0', isActive: true });
  const [catBusy, setCatBusy] = useState(false);
  const [catError, setCatError] = useState<unknown>(null);

  // ---- framework dialog ----
  interface LevelDraft { code: string; name: string; description: string; ordinal: string; criteria: string }
  const [fwOpen, setFwOpen] = useState(false);
  const [fwEdit, setFwEdit] = useState<ProficiencyFrameworkView | null>(null);
  const [fwDraft, setFwDraft] = useState({ code: '', name: '', description: '', isDefault: false, isActive: true });
  const [fwLevels, setFwLevels] = useState<LevelDraft[]>([{ code: '', name: '', description: '', ordinal: '1', criteria: '' }]);
  const [fwTouched, setFwTouched] = useState(false);
  const [fwBusy, setFwBusy] = useState(false);
  const [fwError, setFwError] = useState<unknown>(null);

  // ---- requirement dialog ----
  const [reqOpen, setReqOpen] = useState(false);
  const [reqEdit, setReqEdit] = useState<QualificationRequirementView | null>(null);
  const [reqDraft, setReqDraft] = useState<RequirementDraft>({
    name: '', operationKey: '', operationName: '', workcellId: '', mode: 'All', minLevel: '',
    skillIds: [], requiredCertificationTypeId: '', requireCurrentCertification: false,
    requireWorkcenterAssignment: false, requireEquipmentAuthorization: false, notes: '',
  });
  const [reqSkillPick, setReqSkillPick] = useState('');
  const [reqTouched, setReqTouched] = useState(false);
  const [reqBusy, setReqBusy] = useState(false);
  const [reqError, setReqError] = useState<unknown>(null);

  const [notice, setNotice] = useState('');
  const skillList = skills.data ?? [];
  const catList = categories.data ?? [];
  const fwList = frameworks.data ?? [];
  const reqList = requirements.data ?? [];

  const skillNameById = useMemo(() => new Map(skillList.map((s) => [s.skillId, s.name])), [skillList]);
  const certNameById = useMemo(() => new Map(certTypes.map((c) => [c.certificationTypeId, c.name])), [certTypes]);

  function openSkillCreate() {
    setSkillEdit(null);
    setSkillDraft({ name: '', code: '', categoryId: '', description: '', defaultAssessmentMethod: '', defaultValidityDays: '' });
    setSkillTouched(false); setSkillError(null); setSkillOpen(true);
  }
  function openSkillEdit(skill: SkillCatalogItemView) {
    setSkillEdit(skill);
    setSkillDraft({
      name: skill.name, code: skill.code ?? '', categoryId: skill.categoryId ?? '',
      description: skill.description ?? '', defaultAssessmentMethod: skill.defaultAssessmentMethod ?? '',
      defaultValidityDays: skill.defaultValidityDays == null ? '' : String(skill.defaultValidityDays),
    });
    setSkillTouched(false); setSkillError(null); setSkillOpen(true);
  }
  async function saveSkill() {
    setSkillTouched(true);
    setSkillError(null);
    if (!validateSkillDraft(skillDraft)) return;
    setSkillBusy(true);
    try {
      const payload = buildSkillPayload(skillDraft, skillEdit);
      if (skillEdit) {
        await api(`${base}/skills/${skillEdit.skillId}`, { method: 'PUT', body: JSON.stringify(payload) });
      } else {
        const { expectedRowVersion: _rv, ...createPayload } = payload;
        await api(`${base}/skills`, { method: 'POST', body: JSON.stringify(createPayload) });
      }
      setSkillOpen(false);
      setNotice(t.wf_saved);
      onRefresh();
    } catch (e) { setSkillError(e); } finally { setSkillBusy(false); }
  }
  async function toggleSkillStatus() {
    if (!statusSkill) return;
    setStatusBusy(true); setStatusError(null);
    try {
      await api(`${base}/skills/${statusSkill.skillId}/status`, {
        method: 'PATCH',
        body: JSON.stringify({ isActive: !statusSkill.isActive, note: statusNote.trim() || null }),
      });
      setStatusSkill(null); setStatusNote('');
      setNotice(t.wf_saved);
      onRefresh();
    } catch (e) { setStatusError(e); } finally { setStatusBusy(false); }
  }

  function openCatCreate() {
    setCatEdit(null);
    setCatDraft({ code: '', name: '', description: '', sortOrder: '0', isActive: true });
    setCatError(null); setCatOpen(true);
  }
  function openCatEdit(cat: SkillCategoryView) {
    setCatEdit(cat);
    setCatDraft({
      code: cat.code, name: cat.name, description: cat.description ?? '',
      sortOrder: String(cat.sortOrder), isActive: cat.isActive,
    });
    setCatError(null); setCatOpen(true);
  }
  async function saveCategory() {
    if (catDraft.code.trim().length < 1 || catDraft.name.trim().length < 2) return;
    setCatBusy(true); setCatError(null);
    try {
      const payload = {
        code: catDraft.code.trim(), name: catDraft.name.trim(),
        description: catDraft.description.trim() || null,
        sortOrder: Number.isFinite(Number(catDraft.sortOrder)) ? Number(catDraft.sortOrder) : 0,
        isActive: catDraft.isActive,
      };
      if (catEdit) {
        await api(`${base}/skills/categories/${catEdit.categoryId}`, { method: 'PUT', body: JSON.stringify(payload) });
      } else {
        await api(`${base}/skills/categories`, { method: 'POST', body: JSON.stringify(payload) });
      }
      setCatOpen(false); setNotice(t.wf_saved); onRefresh();
    } catch (e) { setCatError(e); } finally { setCatBusy(false); }
  }

  function openFwCreate() {
    setFwEdit(null);
    setFwDraft({ code: '', name: '', description: '', isDefault: false, isActive: true });
    setFwLevels([{ code: '', name: '', description: '', ordinal: '1', criteria: '' }]);
    setFwTouched(false); setFwError(null); setFwOpen(true);
  }
  function openFwEdit(fw: ProficiencyFrameworkView) {
    setFwEdit(fw);
    setFwDraft({ code: fw.code, name: fw.name, description: fw.description ?? '', isDefault: fw.isDefault, isActive: fw.isActive });
    setFwLevels(fw.levels.map((l: ProficiencyLevelView) => ({
      code: l.code, name: l.name, description: l.description ?? '', ordinal: String(l.ordinal), criteria: l.assessmentCriteria ?? '',
    })));
    setFwTouched(false); setFwError(null); setFwOpen(true);
  }
  const fwValid = fwDraft.code.trim().length > 0 && fwDraft.name.trim().length >= 2
    && fwLevels.length > 0
    && fwLevels.every((l) => l.code.trim().length > 0 && l.name.trim().length > 0
      && Number.isInteger(Number(l.ordinal)) && Number(l.ordinal) >= 1);
  async function saveFramework() {
    setFwTouched(true); setFwError(null);
    if (!fwValid) return;
    setFwBusy(true);
    try {
      const payload = {
        code: fwDraft.code.trim(), name: fwDraft.name.trim(),
        description: fwDraft.description.trim() || null,
        isDefault: fwDraft.isDefault, isActive: fwDraft.isActive,
        levels: fwLevels.map((l) => ({
          code: l.code.trim(), name: l.name.trim(), description: l.description.trim() || null,
          ordinal: Number(l.ordinal), assessmentCriteria: l.criteria.trim() || null, isActive: true,
        })),
        expectedRowVersion: fwEdit?.rowVersion ?? null,
      };
      if (fwEdit) {
        await api(`${base}/proficiency-frameworks/${fwEdit.frameworkId}`, { method: 'PUT', body: JSON.stringify(payload) });
      } else {
        const { expectedRowVersion: _rv, ...createPayload } = payload;
        await api(`${base}/proficiency-frameworks`, { method: 'POST', body: JSON.stringify(createPayload) });
      }
      setFwOpen(false); setNotice(t.wf_saved); onRefresh();
    } catch (e) { setFwError(e); } finally { setFwBusy(false); }
  }

  function openReqCreate() {
    setReqEdit(null);
    setReqDraft({
      name: '', operationKey: '', operationName: '', workcellId: '', mode: 'All', minLevel: '',
      skillIds: [], requiredCertificationTypeId: '', requireCurrentCertification: false,
      requireWorkcenterAssignment: false, requireEquipmentAuthorization: false, notes: '',
    });
    setReqSkillPick(''); setReqTouched(false); setReqError(null); setReqOpen(true);
  }
  function openReqEdit(req: QualificationRequirementView) {
    setReqEdit(req);
    setReqDraft({
      name: req.name, operationKey: req.operationKey ?? '', operationName: req.operationName ?? '',
      workcellId: req.workcellId ?? '', mode: req.mode === 'Any' ? 'Any' : 'All',
      minLevel: req.minLevelOrdinal == null ? '' : String(req.minLevelOrdinal),
      skillIds: req.skills.map((s) => s.skillId),
      requiredCertificationTypeId: req.requiredCertificationTypeId ?? '',
      requireCurrentCertification: req.requireCurrentCertification,
      requireWorkcenterAssignment: req.requireWorkcenterAssignment,
      requireEquipmentAuthorization: req.requireEquipmentAuthorization,
      notes: req.notes ?? '',
    });
    setReqSkillPick(''); setReqTouched(false); setReqError(null); setReqOpen(true);
  }
  async function saveRequirement() {
    setReqTouched(true); setReqError(null);
    if (!validateRequirementDraft(reqDraft)) return;
    setReqBusy(true);
    try {
      const payload = buildRequirementPayload(reqDraft, reqEdit?.rowVersion ?? null, reqEdit);
      if (reqEdit) {
        await api(`${base}/requirements/${reqEdit.requirementId}`, { method: 'PUT', body: JSON.stringify(payload) });
      } else {
        await api(`${base}/requirements`, { method: 'POST', body: JSON.stringify(payload) });
      }
      setReqOpen(false); setNotice(t.wf_saved); onRefresh();
    } catch (e) { setReqError(e); } finally { setReqBusy(false); }
  }

  function renderState(state: ApiState<unknown>, children: ReactNode) {
    if (state.loading && !state.data) return <Skeleton lines={4} />;
    if (state.error) return <ErrorBox error={state.error} onRetry={state.refresh} />;
    return children;
  }

  return (
    <div className="flex min-w-0 flex-col gap-4">
      <InlineNotice>{notice}</InlineNotice>

      <Section
        title={t.wf_skills_title}
        hint={t.wf_skills_hint}
        action={canManage ? (
          <Button type="button" onClick={openSkillCreate}><Plus size={14} aria-hidden="true" />{t.wf_skills_new}</Button>
        ) : undefined}
      >
        {renderState(skills, skillList.length === 0 ? <Empty>{t.wf_skills_empty}</Empty> : (
          <ul className="flex min-w-0 flex-col gap-2">
            {skillList.map((skill) => (
              <li key={skill.skillId} className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
                <div className="flex min-w-0 flex-wrap items-start justify-between gap-2">
                  <div className="min-w-0 flex-1 basis-[min(100%,14rem)]">
                    <div className="flex min-w-0 flex-wrap items-center gap-1.5">
                      <span className="break-words text-sm font-bold" dir="auto">{skill.name}</span>
                      {skill.code ? <Pill tone="mute">{skill.code}</Pill> : null}
                      {skill.isActive ? <StatusPill code="Active" tone="ok" /> : <Pill tone="mute">{t.wf_skills_inactive}</Pill>}
                      <Pill tone="info">{t.wf_skills_version.replace('{number}', String(skill.currentVersionNumber))}</Pill>
                      {skill.categoryName ? <span className="text-xs st-mute" dir="auto">{skill.categoryName}</span> : null}
                    </div>
                    {skill.description ? <p className="mt-1 break-words text-xs st-mute" dir="auto">{skill.description}</p> : null}
                    <div className="mt-1 flex min-w-0 flex-wrap gap-x-3 gap-y-1 text-xs st-mute">
                      {skill.defaultAssessmentMethod ? (
                        <span>{t.wf_skills_method}: {methodLabel(t as unknown as Record<string, unknown>, skill.defaultAssessmentMethod)}</span>
                      ) : null}
                      {skill.defaultValidityDays != null ? (
                        <span>{t.wf_skills_validityDays}: {formatCount(skill.defaultValidityDays, lang)}</span>
                      ) : null}
                      {skill.requiredCertificationName ? (
                        <span>{t.wf_skills_requiredCert}: {skill.requiredCertificationName}</span>
                      ) : null}
                    </div>
                    {skill.relations.length > 0 ? (
                      <div className="mt-1.5 flex min-w-0 flex-wrap items-center gap-1.5">
                        <span className="text-[0.68rem] font-bold st-mute">{t.wf_skills_relations}:</span>
                        {skill.relations.map((r) => (
                          <Pill key={r.relationId} tone="mute">
                            {relationLabel(t as unknown as Record<string, unknown>, r.relationKind)} · {r.relatedSkillName}
                          </Pill>
                        ))}
                      </div>
                    ) : null}
                  </div>
                  {canManage ? (
                    <div className="flex flex-wrap items-center gap-2">
                      <SecondaryButton type="button" onClick={() => openSkillEdit(skill)}>{t.wf_edit}</SecondaryButton>
                      <SecondaryButton type="button" onClick={() => { setStatusSkill(skill); setStatusNote(''); setStatusError(null); }}>
                        {skill.isActive ? t.wf_skills_deactivate : t.wf_skills_activate}
                      </SecondaryButton>
                    </div>
                  ) : null}
                </div>
              </li>
            ))}
          </ul>
        ))}
      </Section>

      <div className="grid min-w-0 gap-4 lg:grid-cols-2">
        <Section
          title={t.wf_cat_title}
          hint={t.wf_cat_hint}
          action={canManage ? (
            <SecondaryButton type="button" onClick={openCatCreate}><Plus size={14} aria-hidden="true" />{t.wf_cat_new}</SecondaryButton>
          ) : undefined}
        >
          {renderState(categories, catList.length === 0 ? <Empty>{t.wf_cat_empty}</Empty> : (
            <ul className="flex min-w-0 flex-col gap-2">
              {catList.map((cat) => (
                <li key={cat.categoryId} className="flex min-w-0 flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] px-2.5 py-2">
                  <div className="min-w-0">
                    <div className="flex min-w-0 flex-wrap items-center gap-1.5">
                      <span className="break-words text-sm font-semibold" dir="auto">{cat.name}</span>
                      <Pill tone="mute">{cat.code}</Pill>
                      <Pill tone={cat.isActive ? 'ok' : 'mute'}>{cat.isActive ? t.wf_cat_active : t.wf_skills_inactive}</Pill>
                    </div>
                    <p className="mt-0.5 text-xs st-mute tnum">{t.wf_cat_count.replace('{count}', String(cat.skillCount))}</p>
                  </div>
                  {canManage ? (
                    <SecondaryButton type="button" onClick={() => openCatEdit(cat)}>{t.wf_edit}</SecondaryButton>
                  ) : null}
                </li>
              ))}
            </ul>
          ))}
        </Section>

        <Section
          title={t.wf_fw_title}
          hint={t.wf_fw_hint}
          action={canManage ? (
            <SecondaryButton type="button" onClick={openFwCreate}><Plus size={14} aria-hidden="true" />{t.wf_fw_new}</SecondaryButton>
          ) : undefined}
        >
          {renderState(frameworks, fwList.length === 0 ? <Empty>{t.wf_fw_empty}</Empty> : (
            <ul className="flex min-w-0 flex-col gap-2">
              {fwList.map((fw) => (
                <li key={fw.frameworkId} className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] p-2.5">
                  <div className="flex min-w-0 flex-wrap items-center justify-between gap-2">
                    <div className="flex min-w-0 flex-wrap items-center gap-1.5">
                      <span className="break-words text-sm font-semibold" dir="auto">{fw.name}</span>
                      <Pill tone="mute">{fw.code}</Pill>
                      {fw.isDefault ? <Pill tone="info">{t.wf_fw_default}</Pill> : null}
                    </div>
                    {canManage ? (
                      <SecondaryButton type="button" onClick={() => openFwEdit(fw)}>{t.wf_edit}</SecondaryButton>
                    ) : null}
                  </div>
                  {fw.description ? <p className="mt-1 break-words text-xs st-mute" dir="auto">{fw.description}</p> : null}
                  <p className="mt-1 text-xs st-mute">{t.wf_fw_levels.replace('{count}', String(fw.levels.length))}</p>
                  <div className="mt-1 flex min-w-0 flex-wrap gap-1.5">
                    {fw.levels.map((l) => (
                      <Pill key={l.levelId} tone="mute">{`${l.ordinal}. ${l.name}`}</Pill>
                    ))}
                  </div>
                </li>
              ))}
            </ul>
          ))}
        </Section>
      </div>

      <Section
        title={t.wf_req_title}
        hint={t.wf_req_hint}
        action={canManage ? (
          <Button type="button" onClick={openReqCreate}><Plus size={14} aria-hidden="true" />{t.wf_req_new}</Button>
        ) : undefined}
      >
        {renderState(requirements, reqList.length === 0 ? <Empty>{t.wf_req_empty}</Empty> : (
          <ul className="flex min-w-0 flex-col gap-2">
            {reqList.map((req) => (
              <li key={req.requirementId} className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
                <div className="flex min-w-0 flex-wrap items-start justify-between gap-2">
                  <div className="min-w-0 flex-1 basis-[min(100%,14rem)]">
                    <div className="flex min-w-0 flex-wrap items-center gap-1.5">
                      <span className="break-words text-sm font-bold" dir="auto">{req.name}</span>
                      <Pill tone="info">{modeLabel(t as unknown as Record<string, unknown>, req.mode)}</Pill>
                      {req.isActive ? <StatusPill code="Active" tone="ok" /> : <Pill tone="mute">{t.wf_skills_inactive}</Pill>}
                      {req.minLevelOrdinal != null ? (
                        <Pill tone="mute">{t.wf_level.replace('{number}', String(req.minLevelOrdinal))}</Pill>
                      ) : null}
                    </div>
                    <div className="mt-1 flex min-w-0 flex-wrap gap-x-3 gap-y-1 text-xs st-mute">
                      {req.operationName || req.operationKey ? (
                        <span className="break-words" dir="auto">{req.operationName || req.operationKey}</span>
                      ) : null}
                      {req.workcellName ? <span className="break-words" dir="auto">{req.workcellName}</span> : null}
                      {req.requiredCertificationTypeName ? (
                        <span className="break-words" dir="auto">{t.wf_req_certType}: {req.requiredCertificationTypeName}</span>
                      ) : null}
                    </div>
                    <div className="mt-1.5 flex min-w-0 flex-wrap gap-1.5">
                      {req.skills.map((s) => (
                        <Pill key={s.skillId} tone="mute">{`${s.skillName} · ${t.wf_level.replace('{number}', String(s.minLevelOrdinal))}`}</Pill>
                      ))}
                    </div>
                    <div className="mt-1.5 flex min-w-0 flex-wrap gap-1.5">
                      {req.requireCurrentCertification ? <Pill tone="warn">{t.wf_req_requireCert}</Pill> : null}
                      {req.requireEquipmentAuthorization ? <Pill tone="warn">{t.wf_req_requireEquipment}</Pill> : null}
                      {req.requireWorkcenterAssignment ? <Pill tone="warn">{t.wf_req_requireWorkcenter}</Pill> : null}
                    </div>
                    {req.notes ? <p className="mt-1 break-words text-xs st-mute" dir="auto">{req.notes}</p> : null}
                  </div>
                  {canManage ? (
                    <SecondaryButton type="button" onClick={() => openReqEdit(req)}>{t.wf_edit}</SecondaryButton>
                  ) : null}
                </div>
              </li>
            ))}
          </ul>
        ))}
      </Section>

      {skillOpen ? (
        <Dialog title={skillEdit ? t.wf_edit : t.wf_skills_new} onClose={() => setSkillOpen(false)} wide>
          <form className="flex min-w-0 flex-col gap-3" onSubmit={(e) => { e.preventDefault(); void saveSkill(); }}>
            <Field label={t.wf_name}>
              <TextInput value={skillDraft.name} maxLength={100} required
                onChange={(e) => setSkillDraft({ ...skillDraft, name: e.target.value })} />
            </Field>
            <Field label={t.wf_code}>
              <TextInput value={skillDraft.code} maxLength={64}
                onChange={(e) => setSkillDraft({ ...skillDraft, code: e.target.value })} />
            </Field>
            <Field label={t.wf_skills_category}>
              <Select value={skillDraft.categoryId} onChange={(e) => setSkillDraft({ ...skillDraft, categoryId: e.target.value })}>
                <option value="">{t.wf_none}</option>
                {catList.filter((c) => c.isActive || c.categoryId === skillDraft.categoryId).map((c) => (
                  <option key={c.categoryId} value={c.categoryId}>{c.name}</option>
                ))}
              </Select>
            </Field>
            <Field label={t.wf_description}>
              <TextArea value={skillDraft.description} onChange={(e) => setSkillDraft({ ...skillDraft, description: e.target.value })} />
            </Field>
            <div className="grid min-w-0 grid-cols-1 gap-3 sm:grid-cols-2">
              <Field label={t.wf_skills_method}>
                <Select value={skillDraft.defaultAssessmentMethod}
                  onChange={(e) => setSkillDraft({ ...skillDraft, defaultAssessmentMethod: e.target.value })}>
                  <option value="">{t.wf_none}</option>
                  {METHOD_OPTIONS.map((m) => (
                    <option key={m} value={m}>{methodLabel(t as unknown as Record<string, unknown>, m)}</option>
                  ))}
                </Select>
              </Field>
              <Field label={t.wf_skills_validityDays}>
                <TextInput type="number" min={1} max={3650} inputMode="numeric" value={skillDraft.defaultValidityDays}
                  onChange={(e) => setSkillDraft({ ...skillDraft, defaultValidityDays: e.target.value })} />
              </Field>
            </div>
            {skillEdit ? (
              <p className="text-xs st-mute">
                {t.wf_skills_requiredCert}: {skillEdit.requiredCertificationName || certNameById.get(skillEdit.requiredCertificationTypeId ?? '') || t.wf_none}
              </p>
            ) : null}
            {skillTouched && !validateSkillDraft(skillDraft) ? <FieldError>{t.wf_invalidForm}</FieldError> : null}
            {skillError ? <WfError error={skillError} /> : null}
            <div className="flex flex-wrap justify-end gap-2">
              <SecondaryButton type="button" onClick={() => setSkillOpen(false)}>{t.wf_cancel}</SecondaryButton>
              <Button type="submit" disabled={skillBusy}><Save size={14} aria-hidden="true" />{skillBusy ? t.wf_saving : t.wf_save}</Button>
            </div>
          </form>
        </Dialog>
      ) : null}

      {statusSkill ? (
        <Dialog title={`${statusSkill.name} — ${statusSkill.isActive ? t.wf_skills_deactivate : t.wf_skills_activate}`} onClose={() => setStatusSkill(null)}>
          <div className="flex min-w-0 flex-col gap-3">
            <Field label={t.wf_skills_statusNote}>
              <TextArea value={statusNote} onChange={(e) => setStatusNote(e.target.value)} />
            </Field>
            {statusError ? <WfError error={statusError} /> : null}
            <div className="flex flex-wrap justify-end gap-2">
              <SecondaryButton type="button" onClick={() => setStatusSkill(null)}>{t.wf_cancel}</SecondaryButton>
              <Button type="button" disabled={statusBusy} onClick={() => void toggleSkillStatus()}>
                {statusBusy ? t.wf_saving : t.wf_apply}
              </Button>
            </div>
          </div>
        </Dialog>
      ) : null}

      {catOpen ? (
        <Dialog title={catEdit ? t.wf_edit : t.wf_cat_new} onClose={() => setCatOpen(false)}>
          <form className="flex min-w-0 flex-col gap-3" onSubmit={(e) => { e.preventDefault(); void saveCategory(); }}>
            <Field label={t.wf_name}>
              <TextInput value={catDraft.name} maxLength={100} required onChange={(e) => setCatDraft({ ...catDraft, name: e.target.value })} />
            </Field>
            <Field label={t.wf_code}>
              <TextInput value={catDraft.code} maxLength={64} required onChange={(e) => setCatDraft({ ...catDraft, code: e.target.value })} />
            </Field>
            <Field label={t.wf_description}>
              <TextArea value={catDraft.description} onChange={(e) => setCatDraft({ ...catDraft, description: e.target.value })} />
            </Field>
            <div className="grid min-w-0 grid-cols-1 gap-3 sm:grid-cols-2">
              <Field label={t.wf_cat_sortOrder}>
                <TextInput type="number" inputMode="numeric" value={catDraft.sortOrder}
                  onChange={(e) => setCatDraft({ ...catDraft, sortOrder: e.target.value })} />
              </Field>
              <label className="inline-flex min-h-[44px] items-center gap-2 self-end text-sm">
                <input type="checkbox" className="h-4 w-4" checked={catDraft.isActive}
                  onChange={(e) => setCatDraft({ ...catDraft, isActive: e.target.checked })} />
                {t.wf_cat_active}
              </label>
            </div>
            {catError ? <WfError error={catError} /> : null}
            <div className="flex flex-wrap justify-end gap-2">
              <SecondaryButton type="button" onClick={() => setCatOpen(false)}>{t.wf_cancel}</SecondaryButton>
              <Button type="submit" disabled={catBusy}>{catBusy ? t.wf_saving : t.wf_save}</Button>
            </div>
          </form>
        </Dialog>
      ) : null}

      {fwOpen ? (
        <Dialog title={fwEdit ? t.wf_edit : t.wf_fw_new} onClose={() => setFwOpen(false)} wide>
          <form className="flex min-w-0 flex-col gap-3" onSubmit={(e) => { e.preventDefault(); void saveFramework(); }}>
            <div className="grid min-w-0 grid-cols-1 gap-3 sm:grid-cols-2">
              <Field label={t.wf_name}>
                <TextInput value={fwDraft.name} maxLength={150} required onChange={(e) => setFwDraft({ ...fwDraft, name: e.target.value })} />
              </Field>
              <Field label={t.wf_code}>
                <TextInput value={fwDraft.code} maxLength={60} required onChange={(e) => setFwDraft({ ...fwDraft, code: e.target.value })} />
              </Field>
            </div>
            <Field label={t.wf_description}>
              <TextArea value={fwDraft.description} onChange={(e) => setFwDraft({ ...fwDraft, description: e.target.value })} />
            </Field>
            <div className="flex flex-wrap gap-4">
              <label className="inline-flex min-h-[44px] items-center gap-2 text-sm">
                <input type="checkbox" className="h-4 w-4" checked={fwDraft.isDefault}
                  onChange={(e) => setFwDraft({ ...fwDraft, isDefault: e.target.checked })} />
                {t.wf_fw_default}
              </label>
              <label className="inline-flex min-h-[44px] items-center gap-2 text-sm">
                <input type="checkbox" className="h-4 w-4" checked={fwDraft.isActive}
                  onChange={(e) => setFwDraft({ ...fwDraft, isActive: e.target.checked })} />
                {t.wf_cat_active}
              </label>
            </div>
            <div className="min-w-0">
              <div className="mb-1.5 flex flex-wrap items-center justify-between gap-2">
                <span className="text-[0.8125rem] font-semibold">{t.wf_fw_title}</span>
                <SecondaryButton type="button" onClick={() => setFwLevels([...fwLevels, {
                  code: '', name: '', description: '', ordinal: String(fwLevels.length + 1), criteria: '',
                }])}>
                  <Plus size={14} aria-hidden="true" />{t.wf_fw_addLevel}
                </SecondaryButton>
              </div>
              <ul className="flex min-w-0 flex-col gap-2">
                {fwLevels.map((level, index) => (
                  <li key={index} className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] p-2.5">
                    <div className="grid min-w-0 grid-cols-1 gap-2 sm:grid-cols-12">
                      <div className="sm:col-span-2">
                        <Field label={t.wf_fw_levelOrdinal}>
                          <TextInput type="number" min={1} value={level.ordinal}
                            onChange={(e) => setFwLevels(fwLevels.map((l, i) => i === index ? { ...l, ordinal: e.target.value } : l))} />
                        </Field>
                      </div>
                      <div className="sm:col-span-3">
                        <Field label={t.wf_fw_levelCode}>
                          <TextInput value={level.code} maxLength={40}
                            onChange={(e) => setFwLevels(fwLevels.map((l, i) => i === index ? { ...l, code: e.target.value } : l))} />
                        </Field>
                      </div>
                      <div className="sm:col-span-5">
                        <Field label={t.wf_fw_levelName}>
                          <TextInput value={level.name} maxLength={100}
                            onChange={(e) => setFwLevels(fwLevels.map((l, i) => i === index ? { ...l, name: e.target.value } : l))} />
                        </Field>
                      </div>
                      <div className="flex items-end sm:col-span-2">
                        <SecondaryButton type="button" disabled={fwLevels.length <= 1}
                          onClick={() => setFwLevels(fwLevels.filter((_, i) => i !== index))}>
                          <Trash2 size={14} aria-hidden="true" />{t.wf_fw_removeLevel}
                        </SecondaryButton>
                      </div>
                      <div className="sm:col-span-12">
                        <Field label={t.wf_fw_levelCriteria}>
                          <TextInput value={level.criteria} maxLength={500}
                            onChange={(e) => setFwLevels(fwLevels.map((l, i) => i === index ? { ...l, criteria: e.target.value } : l))} />
                        </Field>
                      </div>
                    </div>
                  </li>
                ))}
              </ul>
            </div>
            {fwTouched && !fwValid ? <FieldError>{t.wf_invalidForm}</FieldError> : null}
            {fwError ? <WfError error={fwError} /> : null}
            <div className="flex flex-wrap justify-end gap-2">
              <SecondaryButton type="button" onClick={() => setFwOpen(false)}>{t.wf_cancel}</SecondaryButton>
              <Button type="submit" disabled={fwBusy}>{fwBusy ? t.wf_saving : t.wf_save}</Button>
            </div>
          </form>
        </Dialog>
      ) : null}

      {reqOpen ? (
        <Dialog title={reqEdit ? t.wf_edit : t.wf_req_new} onClose={() => setReqOpen(false)} wide>
          <form className="flex min-w-0 flex-col gap-3" onSubmit={(e) => { e.preventDefault(); void saveRequirement(); }}>
            <Field label={t.wf_name}>
              <TextInput value={reqDraft.name} maxLength={150} required
                onChange={(e) => setReqDraft({ ...reqDraft, name: e.target.value })} />
            </Field>
            <div className="grid min-w-0 grid-cols-1 gap-3 sm:grid-cols-2">
              <Field label={t.wf_req_operationKey}>
                <TextInput value={reqDraft.operationKey} maxLength={64}
                  onChange={(e) => setReqDraft({ ...reqDraft, operationKey: e.target.value })} />
              </Field>
              <Field label={t.wf_req_operationName}>
                <TextInput value={reqDraft.operationName} maxLength={150}
                  onChange={(e) => setReqDraft({ ...reqDraft, operationName: e.target.value })} />
              </Field>
              <Field label={t.wf_req_workcell}>
                <Select value={reqDraft.workcellId} onChange={(e) => setReqDraft({ ...reqDraft, workcellId: e.target.value })}>
                  <option value="">{t.wf_none}</option>
                  {workcells.map((w) => <option key={w.workcellId} value={w.workcellId}>{w.name}</option>)}
                </Select>
              </Field>
              <Field label={t.wf_req_mode}>
                <Select value={reqDraft.mode} onChange={(e) => setReqDraft({ ...reqDraft, mode: e.target.value === 'Any' ? 'Any' : 'All' })}>
                  <option value="All">{modeLabel(t as unknown as Record<string, unknown>, 'All')}</option>
                  <option value="Any">{modeLabel(t as unknown as Record<string, unknown>, 'Any')}</option>
                </Select>
              </Field>
              <Field label={t.wf_req_minLevel}>
                <TextInput type="number" min={1} max={20} inputMode="numeric" value={reqDraft.minLevel}
                  onChange={(e) => setReqDraft({ ...reqDraft, minLevel: e.target.value })} />
              </Field>
              <Field label={t.wf_req_certType}>
                <Select value={reqDraft.requiredCertificationTypeId}
                  onChange={(e) => setReqDraft({ ...reqDraft, requiredCertificationTypeId: e.target.value })}>
                  <option value="">{t.wf_none}</option>
                  {certTypes.map((c) => <option key={c.certificationTypeId} value={c.certificationTypeId}>{c.name}</option>)}
                </Select>
              </Field>
            </div>
            <div className="min-w-0">
              <div className="mb-1.5 text-[0.8125rem] font-semibold">{t.wf_req_skills}</div>
              <div className="flex min-w-0 flex-wrap items-end gap-2">
                <div className="min-w-0 flex-1 basis-[12rem]">
                  <Field label={t.wf_req_skillPick}>
                    <Select value={reqSkillPick} onChange={(e) => setReqSkillPick(e.target.value)}>
                      <option value="">{t.wf_choose}</option>
                      {skillList.filter((s) => !reqDraft.skillIds.includes(s.skillId)).map((s) => (
                        <option key={s.skillId} value={s.skillId}>{s.name}</option>
                      ))}
                    </Select>
                  </Field>
                </div>
                <SecondaryButton type="button" disabled={!reqSkillPick}
                  onClick={() => { if (reqSkillPick) { setReqDraft({ ...reqDraft, skillIds: [...reqDraft.skillIds, reqSkillPick] }); setReqSkillPick(''); } }}>
                  <Plus size={14} aria-hidden="true" />{t.wf_req_skillAdd}
                </SecondaryButton>
              </div>
              {reqDraft.skillIds.length === 0 ? (
                <p className="mt-1.5 text-xs st-mute">{t.wf_req_noSkills}</p>
              ) : (
                <div className="mt-1.5 flex min-w-0 flex-wrap gap-1.5">
                  {reqDraft.skillIds.map((id) => (
                    <button key={id} type="button" onClick={() => setReqDraft({ ...reqDraft, skillIds: reqDraft.skillIds.filter((x) => x !== id) })}
                      className="inline-flex min-h-[44px] items-center gap-1 rounded-[var(--r-pill)] border border-[var(--border)] px-3 text-xs font-semibold focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]">
                      {skillNameById.get(id) ?? id} · {t.wf_person_remove}
                    </button>
                  ))}
                </div>
              )}
            </div>
            <div className="flex flex-wrap gap-x-4 gap-y-1">
              <label className="inline-flex min-h-[44px] items-center gap-2 text-sm">
                <input type="checkbox" className="h-4 w-4" checked={reqDraft.requireCurrentCertification}
                  onChange={(e) => setReqDraft({ ...reqDraft, requireCurrentCertification: e.target.checked })} />
                {t.wf_req_requireCert}
              </label>
              <label className="inline-flex min-h-[44px] items-center gap-2 text-sm">
                <input type="checkbox" className="h-4 w-4" checked={reqDraft.requireEquipmentAuthorization}
                  onChange={(e) => setReqDraft({ ...reqDraft, requireEquipmentAuthorization: e.target.checked })} />
                {t.wf_req_requireEquipment}
              </label>
              <label className="inline-flex min-h-[44px] items-center gap-2 text-sm">
                <input type="checkbox" className="h-4 w-4" checked={reqDraft.requireWorkcenterAssignment}
                  onChange={(e) => setReqDraft({ ...reqDraft, requireWorkcenterAssignment: e.target.checked })} />
                {t.wf_req_requireWorkcenter}
              </label>
            </div>
            <Field label={t.wf_notes}>
              <TextArea value={reqDraft.notes} onChange={(e) => setReqDraft({ ...reqDraft, notes: e.target.value })} />
            </Field>
            {reqTouched && !validateRequirementDraft(reqDraft) ? <FieldError>{t.wf_invalidForm}</FieldError> : null}
            {reqError ? <WfError error={reqError} /> : null}
            <div className="flex flex-wrap justify-end gap-2">
              <SecondaryButton type="button" onClick={() => setReqOpen(false)}>{t.wf_cancel}</SecondaryButton>
              <Button type="submit" disabled={reqBusy}>{reqBusy ? t.wf_saving : t.wf_save}</Button>
            </div>
          </form>
        </Dialog>
      ) : null}
    </div>
  );
}
