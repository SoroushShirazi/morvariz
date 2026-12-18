// Module 04: Case 360 workspace helper + presentational component tests.
import { describe, expect, it } from 'vitest';
import { createElement, type ReactNode } from 'react';
import { renderToStaticMarkup } from 'react-dom/server';
import { LangProvider } from '../../i18n/lang';
import { strings } from '../../i18n/strings';
import {
  AttentionBody, ApprovalsBody, FinancialBody, SectionStateNotice, TimelineList,
} from './Case360Parts';
import {
  actionLabel, actionStyleClass, actorSideLabel, attentionReason, attentionTone,
  categoryLabel, dueStateLabel, dueStateTone, eventTypeLabel, formatByteSize, humanizeCode,
  isSectionAvailable, mergeTimelinePages, milestoneCodeLabel, milestoneStateLabel,
  priorityLabel, priorityTone, sectionState, shipmentMethodLabel, specialStatusLabel,
  stageLabel, statusTone, taskKindLabel, visibilityLabel,
  type CaseAttentionItem, type CaseWorkspaceTimelineItem,
} from './model';

const en = strings.en;
const fa = strings.fa;

function attention(partial: Partial<CaseAttentionItem> & Pick<CaseAttentionItem, 'code' | 'reason'>): CaseAttentionItem {
  return {
    category: 'case',
    priority: 'High',
    section: 'header',
    relatedId: null,
    relatedType: null,
    href: null,
    parameters: {},
    ...partial,
  };
}

function timelineItem(partial: Partial<CaseWorkspaceTimelineItem> = {}): CaseWorkspaceTimelineItem {
  return {
    id: 'row-1',
    sourceType: 'case',
    eventType: 'case.submitted',
    category: 'case',
    visibility: 'CLINIC_VISIBLE',
    occurredAtUtc: '2026-12-18T09:00:00Z',
    actorMembershipId: '11111111-1111-1111-1111-111111111111',
    actorName: 'Secret Staff Name',
    actorSide: 'Lab',
    isMine: false,
    detail: null,
    relatedType: 'case-event',
    relatedId: '22222222-2222-2222-2222-222222222222',
    versionLabel: null,
    description: 'case submitted',
    ...partial,
  };
}

function ssr(node: ReactNode): string {
  return renderToStaticMarkup(createElement(LangProvider, { children: node }));
}

describe('section state helpers distinguish empty success, denied and failure', () => {
  it('treats Available + empty data as available, Forbidden/Unavailable distinctly', () => {
    const empty = { status: 'Available', data: { items: [] as string[] } };
    expect(isSectionAvailable(empty)).toBe(true);
    expect(sectionState(empty)).toBe('available');
    expect(sectionState({ status: 'Forbidden', data: null, errorCode: 'forbidden' })).toBe('forbidden');
    expect(sectionState({ status: 'Unavailable', data: null, errorCode: 'section_unavailable' })).toBe('unavailable');
    expect(sectionState({ status: 'Available', data: null })).toBe('unavailable');
    expect(sectionState(null)).toBe('unavailable');
    expect(isSectionAvailable({ status: 'Available', data: null })).toBe(false);
  });
});

describe('attention reason localization is explainable and falls back to the server copy', () => {
  it('localizes due-date attention with factual parameters', () => {
    const item = attention({
      code: 'case.due-overdue',
      reason: 'Case is 2 day(s) past its due date 2026-12-16.',
      parameters: { days: '2', dueDate: '2026-12-16' },
    });
    expect(attentionReason(en, item)).toBe('Case is 2 day(s) past its due date 2026-12-16.');
    expect(attentionReason(fa, item)).toContain('2');
    expect(attentionReason(fa, item)).toContain('2026-12-16');
    expect(attentionReason(fa, item)).not.toBe(attentionReason(en, item));
  });

  it('uses clinic-safe amendment wording for portal and laboratory wording for staff', () => {
    const item = attention({ code: 'prescription.amendment-open', reason: 'server reason' });
    expect(attentionReason(en, item, 'portal')).toBe('The laboratory requested a prescription revision.');
    expect(attentionReason(en, item, 'staff')).toBe('Prescription amendment is waiting for the clinic.');
  });

  it('falls back to the server reason when a factual parameter is missing', () => {
    const missingSubject = attention({
      code: 'production.task-blocked',
      reason: 'Task \'X\' is blocked: waiting for blank',
      parameters: { count: '1', subject: '' },
    });
    expect(attentionReason(en, missingSubject)).toBe('Task \'X\' is blocked: waiting for blank');
    const withSubject = attention({
      code: 'production.task-blocked',
      reason: 'server',
      parameters: { count: '2', subject: 'Mill unit' },
    });
    expect(attentionReason(en, withSubject)).toBe('Task "Mill unit" is blocked (2 blocked).');
  });

  it('falls back to server copy for unknown codes and never returns blank', () => {
    expect(attentionReason(en, attention({ code: 'future.item', reason: 'Future server reason' })))
      .toBe('Future server reason');
    expect(attentionReason(en, attention({ code: 'future.item', reason: '' }))).toBe('future.item');
  });

  it('prioritizes tones and labels attention priority', () => {
    expect(attentionTone('High')).toBe('err');
    expect(attentionTone('Medium')).toBe('warn');
    expect(attentionTone('Low')).toBe('info');
    expect(priorityLabel(en, 'High')).toBe('High');
    expect(priorityLabel(en, 'Medium')).toBe('Medium');
    expect(priorityLabel(en, 'Low')).toBe('Low');
    expect(priorityLabel(fa, 'High')).not.toBe('High');
    expect(priorityTone('High')).toBe('err');
    expect(priorityTone('Normal')).toBe('info');
  });
});

describe('label helpers localize server vocabulary with honest fallbacks', () => {
  it('localizes stages, due states, milestones and domain statuses', () => {
    expect(stageLabel(en, 'ProductionBlocked')).toBe('Production blocked');
    expect(stageLabel(en, 'InProduction')).toBe('In production');
    expect(stageLabel(fa, 'Draft')).not.toBe('Draft');
    expect(stageLabel(en, 'FutureStage')).toBe('Unknown');
    expect(dueStateLabel(en, 'Overdue')).toBe('Overdue');
    expect(dueStateLabel(fa, 'Overdue')).not.toBe('Overdue');
    expect(dueStateLabel(en, null)).toBe('No due date');
    expect(dueStateTone('Overdue')).toBe('err');
    expect(dueStateTone('OnTrack')).toBe('ok');
    expect(milestoneCodeLabel(en, 'quality')).toBe('Quality');
    expect(milestoneStateLabel(en, 'NotApplicable')).toBe('Not applicable');
    expect(milestoneCodeLabel(en, 'custom-code')).toBe('Custom code');
    expect(specialStatusLabel(en, 'Pass')).toBe('Pass');
    expect(specialStatusLabel(en, 'PendingReview')).toBe('Pending review');
    expect(specialStatusLabel(en, 'Restricted')).toBe('Restricted');
    expect(specialStatusLabel(en, 'Accepted')).toBeNull();
    expect(statusTone('Accepted')).toBe('ok');
    expect(statusTone('Failed')).toBe('err');
    expect(statusTone('PendingReview')).toBe('info');
  });

  it('localizes actions, categories, visibility and actor sides', () => {
    expect(actionLabel(en, 'open-financial')).toBe('Open financials');
    expect(actionLabel(fa, 'upload-file')).not.toBe('Upload file');
    expect(actionLabel(en, 'unknown-action')).toBe('Unknown action');
    expect(categoryLabel(en, 'quality')).toBe('Quality');
    expect(categoryLabel(en, 'future')).toBe('Future');
    expect(visibilityLabel(en, 'CLINIC_VISIBLE')).toBe('Clinic visible');
    expect(visibilityLabel(en, 'INTERNAL')).toBe('Internal only');
    expect(actorSideLabel(en, 'Clinic')).toBe('Clinic');
    expect(actorSideLabel(en, null)).toBe('System');
    expect(taskKindLabel(en, 'Rework')).toBe('Rework');
    expect(shipmentMethodLabel(en, 'CourierManual')).toBe('Courier');
    expect(shipmentMethodLabel(en, 'UnknownMethod')).toBe('UnknownMethod');
    expect(actionStyleClass('primary')).toContain('min-h-[44px]');
    expect(actionStyleClass('ghost')).toContain('focus-visible:ring-2');
  });

  it('localizes timeline event types and falls back to the shared audit labels', () => {
    expect(eventTypeLabel(en, 'en', 'case.submitted')).toBe('Case submitted');
    expect(eventTypeLabel(en, 'en', 'prescription.amendment-requested')).toBe('Prescription revision requested');
    expect(eventTypeLabel(en, 'en', 'shipment.failed')).toBe('Shipment failed');
    expect(eventTypeLabel(en, 'en', 'finance.payment-recorded')).toBe('Payment recorded');
    expect(eventTypeLabel(fa, 'fa', 'approval.decided')).not.toBe('Design approval recorded');
    expect(eventTypeLabel(en, 'en', 'custom.event-happened').length).toBeGreaterThan(0);
  });

  it('formats sizes and humanizes raw codes', () => {
    expect(formatByteSize(512)).toBe('512 B');
    expect(formatByteSize(2048)).toBe('2.0 KB');
    expect(formatByteSize(-1)).toBe('0 B');
    expect(humanizeCode('case.quality-release')).toBe('Case quality release');
  });

  it('merges timeline pages without duplicates while preserving order', () => {
    const a = timelineItem({ id: 'a' });
    const b = timelineItem({ id: 'b' });
    const c = timelineItem({ id: 'c' });
    const merged = mergeTimelinePages([a, b], [b, c]);
    expect(merged.map((item) => item.id)).toEqual(['a', 'b', 'c']);
  });
});

describe('presentational parts render truthful localized states', () => {
  it('renders localized attention items with reason, priority and link callback', () => {
    const html = ssr(createElement(AttentionBody, {
      items: [attention({
        code: 'collaboration.unread',
        category: 'collaboration',
        priority: 'Low',
        reason: '2 unread conversations',
        parameters: { count: '2' },
        href: '#workspace-collaboration',
      })],
      mode: 'staff',
    }));
    expect(html).toContain(fa.wsAtt_collaboration_unread.replace('{count}', '2'));
    expect(html).toContain(`href="#workspace-collaboration"`);
    expect(html).toContain(fa.wsAttentionView);
    expect(html).toContain('min-h-[44px]');
  });

  it('renders the honest empty attention state', () => {
    const html = ssr(createElement(AttentionBody, { items: [], mode: 'portal' }));
    expect(html).toContain(fa.wsAttentionEmpty);
    expect(html).toContain('role="status"');
  });

  it('distinguishes Forbidden from Unavailable with a retry action', () => {
    const forbidden = ssr(createElement(SectionStateNotice, { kind: 'forbidden' }));
    expect(forbidden).toContain(fa.wsSectionForbidden);
    expect(forbidden).not.toContain(fa.wsSectionUnavailable);
    const unavailable = ssr(createElement(SectionStateNotice, { kind: 'unavailable', onRetry: () => {} }));
    expect(unavailable).toContain(fa.wsSectionUnavailable);
    expect(unavailable).toContain(fa.retry);
    expect(unavailable).toContain('role="alert"');
  });

  it('renders timeline items with localized event label and never leaks a staff name to portal', () => {
    const staffHtml = ssr(createElement(TimelineList, {
      items: [timelineItem({ id: 'row-1', actorName: 'Secret Staff Name', visibility: 'INTERNAL' })],
      mode: 'staff',
      hasMore: true,
      onLoadMore: () => {},
    }));
    expect(staffHtml).toContain('Secret Staff Name');
    expect(staffHtml).toContain(fa.wsEvt_case_submitted);
    expect(staffHtml).toContain(fa.wsVisible_Internal);
    expect(staffHtml).toContain(fa.wsLoadMore);

    const portalHtml = ssr(createElement(TimelineList, {
      items: [timelineItem({
        id: 'row-2',
        eventType: 'collab.message',
        category: 'collaboration',
        detail: 'Clinic visible message',
        actorName: 'Secret Staff Name',
        actorSide: 'Lab',
      })],
      mode: 'portal',
    }));
    expect(portalHtml).toContain(fa.wsEvt_collab_message);
    expect(portalHtml).toContain('Clinic visible message');
    expect(portalHtml).toContain(fa.wsSide_Lab);
    expect(portalHtml).not.toContain('Secret Staff Name');
    expect(portalHtml).not.toContain(fa.wsVisible_Internal);
  });

  it('renders approvals without staff identities in portal mode', () => {
    const html = ssr(createElement(ApprovalsBody, {
      mode: 'portal',
      data: {
        pendingRevisionCount: 0,
        approvedCount: 1,
        rejectedCount: 0,
        pinnedApprovalId: null,
        approvals: [{
          approvalId: 'a1',
          assetId: 'asset-1',
          fileName: 'design.png',
          assetVersion: 2,
          decision: 'Approved',
          reason: 'Margins verified',
          createdByMembershipId: 'm1',
          createdByName: 'Should Not Render',
          createdAtUtc: '2026-12-18T09:00:00Z',
          isPinned: false,
          portalVisible: true,
        }],
        revisionRequests: [],
      },
    }));
    expect(html).toContain('design.png');
    expect(html).toContain('v2');
    expect(html).toContain('Margins verified');
    expect(html).not.toContain('Should Not Render');
    expect(html).not.toContain('m1');
  });

  it('renders empty Available financial data as an honest empty state, not an error', () => {
    const emptyHtml = ssr(createElement(FinancialBody, {
      data: { invoices: [], totals: [], overdueInvoiceCount: 0 },
    }));
    expect(emptyHtml).toContain(fa.wsFinanceEmpty);
    const invoiceHtml = ssr(createElement(FinancialBody, {
      data: {
        invoices: [{
          invoiceId: 'inv-1',
          invoiceNumber: 'INV-2026-0001',
          currency: 'USD',
          subtotal: 120,
          discountAmount: 0,
          total: 120,
          paidAmount: 30,
          balance: 90,
          status: 'PartiallyPaid',
          issuedAtUtc: '2026-12-17T09:00:00Z',
          dueDate: '2026-12-16',
          createdAtUtc: '2026-12-16T09:00:00Z',
          payments: [{
            paymentId: 'p1',
            amount: 30,
            currency: 'USD',
            method: 'Cash',
            reference: 'RCPT-1',
            createdAtUtc: '2026-12-17T10:00:00Z',
          }],
        }],
        totals: [{ currency: 'USD', invoiced: 120, paid: 30, outstanding: 90 }],
        overdueInvoiceCount: 1,
      },
    }));
    expect(invoiceHtml).toContain('INV-2026-0001');
    expect(invoiceHtml).toContain(fa.wsFinancePayments);
    expect(invoiceHtml).toContain('RCPT-1');
    expect(invoiceHtml).not.toContain(fa.wsFinanceEmpty);
  });
});
