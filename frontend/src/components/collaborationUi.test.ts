import { describe, expect, it } from 'vitest';
import type { Dict } from '../i18n/strings';
import { collaborationCenterStrings } from '../i18n/collaborationCenterStrings';
import {
  categoryLabel, downloadFileNameFromDisposition, findMentionTrigger, formatFileSize,
  insertMention, isPreviewable, mergeMessages, messageAuthorLabel, sideLabel, visibilityLabel,
  type CollabMessageView,
} from './collaborationUi';

const t = collaborationCenterStrings.en as unknown as Dict;

function msg(id: string, sequence: number, overrides: Partial<CollabMessageView> = {}): CollabMessageView {
  return {
    messageId: id, conversationId: 'c1', sequence, body: id, contentType: 'text',
    visibility: 'ClinicVisible', status: 'Published', authorSide: 'Lab', isMine: false,
    createdAtUtc: '2026-12-18T10:00:00Z', isEdited: false, canEdit: false, canWithdraw: false,
    attachments: [], mentions: [], mentionedMe: false, ...overrides,
  };
}

describe('collaborationUi', () => {
  it('merges pages by id, lets the newest server copy win, and keeps sequence order', () => {
    const merged = mergeMessages(
      [msg('b', 2), msg('a', 1)],
      [msg('c', 3), msg('b', 2, { body: 'b edited' })],
    );
    expect(merged.map((m) => m.messageId)).toEqual(['a', 'b', 'c']);
    expect(merged[1].body).toBe('b edited');
    expect(mergeMessages([msg('d', 4)], [msg('d', 4)])).toHaveLength(1);
  });

  it('finds @mention triggers at line starts and after whitespace only', () => {
    expect(findMentionTrigger('hello @ali', 10)).toEqual({ start: 6, query: 'ali' });
    expect(findMentionTrigger('@', 1)).toEqual({ start: 0, query: '' });
    expect(findMentionTrigger('mail@example.com', 16)).toBeNull();
    expect(findMentionTrigger('hello\n@doc', 10)).toEqual({ start: 6, query: 'doc' });
  });

  it('inserts a mention replacing the active token and places the cursor after the space', () => {
    const replaced = insertMention('hello @al there', 6, 9, 'Alice');
    expect(replaced.text).toBe('hello @Alice there');
    expect(replaced.cursor).toBe(13);
    expect(insertMention('@a', 0, 2, 'Dr Ali').text).toBe('@Dr Ali ');
  });

  it('formats byte sizes with locale-aware counts and detects previewable types', () => {
    expect(formatFileSize(512, 'en')).toBe('512 B');
    expect(formatFileSize(2048, 'en')).toBe('2 KB');
    expect(formatFileSize(2 * 1024 * 1024, 'en')).toBe('2 MB');
    expect(isPreviewable('image/png')).toBe(true);
    expect(isPreviewable('application/pdf')).toBe(true);
    expect(isPreviewable('model/stl')).toBe(false);
    expect(downloadFileNameFromDisposition('attachment; filename="scan.stl"', 'x')).toBe('scan.stl');
    expect(downloadFileNameFromDisposition("attachment; filename*=UTF-8''%D8%B3%D9%86.jpg", 'x')).toBe('سن.jpg');
    expect(downloadFileNameFromDisposition(null, 'fallback.bin')).toBe('fallback.bin');
  });

  it('labels visibility, sides and message authors without leaking staff names to clinics', () => {
    expect(visibilityLabel(t, 'Internal')).toBe(t.ccVisInternal);
    expect(visibilityLabel(t, 'ClinicVisible')).toBe(t.ccVisClinicVisible);
    expect(categoryLabel(t, 'DesignFeedback')).toBe(t.ccCatDesignFeedback);
    expect(categoryLabel(t, 'UnknownCode')).toBe('UnknownCode');
    expect(sideLabel(t, 'Clinic')).toBe(t.ccSideClinic);
    expect(messageAuthorLabel(t, msg('m', 1, { isMine: true }))).toBe(t.ccYou);
    expect(messageAuthorLabel(t, msg('m', 1, { authorDisplayName: null, authorSide: 'Lab' }))).toBe(t.ccSideLab);
    expect(messageAuthorLabel(t, msg('m', 1, { authorDisplayName: 'Dr A', authorSide: 'Lab' }))).toBe('Dr A');
  });
});
