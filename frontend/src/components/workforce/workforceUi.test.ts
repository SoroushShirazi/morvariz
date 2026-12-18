import { describe, expect, it } from 'vitest';
import { strings } from '../../i18n/strings';
import {
  availabilityKindLabel, availabilityVisibilityLabel, buildAvailabilityPayload, buildRequirementPayload,
  buildSkillPayload, coverageGapTone, dateOnlyOrNull, dayLabel, docKindLabel, formatMinutesShort,
  isoOrNull, matrixCellTone, matrixStateKey, methodLabel, minutesToTime, modeLabel, pageCount,
  parseTimeToMinutes, relationLabel, riskTone, statusLabel, statusToneOf, unitKindLabel,
  validateAvailabilityDraft, validateCertTypeDraft, validateDevelopmentDraft,
  validateRequirementDraft, validateSkillDraft,
  type AvailabilityDraft, type RequirementDraft, type SkillDraft,
} from './workforceUi';
import type { SkillGapView } from './workforceTypes';

const en = strings.en as unknown as Record<string, unknown>;

describe('workforceUi presentation helpers', () => {
  it('maps known codes to localized labels and falls back honestly to the raw code', () => {
    expect(statusLabel(en, 'Verified')).toBe('Verified');
    expect(statusLabel(en, 'UnknownState')).toBe('UnknownState');
    expect(statusLabel(en, null)).toBe('');
    expect(statusLabel(strings.fa as unknown as Record<string, unknown>, 'Eligible')).not.toBe('Eligible');
    expect(methodLabel(en, 'WrittenTest')).toBe('Written test');
    expect(relationLabel(en, 'Equivalent')).toBe('Equivalent');
    expect(docKindLabel(en, 'AssessmentEvidence')).toBe('Assessment evidence');
    expect(availabilityKindLabel(en, 'PlannedAbsence')).toBe('Planned absence');
    expect(availabilityVisibilityLabel(en, 'Private')).toBe('Private');
    expect(modeLabel(en, 'Any')).toBe('At least one (ANY)');
    expect(unitKindLabel(en, 'Department')).toBe('Department');
    expect(dayLabel(en, 3)).toBe('Wednesday');
  });

  it('assigns safe tones to statuses, risks and matrix cells', () => {
    expect(statusToneOf('Verified')).toBe('ok');
    expect(statusToneOf('Expired')).toBe('err');
    expect(statusToneOf('Overloaded')).toBe('warn');
    expect(statusToneOf('SelfDeclared')).toBe('info');
    expect(statusToneOf('whatever')).toBe('mute');
    expect(riskTone('NoCoverage')).toBe('err');
    expect(riskTone('CoverageAtRisk')).toBe('warn');
    expect(riskTone('AdequateCoverage')).toBe('ok');
    expect(matrixCellTone('Verified')).toBe('ok');
    expect(matrixCellTone('Expired')).toBe('err');
    expect(matrixStateKey('Verified')).toBe('wf_cell_verified');
    expect(matrixStateKey('NoDeclaredSkill')).toBe('wf_cell_none');
    const gap = { riskCategory: 'NoCoverage' } as SkillGapView;
    expect(coverageGapTone(gap)).toBe('err');
  });

  it('parses and formats shift times and durations', () => {
    expect(parseTimeToMinutes('08:30')).toBe(510);
    expect(parseTimeToMinutes('24:00')).toBeNull();
    expect(parseTimeToMinutes('bad')).toBeNull();
    expect(minutesToTime(510)).toBe('08:30');
    expect(minutesToTime(1440)).toBe('24:00');
    expect(minutesToTime(-5)).toBe('00:00');
    expect(formatMinutesShort(45)).toBe('45m');
    expect(formatMinutesShort(120)).toBe('2h');
    expect(formatMinutesShort(135)).toBe('2h 15m');
    expect(pageCount(0, 10)).toBe(1);
    expect(pageCount(21, 10)).toBe(3);
    expect(pageCount(5, 0)).toBe(1);
  });

  it('serializes ISO/date fields safely', () => {
    expect(isoOrNull('')).toBeNull();
    expect(isoOrNull('not a date')).toBeNull();
    expect(isoOrNull('2026-12-18T10:30')).toMatch(/^2026-12-18T/);
    expect(dateOnlyOrNull('2026-12-18')).toBe('2026-12-18');
    expect(dateOnlyOrNull('')).toBeNull();
    expect(dateOnlyOrNull('18/12/2026')).toBeNull();
  });
});

describe('workforceUi form validation and payloads', () => {
  const skill: SkillDraft = {
    name: 'Milling', code: 'MILL', categoryId: '', description: '',
    defaultAssessmentMethod: 'Practical', defaultValidityDays: '365',
  };

  it('validates and builds skill payloads, preserving existing relations and row version on edit', () => {
    expect(validateSkillDraft(skill)).toBe(true);
    expect(validateSkillDraft({ ...skill, name: 'X' })).toBe(false);
    expect(validateSkillDraft({ ...skill, defaultValidityDays: '0' })).toBe(false);
    expect(validateSkillDraft({ ...skill, defaultValidityDays: 'abc' })).toBe(false);
    const create = buildSkillPayload(skill);
    expect(create.name).toBe('Milling');
    expect(create.defaultValidityDays).toBe(365);
    expect(create.relations).toEqual([]);
    const edit = buildSkillPayload(skill, {
      skillId: 's1', name: 'Milling', code: 'MILL', categoryId: null, categoryName: null,
      description: null, parentSkillId: 'p1', parentSkillName: null, defaultAssessmentMethod: null,
      defaultValidityDays: null, requiredCertificationTypeId: 'c1', requiredCertificationName: null,
      isActive: true, currentVersionNumber: 2, source: 'Module06',
      relations: [{ relationId: 'r1', relatedSkillId: 's2', relatedSkillName: 'Sintering', relationKind: 'Equivalent', minLevelOrdinal: 2 }],
      applicabilities: [{ applicabilityId: 'a1', scopeKind: 'Operation', scopeId: null, scopeValue: 'milling', displayName: null }],
      createdAtUtc: '', updatedAtUtc: '', rowVersion: 'rv-1',
    });
    expect(edit.parentSkillId).toBe('p1');
    expect(edit.requiredCertificationTypeId).toBe('c1');
    expect(edit.expectedRowVersion).toBe('rv-1');
    expect((edit.relations as unknown[]).length).toBe(1);
    expect((edit.applicabilities as unknown[]).length).toBe(1);
  });

  it('validates requirement drafts and builds the payload', () => {
    const draft: RequirementDraft = {
      name: 'Crown milling', operationKey: 'mill-crown', operationName: '',
      workcellId: '', mode: 'All', minLevel: '3', skillIds: ['s1'],
      requiredCertificationTypeId: '', requireCurrentCertification: false,
      requireWorkcenterAssignment: true, requireEquipmentAuthorization: false, notes: 'note',
    };
    expect(validateRequirementDraft(draft)).toBe(true);
    expect(validateRequirementDraft({ ...draft, name: 'X' })).toBe(false);
    expect(validateRequirementDraft({ ...draft, operationKey: '', workcellId: '' })).toBe(false);
    expect(validateRequirementDraft({ ...draft, skillIds: [] })).toBe(false);
    expect(validateRequirementDraft({ ...draft, requireCurrentCertification: true })).toBe(false);
    expect(validateRequirementDraft({ ...draft, requireCurrentCertification: true, requiredCertificationTypeId: 'ct1' })).toBe(true);
    const payload = buildRequirementPayload(draft, 'rv-2');
    expect(payload.mode).toBe('All');
    expect(payload.expectedRowVersion).toBe('rv-2');
    expect((payload.skills as { minLevelOrdinal: number }[])[0].minLevelOrdinal).toBe(3);
  });

  it('validates certification types, availability windows and development plans', () => {
    expect(validateCertTypeDraft({
      code: 'CE', name: 'CE Cert', issuingOrganization: '', requiredIssuingBody: '',
      description: '', defaultValidityMonths: '24', renewalRequirements: '', isMandatory: true,
    })).toBe(true);
    expect(validateCertTypeDraft({
      code: 'CE', name: 'CE Cert', issuingOrganization: '', requiredIssuingBody: '',
      description: '', defaultValidityMonths: '0', renewalRequirements: '', isMandatory: true,
    })).toBe(false);

    const avail: AvailabilityDraft = {
      membershipId: 'm1', kind: 'Training', startLocal: '2026-12-20T08:00',
      endLocal: '2026-12-20T12:00', visibility: 'Private', reason: 'workshop', submit: true,
    };
    expect(validateAvailabilityDraft(avail)).toBe(true);
    expect(validateAvailabilityDraft({ ...avail, endLocal: avail.startLocal })).toBe(false);
    expect(validateAvailabilityDraft({ ...avail, membershipId: '' })).toBe(false);
    const payload = buildAvailabilityPayload(avail);
    expect(payload.visibility).toBe('Private');
    expect(payload.submit).toBe(true);
    expect(payload.startUtc).toMatch(/^2026-12-20T/);

    expect(validateDevelopmentDraft({
      membershipId: 'm1', targetSkillId: 's1', targetLevelOrdinal: '4',
      objective: 'Level up', mentorMembershipId: '', targetCompletionDate: '', assessmentRequired: true,
    })).toBe(true);
    expect(validateDevelopmentDraft({
      membershipId: 'm1', targetSkillId: 's1', targetLevelOrdinal: '0',
      objective: 'Level up', mentorMembershipId: '', targetCompletionDate: '', assessmentRequired: true,
    })).toBe(false);
  });
});
