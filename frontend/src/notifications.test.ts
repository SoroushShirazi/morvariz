// MP08 unit tests: action-required rule, day keys, category labels, event copy.
import { describe, expect, it } from 'vitest';
import { categoryLabel, dayKeyLocal, eventCopy, isActionRequired } from './notifications';
import { strings } from './i18n/strings';

const t = strings.en;

describe('action-required rule', () => {
  it('flags request/assignment/failure events, not resolutions or enrollments', () => {
    for (const e of ['case-assigned', 'task-assigned', 'qc-failed', 'rework-created', 'review-requested', 'ticket-assigned', 'ticket-waiting', 'ticket-responded', 'review-annotation-added', 'collab-file-shared', 'tracking-delay', 'tracking-reply', 'tracking-customer-comment', 'workflow-task-assigned', 'assessment-assigned', 'acknowledgment-required']) {
      expect(isActionRequired(e)).toBe(true);
    }
    for (const e of ['review-resolved', 'review-rejected', 'review-annotation-resolved', 'ticket-resolved', 'ticket-closed', 'tracking-delay-resolved', 'tracking-update', 'collab-approval-decided', 'member-joined', 'training-enrolled', 'assessment-decided', 'authorization-decided', 'unknown-event-xyz']) {
      expect(isActionRequired(e)).toBe(false);
    }
  });
});

describe('day keys', () => {
  it('produces stable local day keys and rejects garbage', () => {
    expect(dayKeyLocal('2026-11-05T10:00:00.000Z')).toMatch(/^\d{4}-\d{1,2}-\d{1,2}$/);
    expect(dayKeyLocal('not-a-date')).toBeNull();
  });
});

describe('labels and copy', () => {
  it('labels all known categories including workforce and workflow', () => {
    expect(categoryLabel('workforce', t)).toBe('Workforce');
    expect(categoryLabel('workflow', t)).toBe('Workflow');
    expect(categoryLabel('case', t)).toBe('Case');
    expect(categoryLabel('mystery', t)).toBe('mystery');
  });

  it('resolves workforce event templates instead of unknown', () => {
    expect(eventCopy('training-enrolled', t).title).not.toContain('Unknown');
    expect(eventCopy('assessment-assigned', t).title).not.toContain('Unknown');
    expect(eventCopy('authorization-decided', t).title).not.toContain('Unknown');
    expect(eventCopy('acknowledgment-required', t).title).not.toContain('Unknown');
    expect(eventCopy('assessment-decided', t).title).not.toContain('Unknown');
    expect(eventCopy('nope', t).title).toBe(t.notifTitleUnknown);
  });

  it('resolves tracking, ticket, review, collab, workflow and member templates instead of unknown', () => {
    for (const e of [
      'tracking-update', 'tracking-delay', 'tracking-delay-resolved', 'tracking-reply',
      'tracking-customer-comment', 'ticket-waiting', 'ticket-responded',
      'review-annotation-added', 'review-annotation-resolved',
      'collab-file-shared', 'collab-approval-decided',
      'workflow-task-assigned', 'member-joined',
      'prescription-submitted', 'prescription-amendment-requested', 'prescription-amendment-submitted',
    ]) {
      expect(eventCopy(e, t).title).not.toContain('Unknown');
      expect(eventCopy(e, t).hint).toBeTruthy();
    }
  });
});
