// Module 02: Case Collaboration Center panel shared by the laboratory Case 360
// workspace and the clinic portal case page. All visibility boundaries are
// server-enforced; this UI makes the audience unmistakable before sending and
// keeps unsent input on failures for idempotent retries.

import {
  Fragment, useEffect, useMemo, useRef, useState,
  type ChangeEvent, type FormEvent, type KeyboardEvent,
} from 'react';
import {
  Archive, Bell, BellOff, ChevronDown, ChevronLeft, Download, FileText, History,
  Lock, Paperclip, Pencil, Plus, RefreshCw, Reply, RotateCcw,
  Search, Send, Trash2, Users, X,
} from 'lucide-react';
import { api, apiDownload, apiUpload, ApiError } from '../api/client';
import { useApi } from '../components/useApi';
import { useCollaborationStream } from '../components/useCollaborationStream';
import {
  type CollabAttachmentView, type CollabConversationDetails, type CollabConversationPage,
  type CollabConversationSummary, type CollabEligibleParticipant, type CollabMentionCandidate,
  type CollabMessagePage, type CollabMessageView, type CollabRevisionView, type PendingUpload,
  categoryLabel, findMentionTrigger, formatFileSize, insertMention, isPreviewable, mergeMessages,
  messageAuthorLabel, parentAuthorLabel, partitionLabel, sideLabel, visibilityLabel,
} from '../components/collaborationUi';
import {
  Button, ConfirmDialog, Empty, ErrorBox, Field, FilePreviewDialog, Pill, Section,
  Select, Skeleton, TextArea, TextInput,
} from '../components/ui';
import { formatCount, formatDate, formatDateTime } from '../i18n/format';
import { tx, useLang, type Lang } from '../i18n/lang';

interface Props {
  mode: 'lab' | 'portal';
  caseId: string;
  orgId?: string;
  /** Whether the caller may write in this conversation surface. */
  canWrite: boolean;
  /** Lab-only: messages.internal / messages.customer permissions. */
  canInternal?: boolean;
  canClinicVisible?: boolean;
  canUpload?: boolean;
  canShare?: boolean;
  refreshKey?: number;
  onChanged?: () => void;
  anchor?: string;
}

interface UploadedAsset {
  assetId: string;
  fileName: string;
  contentType: string;
  sizeBytes: number;
  version?: number;
}

type StatusFilter = 'open' | 'archived' | 'all';

function newClientId(): string {
  if (typeof crypto !== 'undefined' && 'randomUUID' in crypto) return crypto.randomUUID();
  return `${Date.now()}-${Math.random().toString(36).slice(2)}`;
}

function dayKey(iso: string): string {
  const d = new Date(iso);
  return Number.isNaN(d.getTime()) ? iso : `${d.getFullYear()}-${d.getMonth()}-${d.getDate()}`;
}

export function CaseCollaborationCenter({
  mode, caseId, orgId, canWrite, canInternal = false, canClinicVisible = false,
  canUpload = false, canShare = false, refreshKey = 0, onChanged, anchor = 'case-collaboration',
}: Props) {
  const { t, lang } = useLang();
  const base = mode === 'portal'
    ? `/portal/cases/${caseId}/collaboration`
    : orgId ? `/orgs/${orgId}/cases/${caseId}/collaboration` : null;

  const [searchInput, setSearchInput] = useState('');
  const [search, setSearch] = useState('');
  const [category, setCategory] = useState('');
  const [visibilityFilter, setVisibilityFilter] = useState('');
  const [statusFilter, setStatusFilter] = useState<StatusFilter>('open');
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const selectedRef = useRef<string | null>(null);

  const [streamRetry, setStreamRetry] = useState(0);
  const [announcement, setAnnouncement] = useState('');

  const [messages, setMessages] = useState<CollabMessageView[]>([]);
  const messagesRef = useRef<CollabMessageView[]>([]);
  messagesRef.current = messages;
  const [messagesLoading, setMessagesLoading] = useState(false);
  const [messagesError, setMessagesError] = useState<unknown>(null);
  const [hasOlder, setHasOlder] = useState(false);
  const [loadingOlder, setLoadingOlder] = useState(false);
  const [threadBusy, setThreadBusy] = useState(false);
  const [threadError, setThreadError] = useState<unknown>(null);
  const [showParticipants, setShowParticipants] = useState(false);

  const [body, setBody] = useState('');
  const [replyTarget, setReplyTarget] = useState<{ messageId: string; authorLabel: string; preview: string } | null>(null);
  const [sending, setSending] = useState(false);
  const [sendError, setSendError] = useState<unknown>(null);
  const draftClientIdRef = useRef<string | null>(null);
  const textareaRef = useRef<HTMLTextAreaElement | null>(null);
  const bottomRef = useRef<HTMLDivElement | null>(null);

  const [editingId, setEditingId] = useState<string | null>(null);
  const [editBody, setEditBody] = useState('');
  const [savingEdit, setSavingEdit] = useState(false);
  const [editError, setEditError] = useState<unknown>(null);
  const [withdrawTarget, setWithdrawTarget] = useState<CollabMessageView | null>(null);
  const [withdrawBusy, setWithdrawBusy] = useState(false);
  const [withdrawError, setWithdrawError] = useState<unknown>(null);
  const [attachmentToRemove, setAttachmentToRemove] = useState<{ message: CollabMessageView; attachment: CollabAttachmentView } | null>(null);
  const [removeAttachmentBusy, setRemoveAttachmentBusy] = useState(false);
  const [revisionsFor, setRevisionsFor] = useState<{
    messageId: string; loading: boolean; error: unknown; items: CollabRevisionView[];
  } | null>(null);
  const [preview, setPreview] = useState<{ url: string; name: string; contentType: string } | null>(null);

  // New conversation form
  const [showNew, setShowNew] = useState(false);
  const [newTitle, setNewTitle] = useState('');
  const [newCategory, setNewCategory] = useState('General');
  const [newVisibility, setNewVisibility] = useState('ClinicVisible');
  const [newParticipants, setNewParticipants] = useState<string[]>([]);
  const [creating, setCreating] = useState(false);
  const [createError, setCreateError] = useState<unknown>(null);

  // Composer mentions / uploads
  const [mentionOpen, setMentionOpen] = useState(false);
  const [mentionQuery, setMentionQuery] = useState('');
  const [mentionStart, setMentionStart] = useState(0);
  const [mentionEnd, setMentionEnd] = useState(0);
  const [mentionItems, setMentionItems] = useState<CollabMentionCandidate[]>([]);
  const [mentionLoading, setMentionLoading] = useState(false);
  const [mentionError, setMentionError] = useState<unknown>(null);
  const [mentionIndex, setMentionIndex] = useState(0);
  const [selectedMentions, setSelectedMentions] = useState<CollabMentionCandidate[]>([]);
  const [pendingFiles, setPendingFiles] = useState<PendingUpload[]>([]);
  const [uploading, setUploading] = useState(false);
  const [attachmentError, setAttachmentError] = useState<unknown>(null);

  const canShareVisibility = mode === 'portal' ? true : (canInternal || canClinicVisible);
  const visibilityOptions = useMemo(() => {
    if (mode === 'portal') return ['ClinicVisible'];
    const options: string[] = [];
    if (canInternal) options.push('Internal');
    if (canClinicVisible) options.push('ClinicVisible');
    return options;
  }, [mode, canInternal, canClinicVisible]);
  const canCreate = canWrite && canShareVisibility && visibilityOptions.length > 0;

  const defaultVisibility = mode === 'portal'
    ? 'ClinicVisible'
    : canInternal ? 'Internal' : 'ClinicVisible';

  useEffect(() => {
    const timer = window.setTimeout(() => setSearch(searchInput.trim()), 300);
    return () => window.clearTimeout(timer);
  }, [searchInput]);

  const listPath = useMemo(() => {
    if (!base) return null;
    const params = new URLSearchParams();
    if (search) params.set('search', search);
    if (category) params.set('category', category);
    if (visibilityFilter) params.set('visibility', visibilityFilter);
    if (statusFilter === 'archived') params.set('onlyArchived', 'true');
    if (statusFilter === 'all') params.set('includeArchived', 'true');
    params.set('pageSize', '50');
    return `${base}/conversations?${params.toString()}`;
  }, [base, search, category, visibilityFilter, statusFilter]);

  const list = useApi<CollabConversationPage>(listPath);
  const detail = useApi<CollabConversationDetails>(
    base && selectedId ? `${base}/conversations/${selectedId}` : null,
  );
  const eligible = useApi<CollabEligibleParticipant[]>(
    base && showNew && mode === 'lab'
      ? `${base}/eligible-participants?visibility=${encodeURIComponent(newVisibility)}`
      : null,
  );

  const currentVisibility = detail.data?.visibility
    ?? (mode === 'portal' ? 'ClinicVisible' : 'ClinicVisible');
  const isArchived = detail.data?.status === 'Archived';
  const composerAllowed = canWrite && !!detail.data && detail.data.canWrite && !isArchived;

  async function markRead(conversationId: string, sequence: number) {
    if (!base || sequence <= 0) return;
    try {
      await api(`${base}/conversations/${conversationId}/read`, {
        method: 'POST',
        body: JSON.stringify({ lastReadSequence: sequence }),
      });
      list.refresh();
    } catch {
      // Read cursor is best-effort; the timeline is already authorized and visible.
    }
  }

  function scrollToBottom() {
    window.requestAnimationFrame(() => {
      bottomRef.current?.scrollIntoView({ block: 'nearest' });
    });
  }

  async function loadLatest(conversationId: string) {
    if (!base) return;
    setMessagesLoading(true);
    setMessagesError(null);
    setThreadError(null);
    try {
      const page = await api<CollabMessagePage>(
        `${base}/conversations/${conversationId}/messages?take=50`,
      );
      if (selectedRef.current !== conversationId) return;
      setMessages(page.items);
      setHasOlder(page.hasMoreOlder);
      if (page.items.length > 0) {
        void markRead(conversationId, page.maxSequence);
        scrollToBottom();
      }
    } catch (err) {
      if (selectedRef.current === conversationId) setMessagesError(err);
    } finally {
      if (selectedRef.current === conversationId) setMessagesLoading(false);
    }
  }

  async function syncNewer(conversationId: string) {
    if (!base) return;
    const current = messagesRef.current;
    if (current.length === 0) {
      await loadLatest(conversationId);
      return;
    }
    try {
      let newest = current[current.length - 1].sequence;
      let added = 0;
      let max = 0;
      for (let pass = 0; pass < 4; pass += 1) {
        const page = await api<CollabMessagePage>(
          `${base}/conversations/${conversationId}/messages?afterSequence=${newest}&take=100`,
        );
        max = Math.max(max, page.maxSequence);
        if (selectedRef.current !== conversationId) return;
        if (page.items.length === 0) break;
        added += page.items.length;
        setMessages((prev) => mergeMessages(prev, page.items));
        newest = page.items[page.items.length - 1].sequence;
        if (page.items.some((m) => m.mentionedMe && !m.isMine)) {
          setAnnouncement(t.ccMentionedYou);
        }
        if (!page.hasMoreNewer) break;
      }
      if (added > 0) {
        setAnnouncement((prev) => prev || t.ccNewMessagesAnnounce);
        if (max > 0) void markRead(conversationId, max);
        scrollToBottom();
      }
    } catch {
      // A missed realtime hint is recovered by the refresh button / polling.
    }
  }

  async function loadOlder() {
    if (!base || !selectedId || loadingOlder || !hasOlder) return;
    const oldest = messagesRef.current[0]?.sequence;
    if (!oldest) return;
    setLoadingOlder(true);
    try {
      const page = await api<CollabMessagePage>(
        `${base}/conversations/${selectedId}/messages?beforeSequence=${oldest}&take=50`,
      );
      if (selectedRef.current !== selectedId) return;
      setMessages((prev) => mergeMessages(prev, page.items));
      setHasOlder(page.hasMoreOlder);
    } catch (err) {
      setThreadError(err);
    } finally {
      setLoadingOlder(false);
    }
  }

  function selectConversation(id: string | null) {
    setSelectedId(id);
    setShowParticipants(false);
    setThreadError(null);
    setSendError(null);
    setEditingId(null);
    setWithdrawTarget(null);
    setAttachmentToRemove(null);
    setRevisionsFor(null);
    setReplyTarget(null);
    setMentionOpen(false);
    setSelectedMentions([]);
    setPendingFiles([]);
    setAttachmentError(null);
    draftClientIdRef.current = null;
    if (id) {
      window.setTimeout(() => {
        document.getElementById(anchor)?.scrollIntoView({ block: 'start' });
      }, 0);
    }
  }

  useEffect(() => {
    selectedRef.current = selectedId;
    setMessages([]);
    setMessagesError(null);
    setMessagesLoading(false);
    setHasOlder(false);
    setAnnouncement('');
    setBody('');
    setSendError(null);
    setEditingId(null);
    setEditError(null);
    setWithdrawError(null);
    setThreadError(null);
    setMentionOpen(false);
    setSelectedMentions([]);
    setPendingFiles([]);
    setAttachmentError(null);
    draftClientIdRef.current = null;
    if (selectedId) void loadLatest(selectedId);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [selectedId]);

  const syncRef = useRef<() => void>(() => {});
  syncRef.current = () => {
    list.refresh();
    if (selectedId) {
      detail.refresh();
      void syncNewer(selectedId);
    }
  };

  const streamState = useCollaborationStream(
    base ? `${base}/stream` : null,
    () => syncRef.current(),
    streamRetry,
  );

  useEffect(() => {
    if (streamState !== 'offline') return;
    const timer = window.setInterval(() => syncRef.current(), 12_000);
    return () => window.clearInterval(timer);
  }, [streamState]);

  useEffect(() => {
    if (refreshKey > 0) syncRef.current();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [refreshKey]);

  useEffect(() => {
    if (!mentionOpen || !selectedId || !base) return;
    let cancelled = false;
    const timer = window.setTimeout(async () => {
      setMentionLoading(true);
      setMentionError(null);
      try {
        const items = await api<CollabMentionCandidate[]>(
          `${base}/conversations/${selectedId}/mention-candidates?q=${encodeURIComponent(mentionQuery)}`,
        );
        if (!cancelled) {
          setMentionItems(items);
          setMentionIndex(0);
        }
      } catch (err) {
        if (!cancelled) setMentionError(err);
      } finally {
        if (!cancelled) setMentionLoading(false);
      }
    }, 180);
    return () => {
      cancelled = true;
      window.clearTimeout(timer);
    };
  }, [mentionOpen, mentionQuery, selectedId, base]);

  function openNewConversation() {
    setShowNew(true);
    setNewTitle('');
    setNewCategory('General');
    setNewVisibility(defaultVisibility);
    setNewParticipants([]);
    setCreateError(null);
  }

  async function createConversation(event: FormEvent) {
    event.preventDefault();
    if (!base || creating || newTitle.trim().length < 3) return;
    setCreating(true);
    setCreateError(null);
    try {
      const created = await api<CollabConversationDetails>(`${base}/conversations`, {
        method: 'POST',
        body: JSON.stringify({
          title: newTitle.trim(),
          category: newCategory,
          visibility: newVisibility,
          participantMembershipIds: mode === 'lab' ? newParticipants : [],
        }),
      });
      setShowNew(false);
      list.refresh();
      onChanged?.();
      selectConversation(created.conversationId);
    } catch (err) {
      setCreateError(err);
    } finally {
      setCreating(false);
    }
  }

  async function toggleMute() {
    if (!base || !selectedId || !detail.data || threadBusy) return;
    setThreadBusy(true);
    setThreadError(null);
    try {
      await api(`${base}/conversations/${selectedId}/mute`, {
        method: 'POST',
        body: JSON.stringify({ muted: !detail.data.isMuted }),
      });
      detail.refresh();
      list.refresh();
    } catch (err) {
      setThreadError(err);
    } finally {
      setThreadBusy(false);
    }
  }

  async function toggleArchive() {
    if (!base || !selectedId || !detail.data || threadBusy) return;
    setThreadBusy(true);
    setThreadError(null);
    try {
      await api(`${base}/conversations/${selectedId}/${isArchived ? 'restore' : 'archive'}`, {
        method: 'POST',
      });
      detail.refresh();
      list.refresh();
      onChanged?.();
    } catch (err) {
      setThreadError(err);
    } finally {
      setThreadBusy(false);
    }
  }

  function replaceMessage(updated: CollabMessageView) {
    setMessages((prev) => prev.map((m) => (m.messageId === updated.messageId ? updated : m)));
  }

  async function saveEdit(messageId: string) {
    if (!base || !selectedId || savingEdit || !editBody.trim()) return;
    setSavingEdit(true);
    setEditError(null);
    try {
      const updated = await api<CollabMessageView>(
        `${base}/conversations/${selectedId}/messages/${messageId}`,
        { method: 'PATCH', body: JSON.stringify({ body: editBody }) },
      );
      replaceMessage(updated);
      setEditingId(null);
      setEditError(null);
    } catch (err) {
      setEditError(err);
    } finally {
      setSavingEdit(false);
    }
  }

  async function confirmWithdraw() {
    if (!base || !selectedId || !withdrawTarget || withdrawBusy) return;
    setWithdrawBusy(true);
    setWithdrawError(null);
    try {
      const updated = await api<CollabMessageView>(
        `${base}/conversations/${selectedId}/messages/${withdrawTarget.messageId}`,
        { method: 'DELETE' },
      );
      replaceMessage(updated);
      setWithdrawTarget(null);
      if (replyTarget?.messageId === updated.messageId) setReplyTarget(null);
    } catch (err) {
      setWithdrawError(err);
    } finally {
      setWithdrawBusy(false);
    }
  }

  async function confirmRemoveAttachment() {
    if (!base || !selectedId || !attachmentToRemove || removeAttachmentBusy) return;
    setRemoveAttachmentBusy(true);
    setThreadError(null);
    try {
      const updated = await api<CollabMessageView>(
        `${base}/conversations/${selectedId}/messages/${attachmentToRemove.message.messageId}/attachments/${attachmentToRemove.attachment.attachmentId}`,
        { method: 'DELETE' },
      );
      replaceMessage(updated);
      setAttachmentToRemove(null);
    } catch (err) {
      setThreadError(err);
      setAttachmentToRemove(null);
    } finally {
      setRemoveAttachmentBusy(false);
    }
  }

  async function toggleRevisions(messageId: string) {
    if (!base || !selectedId) return;
    if (revisionsFor?.messageId === messageId) {
      setRevisionsFor(null);
      return;
    }
    setRevisionsFor({ messageId, loading: true, error: null, items: [] });
    try {
      const items = await api<CollabRevisionView[]>(
        `${base}/conversations/${selectedId}/messages/${messageId}/revisions`,
      );
      setRevisionsFor((prev) => (prev?.messageId === messageId
        ? { messageId, loading: false, error: null, items } : prev));
    } catch (err) {
      setRevisionsFor((prev) => (prev?.messageId === messageId
        ? { messageId, loading: false, error: err, items: [] } : prev));
    }
  }

  async function downloadAttachment(message: CollabMessageView, attachment: CollabAttachmentView) {
    if (!base || !selectedId) return;
    setThreadError(null);
    try {
      const blob = await apiDownload(
        `${base}/conversations/${selectedId}/messages/${message.messageId}/attachments/${attachment.attachmentId}/download`,
      );
      if (isPreviewable(attachment.contentType)) {
        if (preview) URL.revokeObjectURL(preview.url);
        setPreview({
          url: URL.createObjectURL(blob),
          name: attachment.fileName,
          contentType: attachment.contentType,
        });
        return;
      }
      const url = URL.createObjectURL(blob);
      const anchorEl = document.createElement('a');
      anchorEl.href = url;
      anchorEl.download = attachment.fileName;
      document.body.appendChild(anchorEl);
      anchorEl.click();
      anchorEl.remove();
      window.setTimeout(() => URL.revokeObjectURL(url), 1500);
    } catch (err) {
      setThreadError(err);
    }
  }

  function handleBodyChange(e: ChangeEvent<HTMLTextAreaElement>) {
    const value = e.target.value;
    setBody(value);
    if (draftClientIdRef.current === null) draftClientIdRef.current = newClientId();
    const cursor = e.target.selectionStart ?? value.length;
    const trigger = findMentionTrigger(value, cursor);
    if (trigger) {
      setMentionOpen(true);
      setMentionQuery(trigger.query);
      setMentionStart(trigger.start);
      setMentionEnd(cursor);
    } else {
      setMentionOpen(false);
    }
  }

  function chooseMention(candidate: CollabMentionCandidate) {
    const replaced = insertMention(body, mentionStart, mentionEnd, candidate.displayName);
    setBody(replaced.text);
    setSelectedMentions((prev) => prev.some((m) => m.membershipId === candidate.membershipId)
      ? prev : [...prev, candidate]);
    setMentionOpen(false);
    if (draftClientIdRef.current === null) draftClientIdRef.current = newClientId();
    window.setTimeout(() => {
      textareaRef.current?.focus();
      textareaRef.current?.setSelectionRange(replaced.cursor, replaced.cursor);
    }, 0);
  }

  function handleComposerKeyDown(e: KeyboardEvent<HTMLTextAreaElement>) {
    if (!mentionOpen) return;
    if (e.key === 'ArrowDown') {
      e.preventDefault();
      if (mentionItems.length > 0) setMentionIndex((i) => (i + 1) % mentionItems.length);
    } else if (e.key === 'ArrowUp') {
      e.preventDefault();
      if (mentionItems.length > 0) setMentionIndex((i) => (i - 1 + mentionItems.length) % mentionItems.length);
    } else if ((e.key === 'Enter' || e.key === 'Tab') && mentionItems.length > 0) {
      e.preventDefault();
      chooseMention(mentionItems[Math.min(mentionIndex, mentionItems.length - 1)]);
    } else if (e.key === 'Escape') {
      setMentionOpen(false);
    }
  }

  async function handleFilesPicked(e: ChangeEvent<HTMLInputElement>) {
    const picked = Array.from(e.target.files ?? []);
    e.target.value = '';
    if (!base || picked.length === 0 || uploading || !composerAllowed) return;
    const remainingSlots = 5 - pendingFiles.length;
    if (remainingSlots <= 0) {
      setAttachmentError(new Error(tx(t.ccAttachmentTooMany, { max: 5 })));
      return;
    }
    const batch = picked.slice(0, remainingSlots);
    if (picked.length > remainingSlots) {
      setAttachmentError(new Error(tx(t.ccAttachmentTooMany, { max: 5 })));
    } else {
      setAttachmentError(null);
    }
    setUploading(true);
    const uploadedRows: PendingUpload[] = [];
    try {
      for (const file of batch) {
        const form = new FormData();
        form.append('file', file);
        try {
          const asset = mode === 'portal'
            ? await apiUpload<UploadedAsset>(`/portal/cases/${caseId}/files`, form)
            : await apiUpload<UploadedAsset>(`/orgs/${orgId}/files?caseId=${caseId}`, form);
          if (mode === 'lab' && currentVisibility === 'ClinicVisible') {
            if (!canShare) {
              setAttachmentError(new Error(t.ccShareFailed));
              continue;
            }
            try {
              await api(`/orgs/${orgId}/cases/${caseId}/assets/${asset.assetId}/portal-visibility`, {
                method: 'PUT',
                body: JSON.stringify({ visible: true }),
              });
            } catch {
              setAttachmentError(new Error(t.ccShareFailed));
              continue;
            }
          }
          uploadedRows.push({
            assetId: asset.assetId,
            fileName: asset.fileName,
            sizeBytes: asset.sizeBytes,
            version: asset.version ?? 1,
          });
        } catch (err) {
          setAttachmentError(err instanceof ApiError ? err : new Error(t.ccUploadFailed));
        }
      }
    } finally {
      if (uploadedRows.length > 0) {
        setPendingFiles((prev) => [...prev, ...uploadedRows].slice(0, 5));
      }
      setUploading(false);
    }
  }

  async function sendMessage(e: FormEvent) {
    e.preventDefault();
    if (!base || !selectedId || sending || uploading || !composerAllowed || !body.trim()) return;
    if (draftClientIdRef.current === null) draftClientIdRef.current = newClientId();
    setSending(true);
    setSendError(null);
    try {
      const created = await api<CollabMessageView>(
        `${base}/conversations/${selectedId}/messages`,
        {
          method: 'POST',
          body: JSON.stringify({
            body,
            parentMessageId: replyTarget?.messageId ?? null,
            clientMessageId: draftClientIdRef.current,
            attachmentAssetIds: pendingFiles.map((p) => p.assetId),
            mentionMembershipIds: selectedMentions.map((m) => m.membershipId),
          }),
        },
      );
      if (selectedRef.current !== selectedId) return;
      setMessages((prev) => mergeMessages(prev, [created]));
      setBody('');
      setReplyTarget(null);
      setPendingFiles([]);
      setSelectedMentions([]);
      setMentionOpen(false);
      setAttachmentError(null);
      draftClientIdRef.current = null;
      void markRead(selectedId, created.sequence);
      list.refresh();
      detail.refresh();
      onChanged?.();
      scrollToBottom();
    } catch (err) {
      // Keep composer text and the same clientMessageId so retries are idempotent.
      setSendError(err);
    } finally {
      setSending(false);
    }
  }

  function sideOfMessageLabel(message: CollabMessageView): string {
    return messageAuthorLabel(t, message);
  }

  const streamLabel = streamState === 'live'
    ? t.ccLive : streamState === 'connecting' ? t.ccConnecting : t.ccOffline;

  const categoryOptions = useMemo(() => [
    ['General', t.ccCatGeneral],
    ['PrescriptionClarification', t.ccCatPrescriptionClarification],
    ['Production', t.ccCatProduction],
    ['DesignFeedback', t.ccCatDesignFeedback],
    ['Quality', t.ccCatQuality],
    ['Delivery', t.ccCatDelivery],
  ] as [string, string][], [t]);

  return (
    <Section
      title={t.ccSectionTitle}
      hint={t.ccSectionHint}
      anchor={anchor}
      action={
        <div className="flex flex-wrap items-center gap-2">
          <span
            role="status"
            aria-live="polite"
            className={`inline-flex min-h-[32px] items-center gap-1.5 rounded-[var(--r-pill)] px-2.5 text-xs font-semibold ${
              streamState === 'live'
                ? 'bg-[var(--ok-soft)] text-[var(--ok)]'
                : streamState === 'connecting'
                  ? 'bg-[var(--info-soft)] text-[var(--info)]'
                  : 'bg-[var(--bg)] text-[var(--ink-2)]'
            }`}
          >
            <span
              aria-hidden
              className={`inline-block h-1.5 w-1.5 rounded-full bg-current ${streamState === 'live' ? 'motion-safe:animate-pulse' : ''}`}
            />
            {streamLabel}
          </span>
          {streamState === 'offline' ? (
            <button
              type="button"
              onClick={() => { setStreamRetry((n) => n + 1); syncRef.current(); }}
              className="inline-flex min-h-[44px] items-center rounded-[var(--r-sm)] border border-[var(--warn)] bg-[var(--warn-soft)] px-3 text-xs font-semibold text-[var(--warn)]"
            >
              {t.ccRetry}
            </button>
          ) : null}
          <button
            type="button"
            onClick={() => syncRef.current()}
            className="inline-flex min-h-[44px] items-center gap-1.5 rounded-[var(--r-sm)] border border-[var(--border-strong)] bg-[var(--surface)] px-3 text-sm font-medium"
          >
            <RefreshCw className="h-4 w-4" aria-hidden />
            {t.ccRefresh}
          </button>
        </div>
      }
    >
      <div className="sr-only" role="status" aria-live="polite">{announcement}</div>
      <div className="grid min-w-0 gap-3 lg:grid-cols-[minmax(0,340px)_minmax(0,1fr)]">
        <div className={`${selectedId ? 'hidden lg:block' : 'block'} min-w-0`}>
          <div className="mb-2 flex flex-wrap items-center gap-2">
            <div className="relative min-w-0 flex-1 basis-[12rem]">
              <Search aria-hidden className="pointer-events-none absolute inset-y-0 start-3 my-auto h-4 w-4 st-faint" />
              <TextInput
                value={searchInput}
                onChange={(e) => setSearchInput(e.target.value)}
                placeholder={t.ccSearchPh}
                aria-label={t.ccSearchLabel}
                maxLength={200}
                className="ps-9"
              />
            </div>
            {canCreate ? (
              <Button type="button" onClick={() => (showNew ? setShowNew(false) : openNewConversation())}>
                <Plus className="h-4 w-4" aria-hidden />
                {t.ccNewConversation}
              </Button>
            ) : null}
          </div>
          <div className="mb-3 grid min-w-0 gap-2 sm:grid-cols-3">
            <label className="min-w-0">
              <span className="mb-1 block text-xs font-semibold st-mute">{t.ccCategoryLabel}</span>
              <Select value={category} onChange={(e) => setCategory(e.target.value)} aria-label={t.ccCategoryLabel}>
                <option value="">{t.ccAllCategories}</option>
                {categoryOptions.map(([value, label]) => <option key={value} value={value}>{label}</option>)}
              </Select>
            </label>
            {mode === 'lab' ? (
              <label className="min-w-0">
                <span className="mb-1 block text-xs font-semibold st-mute">{t.ccVisibilityFilter}</span>
                <Select value={visibilityFilter} onChange={(e) => setVisibilityFilter(e.target.value)} aria-label={t.ccVisibilityFilter}>
                  <option value="">{t.ccVisibilityAll}</option>
                  {canInternal ? <option value="Internal">{t.ccVisInternal}</option> : null}
                  {canClinicVisible ? <option value="ClinicVisible">{t.ccVisClinicVisible}</option> : null}
                </Select>
              </label>
            ) : null}
            <label className="min-w-0">
              <span className="mb-1 block text-xs font-semibold st-mute">{t.ccStatusFilter}</span>
              <Select value={statusFilter} onChange={(e) => setStatusFilter(e.target.value as StatusFilter)} aria-label={t.ccStatusFilter}>
                <option value="open">{t.ccStatusOpen}</option>
                <option value="archived">{t.ccStatusArchived}</option>
                <option value="all">{t.ccStatusAll}</option>
              </Select>
            </label>
          </div>

          {showNew && canCreate ? (
            <form onSubmit={(e) => void createConversation(e)} className="mb-3 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
              <div className="mb-2 flex items-center justify-between gap-2">
                <h3 className="text-sm font-bold">{t.ccCreateTitle}</h3>
                <button
                  type="button"
                  onClick={() => setShowNew(false)}
                  className="inline-flex min-h-[44px] items-center px-1 text-xs font-semibold underline decoration-dotted underline-offset-2 st-mute"
                >
                  {t.ccCancel}
                </button>
              </div>
              {createError ? <div className="mb-2"><ErrorBox error={createError} /></div> : null}
              <Field label={t.ccTitleLabel}>
                <TextInput
                  value={newTitle}
                  onChange={(e) => setNewTitle(e.target.value)}
                  placeholder={t.ccTitlePh}
                  maxLength={200}
                  aria-label={t.ccTitleLabel}
                />
              </Field>
              <div className="mt-2">
                <Field label={t.ccCategoryField}>
                  <Select value={newCategory} onChange={(e) => setNewCategory(e.target.value)} aria-label={t.ccCategoryField}>
                    {categoryOptions.map(([value, label]) => <option key={value} value={value}>{label}</option>)}
                  </Select>
                </Field>
              </div>
              {mode === 'lab' && visibilityOptions.length > 1 ? (
                <fieldset className="mt-2">
                  <legend className="mb-1.5 text-[0.8125rem] font-semibold">{t.ccNewVisibility}</legend>
                  <div className="grid gap-2">
                    {visibilityOptions.map((option) => (
                      <label
                        key={option}
                        className={`flex min-h-[44px] cursor-pointer items-start gap-2 rounded-[var(--r-sm)] border p-2.5 text-sm ${
                          newVisibility === option
                            ? 'border-[var(--accent)] bg-[var(--accent-soft)]'
                            : 'border-[var(--border)] bg-[var(--surface)]'
                        }`}
                      >
                        <input
                          type="radio"
                          name="collab-visibility"
                          className="mt-1 h-4 w-4"
                          checked={newVisibility === option}
                          onChange={() => {
                            setNewVisibility(option);
                            setNewParticipants([]);
                          }}
                        />
                        <span className="min-w-0">
                          <span className="flex items-center gap-1.5 font-semibold">
                            {option === 'Internal'
                              ? <Lock className="h-4 w-4" aria-hidden />
                              : <Users className="h-4 w-4" aria-hidden />}
                            {visibilityLabel(t, option)}
                          </span>
                          <span className="mt-0.5 block text-xs st-mute">
                            {option === 'Internal' ? t.ccNewVisibilityInternalHint : t.ccNewVisibilityClinicHint}
                          </span>
                        </span>
                      </label>
                    ))}
                  </div>
                </fieldset>
              ) : (
                <p className="mt-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] p-2.5 text-xs st-mute">
                  {t.ccVisClinicVisible} — {t.ccNewVisibilityClinicHint}
                </p>
              )}
              {mode === 'lab' ? (
                <div className="mt-2">
                  <p className="mb-1 text-[0.8125rem] font-semibold">{t.ccParticipantsLabel}</p>
                  <p className="mb-2 text-xs st-mute">{t.ccParticipantsHint}</p>
                  {eligible.loading ? <Skeleton lines={2} /> : eligible.error ? (
                    <ErrorBox error={eligible.error} onRetry={eligible.refresh} />
                  ) : (eligible.data ?? []).length === 0 ? (
                    <p className="text-xs st-faint">{t.ccNoEligibleParticipants}</p>
                  ) : (
                    <ul className="flex max-h-40 flex-col gap-1 overflow-y-auto rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] p-1">
                      {(eligible.data ?? []).map((p) => (
                        <li key={p.membershipId}>
                          <label className="flex min-h-[44px] cursor-pointer items-center gap-2 rounded-[var(--r-xs)] px-2 text-sm">
                            <input
                              type="checkbox"
                              className="h-4 w-4"
                              checked={newParticipants.includes(p.membershipId)}
                              onChange={(e) => setNewParticipants((prev) => e.target.checked
                                ? [...prev, p.membershipId] : prev.filter((id) => id !== p.membershipId))}
                            />
                            <span className="min-w-0 truncate">{p.displayName}</span>
                            <Pill tone="mute">{sideLabel(t, p.side)}</Pill>
                          </label>
                        </li>
                      ))}
                    </ul>
                  )}
                </div>
              ) : null}
              <div className="mt-3">
                <Button type="submit" disabled={creating || newTitle.trim().length < 3}>
                  {creating ? t.ccCreating : t.ccCreate}
                </Button>
              </div>
            </form>
          ) : null}

          {list.loading && !list.data ? <Skeleton lines={4} /> : null}
          {list.error && !list.data ? <ErrorBox error={list.error} onRetry={list.refresh} /> : null}
          {list.data && list.data.items.length === 0 ? (
            <Empty title={t.ccEmptyList}>{t.ccEmptyListHint}</Empty>
          ) : null}
          {list.data && list.data.items.length > 0 ? (
            <ul className="flex max-h-[65vh] flex-col gap-2 overflow-y-auto pe-1" aria-label={t.ccConversationListLabel}>
              {list.data.items.map((c) => <ConversationRow key={c.conversationId} item={c}
                active={selectedId === c.conversationId} lang={lang} onSelect={() => selectConversation(c.conversationId)} />)}
            </ul>
          ) : null}
        </div>

        <div className={`${selectedId ? 'block' : 'hidden lg:block'} min-w-0`}>
          {!selectedId ? (
            <div className="flex h-full min-h-[180px] items-center justify-center rounded-[var(--r-md)] border border-dashed border-[var(--border)] bg-[var(--surface-tint)] p-6 text-center">
              <Empty title={t.ccSelectConversation}>{t.ccSelectConversationHint}</Empty>
            </div>
          ) : (
            <div className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)]">
              <div className="flex flex-wrap items-start justify-between gap-2 border-b border-[var(--border)] p-3">
                {detail.error ? (
                  <div className="w-full"><ErrorBox error={detail.error} onRetry={detail.refresh} /></div>
                ) : null}
                <div className="flex min-w-0 flex-1 flex-col gap-2 sm:flex-row sm:items-start">
                  <button
                    type="button"
                    onClick={() => selectConversation(null)}
                    className="inline-flex min-h-[44px] shrink-0 items-center gap-1 self-start rounded-[var(--r-sm)] border border-[var(--border)] px-2.5 text-xs font-semibold lg:hidden"
                  >
                    <ChevronLeft className="h-4 w-4 rtl:rotate-180" aria-hidden />
                    {t.ccBackToList}
                  </button>
                  <div className="min-w-0">
                    <h3 className="break-words text-base font-bold" dir="auto">
                      {detail.data?.title ?? t.ccLoading}
                    </h3>
                    <div className="mt-1 flex flex-wrap items-center gap-1.5">
                      <Pill tone={currentVisibility === 'Internal' ? 'warn' : 'info'}>
                        {currentVisibility === 'Internal'
                          ? <Lock className="me-1 inline h-3 w-3" aria-hidden />
                          : <Users className="me-1 inline h-3 w-3" aria-hidden />}
                        {visibilityLabel(t, currentVisibility)}
                      </Pill>
                      <Pill tone="mute">{categoryLabel(t, detail.data?.category ?? 'General')}</Pill>
                      {isArchived ? <Pill tone="warn">{t.ccArchived}</Pill> : null}
                      {detail.data?.isMuted ? <Pill tone="mute">{t.ccMuted}</Pill> : null}
                    </div>
                  </div>
                </div>
                <div className="flex flex-wrap items-center gap-1.5">
                  <button
                    type="button"
                    onClick={() => setShowParticipants((v) => !v)}
                    disabled={!detail.data}
                    aria-expanded={showParticipants}
                    className="inline-flex min-h-[44px] items-center gap-1 rounded-[var(--r-sm)] border border-[var(--border)] px-3 text-xs font-semibold"
                  >
                    <Users className="h-4 w-4" aria-hidden />
                    {tx(t.ccParticipantCount, { n: detail.data?.participants.length ?? 0 })}
                    <ChevronDown className={`h-3.5 w-3.5 transition-transform ${showParticipants ? 'rotate-180' : ''}`} aria-hidden />
                  </button>
                  {detail.data ? (
                    <button
                      type="button"
                      onClick={() => void toggleMute()}
                      disabled={threadBusy}
                      className="inline-flex min-h-[44px] items-center gap-1 rounded-[var(--r-sm)] border border-[var(--border)] px-3 text-xs font-semibold"
                    >
                      {detail.data.isMuted ? <Bell className="h-4 w-4" aria-hidden /> : <BellOff className="h-4 w-4" aria-hidden />}
                      {detail.data.isMuted ? t.ccUnmute : t.ccMute}
                    </button>
                  ) : null}
                  {detail.data?.canArchive && canWrite ? (
                    <button
                      type="button"
                      onClick={() => void toggleArchive()}
                      disabled={threadBusy}
                      className="inline-flex min-h-[44px] items-center gap-1 rounded-[var(--r-sm)] border border-[var(--border)] px-3 text-xs font-semibold"
                    >
                      {isArchived ? <RotateCcw className="h-4 w-4" aria-hidden /> : <Archive className="h-4 w-4" aria-hidden />}
                      {isArchived ? t.ccRestore : t.ccArchive}
                    </button>
                  ) : null}
                </div>
              </div>

              <div className="p-3">
                <div
                  className={`mb-3 flex items-start gap-2 rounded-[var(--r-sm)] border px-3 py-2.5 text-xs leading-5 ${
                    currentVisibility === 'Internal'
                      ? 'border-[var(--warn)] bg-[var(--warn-soft)] text-[var(--ink)]'
                      : 'border-[var(--info)] bg-[var(--info-soft)] text-[var(--ink)]'
                  }`}
                  role="note"
                >
                  {currentVisibility === 'Internal'
                    ? <Lock className="mt-0.5 h-4 w-4 shrink-0" aria-hidden />
                    : <Users className="mt-0.5 h-4 w-4 shrink-0" aria-hidden />}
                  <span className="min-w-0">
                    <strong className="block">{visibilityLabel(t, currentVisibility)}</strong>
                    {currentVisibility === 'Internal' ? t.ccInternalBanner : t.ccClinicBanner}
                  </span>
                </div>

                {showParticipants && detail.data ? (
                  <div className="mb-3 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
                    <p className="mb-2 text-xs font-bold">{t.ccParticipantsTitle}</p>
                    <ul className="flex flex-wrap gap-1.5">
                      {detail.data.participants.map((p) => (
                        <li key={`${p.side}-${p.role}-${p.displayName ?? ''}-${p.joinedAtUtc}`}>
                          <Pill tone={p.isMine ? 'info' : 'mute'}>
                            {p.isMine ? t.ccYou : (p.displayName ?? sideLabel(t, p.side))}
                            {' · '}
                            {p.role === 'Owner' ? t.ccRoleOwner : t.ccRoleMember}
                            {p.side === 'Clinic' ? ` · ${t.ccSideClinic}` : ''}
                          </Pill>
                        </li>
                      ))}
                    </ul>
                    <p className="mt-2 text-xs st-mute">{partitionLabel(t, detail.data.participants.length)}</p>
                  </div>
                ) : null}

                {threadError ? <div className="mb-2"><ErrorBox error={threadError} onRetry={() => syncRef.current()} /></div> : null}
                {messagesError ? (
                  <ErrorBox error={messagesError} onRetry={() => selectedId && void loadLatest(selectedId)} />
                ) : null}

                {messagesLoading ? <Skeleton lines={4} /> : null}

                {!messagesLoading && messages.length > 0 ? (
                  <div
                    role="log"
                    aria-label={t.ccMessageListLabel}
                    className="max-h-[60vh] min-w-0 overflow-y-auto rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-2.5"
                  >
                    {hasOlder ? (
                      <div className="mb-2 flex justify-center">
                        <button
                          type="button"
                          onClick={() => void loadOlder()}
                          disabled={loadingOlder}
                          className="inline-flex min-h-[44px] items-center gap-1 rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface)] px-3 text-xs font-semibold"
                        >
                          {loadingOlder ? t.ccLoadingOlder : t.ccLoadOlder}
                        </button>
                      </div>
                    ) : null}
                    <ul className="flex min-w-0 flex-col gap-2">
                      {messages.map((m, index) => {
                        const showDay = index === 0 || dayKey(messages[index - 1].createdAtUtc) !== dayKey(m.createdAtUtc);
                        const withdrawn = m.status === 'Withdrawn';
                        return (
                          <Fragment key={m.messageId}>
                            {showDay ? (
                              <li className="my-1 flex items-center gap-2 text-[11px] font-semibold st-faint">
                                <span aria-hidden className="h-px flex-1 bg-[var(--border)]" />
                                <span dir="auto">{formatDate(m.createdAtUtc, lang)}</span>
                                <span aria-hidden className="h-px flex-1 bg-[var(--border)]" />
                              </li>
                            ) : null}
                            <li className={`flex min-w-0 flex-col ${m.isMine ? 'items-end' : 'items-start'}`}>
                              <article
                                aria-label={`${sideOfMessageLabel(m)} — ${formatDateTime(m.createdAtUtc, lang)}`}
                                className={`max-w-[94%] min-w-0 rounded-[var(--r-md)] px-3 py-2.5 text-sm shadow-[var(--shadow-1)] ${
                                  withdrawn
                                    ? 'border border-dashed border-[var(--border-strong)] bg-[var(--surface)] text-[var(--ink-2)]'
                                    : m.isMine
                                      ? 'bg-[var(--accent-soft)] text-[var(--ink)]'
                                      : 'border border-[var(--border)] bg-[var(--surface)] text-[var(--ink)]'
                                } ${m.mentionedMe && !m.isMine ? 'ring-2 ring-[var(--accent)]' : ''}`}
                              >
                                <header className="mb-1 flex flex-wrap items-center gap-x-2 gap-y-1 text-[11px]">
                                  <span className="font-bold">{sideOfMessageLabel(m)}</span>
                                  <span className="st-mute">{sideLabel(t, m.authorSide)}</span>
                                  <span className="tnum st-faint" dir="ltr">{formatDateTime(m.createdAtUtc, lang)}</span>
                                  {m.isEdited && !withdrawn ? <span className="st-faint">· {t.ccEdited}</span> : null}
                                  {m.mentionedMe && !m.isMine ? <Pill tone="info">{t.ccMentionedYou}</Pill> : null}
                                  {m.visibility === 'Internal' ? (
                                    <span className="inline-flex items-center gap-1 rounded-[var(--r-pill)] border border-[var(--warn)] px-2 py-0.5 text-[10px] font-semibold">
                                      <Lock className="h-3 w-3" aria-hidden />
                                      {t.ccVisInternal}
                                    </span>
                                  ) : null}
                                </header>

                                {withdrawn ? (
                                  <p className="italic st-mute">{t.ccWithdrawnMessage}</p>
                                ) : (
                                  <>
                                    {m.parentMessageId ? (
                                      <div className="mb-1.5 border-s-2 border-[var(--border-strong)] ps-2 text-xs st-mute">
                                        <span className="font-semibold">
                                          {m.isMine ? '' : ''}
                                          {parentAuthorLabel(t, m)}:
                                        </span>{' '}
                                        <span className="break-words" dir="auto">
                                          {m.parentPreview ?? t.ccWithdrawnMessage}
                                        </span>
                                      </div>
                                    ) : null}
                                    {editingId === m.messageId ? (
                                      <div className="min-w-0">
                                        <label className="block">
                                          <span className="sr-only">{t.ccEditMessageLabel}</span>
                                          <TextArea
                                            value={editBody}
                                            onChange={(e) => setEditBody(e.target.value)}
                                            maxLength={4000}
                                            aria-label={t.ccEditMessageLabel}
                                          />
                                        </label>
                                        {editError ? <div className="mt-1.5"><ErrorBox error={editError} /></div> : null}
                                        <div className="mt-2 flex flex-wrap gap-1.5">
                                          <Button type="button" disabled={savingEdit || !editBody.trim()}
                                            onClick={() => void saveEdit(m.messageId)}>
                                            {savingEdit ? t.ccSaving : t.ccSaveEdit}
                                          </Button>
                                          <button
                                            type="button"
                                            onClick={() => { setEditingId(null); setEditError(null); }}
                                            disabled={savingEdit}
                                            className="inline-flex min-h-[44px] items-center rounded-[var(--r-sm)] border border-[var(--border)] px-3 text-xs font-semibold"
                                          >
                                            {t.ccCancel}
                                          </button>
                                        </div>
                                      </div>
                                    ) : (
                                      <p className="whitespace-pre-wrap break-words text-sm leading-6" dir="auto">{m.body}</p>
                                    )}
                                  </>
                                )}

                                {m.attachments.length > 0 ? (
                                  <ul aria-label={t.ccAttachmentsLabel} className="mt-2 flex min-w-0 flex-col gap-1.5">
                                    {m.attachments.map((att) => (
                                      <li key={att.attachmentId} className="flex min-w-0 items-center gap-1.5 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-2 py-1">
                                        {att.available ? (
                                          <button
                                            type="button"
                                            onClick={() => void downloadAttachment(m, att)}
                                            title={tx(t.ccDownloadAttachment, { name: att.fileName })}
                                            className="flex min-h-[44px] min-w-0 flex-1 items-center gap-2 text-start text-xs font-semibold"
                                          >
                                            <Download className="h-4 w-4 shrink-0" aria-hidden />
                                            <span className="min-w-0 flex-1 truncate" dir="auto">{att.fileName}</span>
                                            <span className="tnum shrink-0 st-faint">{formatFileSize(att.sizeBytes, lang)}</span>
                                          </button>
                                        ) : (
                                          <div className="flex min-h-[44px] min-w-0 flex-1 items-center gap-2 text-xs st-mute">
                                            <FileText className="h-4 w-4 shrink-0" aria-hidden />
                                            <span className="min-w-0 flex-1 truncate line-through" dir="auto">{att.fileName}</span>
                                            <span className="shrink-0">{t.ccAttachmentUnavailable}</span>
                                          </div>
                                        )}
                                        {att.canRemove && !withdrawn ? (
                                          <button
                                            type="button"
                                            onClick={() => setAttachmentToRemove({ message: m, attachment: att })}
                                            aria-label={tx(t.ccRemoveAttachment, { name: att.fileName })}
                                            className="inline-flex min-h-[44px] min-w-[44px] shrink-0 items-center justify-center rounded-[var(--r-sm)] st-mute hover:text-[var(--err)]"
                                          >
                                            <X className="h-4 w-4" aria-hidden />
                                          </button>
                                        ) : null}
                                      </li>
                                    ))}
                                  </ul>
                                ) : null}

                                {!withdrawn && (composerAllowed || (m.mentionedMe && m.mentions.length > 0)) ? (
                                  <div className="mt-2 flex flex-wrap items-center gap-1">
                                    {composerAllowed ? (
                                      <button
                                        type="button"
                                        onClick={() => {
                                          setReplyTarget({
                                            messageId: m.messageId,
                                            authorLabel: sideOfMessageLabel(m),
                                            preview: m.body.slice(0, 120),
                                          });
                                          textareaRef.current?.focus();
                                        }}
                                        className="inline-flex min-h-[44px] items-center gap-1 rounded-[var(--r-sm)] px-2 text-xs font-semibold st-mute hover:text-[var(--ink)]"
                                      >
                                        <Reply className="h-3.5 w-3.5 rtl:rotate-180" aria-hidden />
                                        {t.ccReply}
                                      </button>
                                    ) : null}
                                    {m.canEdit && composerAllowed ? (
                                      <button
                                        type="button"
                                        onClick={() => {
                                          setEditingId(m.messageId);
                                          setEditBody(m.body);
                                          setEditError(null);
                                        }}
                                        className="inline-flex min-h-[44px] items-center gap-1 rounded-[var(--r-sm)] px-2 text-xs font-semibold st-mute hover:text-[var(--ink)]"
                                      >
                                        <Pencil className="h-3.5 w-3.5" aria-hidden />
                                        {t.ccEdit}
                                      </button>
                                    ) : null}
                                    {m.canWithdraw && composerAllowed ? (
                                      <button
                                        type="button"
                                        onClick={() => { setWithdrawTarget(m); setWithdrawError(null); }}
                                        className="inline-flex min-h-[44px] items-center gap-1 rounded-[var(--r-sm)] px-2 text-xs font-semibold st-mute hover:text-[var(--err)]"
                                      >
                                        <Trash2 className="h-3.5 w-3.5" aria-hidden />
                                        {t.ccWithdraw}
                                      </button>
                                    ) : null}
                                    {m.isEdited ? (
                                      <button
                                        type="button"
                                        onClick={() => void toggleRevisions(m.messageId)}
                                        aria-expanded={revisionsFor?.messageId === m.messageId}
                                        className="inline-flex min-h-[44px] items-center gap-1 rounded-[var(--r-sm)] px-2 text-xs font-semibold st-mute hover:text-[var(--ink)]"
                                      >
                                        <History className="h-3.5 w-3.5" aria-hidden />
                                        {t.ccRevisions}
                                      </button>
                                    ) : null}
                                  </div>
                                ) : null}

                                {revisionsFor?.messageId === m.messageId ? (
                                  <div className="mt-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] p-2.5 text-xs">
                                    <p className="mb-1.5 font-bold">{t.ccRevisionsTitle}</p>
                                    {revisionsFor.loading ? <Skeleton lines={2} /> : null}
                                    {revisionsFor.error ? <ErrorBox error={revisionsFor.error} /> : null}
                                    {!revisionsFor.loading && !revisionsFor.error && revisionsFor.items.length === 0 ? (
                                      <p className="st-mute">{t.ccNoRevisions}</p>
                                    ) : null}
                                    <ol className="flex flex-col gap-2">
                                      {revisionsFor.items.map((rev) => (
                                        <li key={rev.revisionId} className="rounded-[var(--r-xs)] border border-[var(--border)] bg-[var(--surface-tint)] p-2">
                                          <p className="flex flex-wrap items-center gap-1.5 st-mute">
                                            <span className="font-semibold">{tx(t.ccRevisionItem, { n: rev.revisionNumber })}</span>
                                            <span>{rev.editorDisplayName ?? sideLabel(t, rev.editorSide)}</span>
                                            <span className="tnum" dir="ltr">{formatDateTime(rev.editedAtUtc, lang)}</span>
                                          </p>
                                          <p className="mt-1 whitespace-pre-wrap break-words" dir="auto">{rev.previousBody}</p>
                                        </li>
                                      ))}
                                    </ol>
                                  </div>
                                ) : null}
                              </article>
                            </li>
                          </Fragment>
                        );
                      })}
                    </ul>
                    <div ref={bottomRef} />
                  </div>
                ) : null}

                {!messagesLoading && !messagesError && messages.length === 0 ? (
                  <Empty title={t.ccNoMessages}>{t.ccNoMessagesHint}</Empty>
                ) : null}

                {isArchived ? (
                  <p role="status" className="mt-3 rounded-[var(--r-sm)] border border-[var(--warn)] bg-[var(--warn-soft)] px-3 py-2.5 text-xs text-[var(--ink)]">
                    {t.ccArchivedNotice}
                  </p>
                ) : null}
                {!isArchived && detail.data && !detail.data.canWrite && canWrite ? (
                  <p role="status" className="mt-3 text-xs st-mute">{t.ccReadOnlyNotice}</p>
                ) : null}
                {!isArchived && !canWrite ? (
                  <p role="status" className="mt-3 text-xs st-mute">{t.ccReadOnlyNotice}</p>
                ) : null}

                {composerAllowed ? (
                  <form onSubmit={(e) => void sendMessage(e)} className="mt-3 min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
                    <div className={`mb-2 flex items-start gap-2 rounded-[var(--r-sm)] border px-3 py-2 text-xs ${
                      currentVisibility === 'Internal'
                        ? 'border-[var(--warn)] bg-[var(--warn-soft)]'
                        : 'border-[var(--info)] bg-[var(--info-soft)]'
                    }`} role="status">
                      {currentVisibility === 'Internal'
                        ? <Lock className="mt-0.5 h-4 w-4 shrink-0" aria-hidden />
                        : <Users className="mt-0.5 h-4 w-4 shrink-0" aria-hidden />}
                      <span className="min-w-0">
                        <strong className="block">
                          {t.ccComposerAudience}: {currentVisibility === 'Internal'
                            ? t.ccComposerAudienceInternal : t.ccComposerAudienceClinic}
                        </strong>
                        {currentVisibility === 'Internal'
                          ? t.ccComposerAudienceInternalHint : t.ccComposerAudienceClinicHint}
                      </span>
                    </div>

                    {replyTarget ? (
                      <div className="mb-2 flex items-start justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-2.5 py-2 text-xs">
                        <div className="min-w-0">
                          <p className="font-semibold">{tx(t.ccReplyingTo, { name: replyTarget.authorLabel })}</p>
                          <p className="mt-0.5 truncate st-mute" dir="auto">{replyTarget.preview}</p>
                        </div>
                        <button
                          type="button"
                          onClick={() => setReplyTarget(null)}
                          aria-label={t.ccCancelReply}
                          className="inline-flex min-h-[44px] min-w-[44px] shrink-0 items-center justify-center rounded-[var(--r-sm)]"
                        >
                          <X className="h-4 w-4" aria-hidden />
                        </button>
                      </div>
                    ) : null}

                    {selectedMentions.length > 0 ? (
                      <ul aria-label={t.ccMentionsLabel} className="mb-2 flex flex-wrap gap-1.5">
                        {selectedMentions.map((m) => (
                          <li key={m.membershipId}>
                            <button
                              type="button"
                              onClick={() => setSelectedMentions((prev) => prev.filter((x) => x.membershipId !== m.membershipId))}
                              aria-label={tx(t.ccRemoveMention, { name: m.displayName })}
                              className="inline-flex min-h-[44px] items-center gap-1 rounded-[var(--r-pill)] border border-[var(--accent)] bg-[var(--accent-soft)] px-3 text-xs font-semibold"
                            >
                              @{m.displayName}
                              <X className="h-3.5 w-3.5" aria-hidden />
                            </button>
                          </li>
                        ))}
                      </ul>
                    ) : null}

                    {pendingFiles.length > 0 ? (
                      <ul aria-label={t.ccAttachmentsLabel} className="mb-2 flex flex-wrap gap-1.5">
                        {pendingFiles.map((p) => (
                          <li key={p.assetId}>
                            <span className="inline-flex min-h-[44px] items-center gap-1.5 rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface)] px-3 text-xs">
                              <Paperclip className="h-3.5 w-3.5" aria-hidden />
                              <span className="max-w-[12rem] truncate" dir="auto">{p.fileName}</span>
                              <span className="tnum st-faint">{formatFileSize(p.sizeBytes, lang)}</span>
                              <button
                                type="button"
                                onClick={() => setPendingFiles((prev) => prev.filter((x) => x.assetId !== p.assetId))}
                                aria-label={tx(t.ccRemoveAttachment, { name: p.fileName })}
                                className="inline-flex min-h-[44px] min-w-[44px] items-center justify-center rounded-full"
                              >
                                <X className="h-3.5 w-3.5" aria-hidden />
                              </button>
                            </span>
                          </li>
                        ))}
                      </ul>
                    ) : null}

                    <label className="block min-w-0">
                      <span className="sr-only">{t.ccComposerLabel}</span>
                      <TextArea
                        ref={textareaRef}
                        value={body}
                        onChange={handleBodyChange}
                        onKeyDown={handleComposerKeyDown}
                        placeholder={t.ccComposerPh}
                        aria-label={t.ccComposerLabel}
                        maxLength={4000}
                        rows={3}
                        className="min-h-[96px] w-full"
                      />
                    </label>
                    <p className="mt-1 text-[11px] st-faint">{t.ccMentionHint}</p>

                    {mentionOpen ? (
                      <div className="mt-1.5 rounded-[var(--r-sm)] border border-[var(--border-strong)] bg-[var(--surface)] p-1 shadow-[var(--shadow-1)]">
                        <p className="px-2 py-1 text-[11px] font-bold st-mute">{t.ccMentionCandidatesLabel}</p>
                        {mentionLoading ? (
                          <p role="status" className="px-2 py-2 text-xs st-mute">{t.ccMentionLoading}</p>
                        ) : mentionError ? (
                          <div className="p-1"><ErrorBox error={mentionError} /></div>
                        ) : mentionItems.length === 0 ? (
                          <p role="status" className="px-2 py-2 text-xs st-mute">{t.ccMentionNone}</p>
                        ) : (
                          <ul role="listbox" aria-label={t.ccMentionCandidatesLabel} className="flex max-h-44 flex-col overflow-y-auto">
                            {mentionItems.map((c, idx) => (
                              <li key={c.membershipId} role="option" aria-selected={idx === mentionIndex}>
                                <button
                                  type="button"
                                  onMouseDown={(e) => e.preventDefault()}
                                  onClick={() => chooseMention(c)}
                                  onMouseEnter={() => setMentionIndex(idx)}
                                  className={`flex min-h-[44px] w-full items-center justify-between gap-2 rounded-[var(--r-xs)] px-2 text-start text-sm ${
                                    idx === mentionIndex ? 'bg-[var(--accent-soft)]' : 'hover:bg-[var(--surface-tint)]'
                                  }`}
                                >
                                  <span className="min-w-0 truncate">{c.displayName}</span>
                                  <Pill tone="mute">{sideLabel(t, c.side)}</Pill>
                                </button>
                              </li>
                            ))}
                          </ul>
                        )}
                      </div>
                    ) : null}

                    {attachmentError ? <div className="mt-2"><ErrorBox error={attachmentError} /></div> : null}
                    {sendError ? (
                      <div className="mt-2">
                        <ErrorBox error={sendError} />
                        <p className="mt-1 text-xs st-warn">{t.ccMessageFailedHint}</p>
                      </div>
                    ) : null}

                    <div className="mt-2 flex flex-wrap items-center justify-between gap-2">
                      <div className="flex min-w-0 flex-wrap items-center gap-2">
                        {canUpload ? (
                          <label className={`inline-flex min-h-[44px] cursor-pointer items-center gap-1.5 rounded-[var(--r-sm)] border border-[var(--border-strong)] bg-[var(--surface)] px-3 text-sm font-medium ${uploading ? 'opacity-60' : ''}`}>
                            <Paperclip className="h-4 w-4" aria-hidden />
                            {uploading ? t.ccAttaching : t.ccAttach}
                            <input
                              type="file"
                              multiple
                              className="sr-only"
                              disabled={uploading || !composerAllowed}
                              onChange={(e) => void handleFilesPicked(e)}
                              accept=".pdf,.png,.jpg,.jpeg,.stl,.obj,.ply"
                            />
                          </label>
                        ) : null}
                        <span className="tnum text-[11px] st-faint" dir="ltr">{formatCount(body.length, lang)} / 4000</span>
                      </div>
                      <Button type="submit" disabled={sending || uploading || !body.trim()}>
                        <Send className="h-4 w-4 rtl:-scale-x-100" aria-hidden />
                        {sending ? t.ccSending : t.ccSend}
                      </Button>
                    </div>
                  </form>
                ) : null}
              </div>
            </div>
          )}
        </div>
      </div>

      {withdrawTarget ? (
        <ConfirmDialog
          title={t.ccWithdrawTitle}
          body={
            <div>
              <p>{t.ccWithdrawBody}</p>
              {withdrawError ? <div className="mt-2"><ErrorBox error={withdrawError} /></div> : null}
            </div>
          }
          confirmLabel={t.ccWithdrawConfirm}
          cancelLabel={t.ccCancel}
          busy={withdrawBusy}
          onConfirm={() => void confirmWithdraw()}
          onCancel={() => { if (!withdrawBusy) { setWithdrawTarget(null); setWithdrawError(null); } }}
        />
      ) : null}
      {attachmentToRemove ? (
        <ConfirmDialog
          title={tx(t.ccRemoveAttachment, { name: attachmentToRemove.attachment.fileName })}
          body={<p>{t.ccRemoveAttachmentBody}</p>}
          confirmLabel={t.ccRemoveFileButton}
          cancelLabel={t.ccCancel}
          busy={removeAttachmentBusy}
          onConfirm={() => void confirmRemoveAttachment()}
          onCancel={() => { if (!removeAttachmentBusy) setAttachmentToRemove(null); }}
        />
      ) : null}
      {preview ? (
        <FilePreviewDialog
          file={preview}
          onClose={() => {
            URL.revokeObjectURL(preview.url);
            setPreview(null);
          }}
        />
      ) : null}
    </Section>
  );
}

function ConversationRow({
  item, active, lang, onSelect,
}: {
  item: CollabConversationSummary; active: boolean; lang: Lang; onSelect: () => void;
}) {
  const { t } = useLang();
  const internal = item.visibility === 'Internal';
  return (
    <li>
      <button
        type="button"
        onClick={onSelect}
        aria-current={active ? 'true' : undefined}
        className={`block min-h-[64px] w-full min-w-0 overflow-hidden rounded-[var(--r-md)] border px-3 py-2.5 text-start transition-colors ${
          active
            ? 'border-[var(--accent)] bg-[var(--accent-soft)] shadow-[var(--shadow-1)]'
            : 'border-[var(--border)] bg-[var(--surface)] hover:border-[var(--accent)] hover:bg-[var(--surface-tint)]'
        }`}
      >
        <span className="flex items-start justify-between gap-2">
          <span className="min-w-0 flex-1 break-words text-sm font-semibold" dir="auto">{item.title}</span>
          {item.unreadCount > 0 ? (
            <Pill tone="info">{tx(t.ccUnread, { n: item.unreadCount })}</Pill>
          ) : null}
        </span>
        <span className="mt-1 flex flex-wrap items-center gap-1.5">
          <Pill tone={internal ? 'warn' : 'info'}>
            {internal ? <Lock className="me-1 inline h-3 w-3" aria-hidden /> : <Users className="me-1 inline h-3 w-3" aria-hidden />}
            {visibilityLabel(t, item.visibility)}
          </Pill>
          <Pill tone="mute">{categoryLabel(t, item.category)}</Pill>
          {item.status === 'Archived' ? <Pill tone="warn">{t.ccArchived}</Pill> : null}
        </span>
        <span className="mt-1 block truncate text-xs st-mute" dir="auto">
          {item.lastMessagePreview
            ? `${item.lastMessageIsMine ? `${t.ccYou}: ` : ''}${item.lastMessagePreview}`
            : t.ccNoPreview}
        </span>
        <span className="tnum mt-1 block text-[11px] st-faint" dir="ltr">
          {formatDateTime(item.lastMessageAtUtc ?? item.updatedAtUtc, lang)}
          {' · '}
          {tx(t.ccMessageCount, { n: item.messageCount })}
        </span>
      </button>
    </li>
  );
}
