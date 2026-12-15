// MP21: AI Laboratory Copilot workspace.
// Deterministic, read-only, permission-scoped answers with source links. The UI
// never renders HTML from a response, never invents a provider, and never
// persists the conversation. All authorization is enforced by the API.

import { useEffect, useRef, useState } from 'react';
import { Link, useParams, useSearchParams } from 'react-router';
import { ApiError, api } from '../api/client';
import { formatDate, formatDateTime } from '../i18n/format';
import { tx, useLang } from '../i18n/lang';
import type { Dict } from '../i18n/strings';
import { Button } from '@/components/ui/button';
import {
  ErrorBox, Page, Pill, Skeleton,
} from '../components/ui';
import { useApi } from '../components/useApi';

interface CopilotFact { key: string; label: string; value: string; kind: string }
interface CopilotSource {
  kind: string; id: string; label: string; route: string | null; occurredAtUtc: string | null;
}
interface CopilotSuggestion { label: string; prompt: string }
interface CopilotContext { kind: string; id: string; label: string; route: string | null }
interface CopilotEngine {
  kind: string; provider: string; model: string;
  externalModel: boolean; networkAccess: boolean; policyVersion: string;
}
interface CopilotReply {
  intent: string; title: string; answer: string;
  facts: CopilotFact[]; sources: CopilotSource[]; limitations: string[];
  suggestions: CopilotSuggestion[]; context: CopilotContext | null; engine: CopilotEngine;
  dataAsOfUtc: string; generatedAtUtc: string; readOnly: boolean;
  humanReviewWarning: string | null;
  // Honest usage telemetry from the server (measured chars + latency).
  // Optional so older cached payloads still render; never a price.
  inputChars?: number;
  outputChars?: number;
  durationMs?: number;
}
interface Capability {
  intent: string; title: string; description: string;
  permission: string; available: boolean;
}
interface CapabilityList {
  engine: CopilotEngine; items: Capability[]; generatedAtUtc: string;
}

interface ChatMessage {
  id: string;
  role: 'user' | 'assistant';
  text?: string;
  reply?: CopilotReply;
  feedback?: 'sent' | 'error';
}

function FactIcon({ className }: { className?: string }) {
  return (
    <svg
      aria-hidden
      viewBox="0 0 24 24"
      fill="none"
      stroke="currentColor"
      strokeWidth="1.8"
      strokeLinecap="round"
      strokeLinejoin="round"
      className={className ?? 'size-4'}
    >
      <path d="M12 3v2m0 14v2M5.6 5.6 7 7m10 10 1.4 1.4M3 12h2m14 0h2M5.6 18.4 7 17m10-10 1.4-1.4" />
      <circle cx="12" cy="12" r="3.2" />
    </svg>
  );
}

function ArrowIcon({ className }: { className?: string }) {
  return (
    <svg
      aria-hidden
      viewBox="0 0 24 24"
      fill="none"
      stroke="currentColor"
      strokeWidth="2"
      strokeLinecap="round"
      strokeLinejoin="round"
      className={className ? `${className} rtl:rotate-180` : 'size-3 rtl:rotate-180'}
    >
      <path d="M5 12h14m-5.5-5.5L19 12l-5.5 5.5" />
    </svg>
  );
}

function SendIcon({ className }: { className?: string }) {
  return (
    <svg
      aria-hidden
      viewBox="0 0 24 24"
      fill="none"
      stroke="currentColor"
      strokeWidth="1.8"
      strokeLinecap="round"
      strokeLinejoin="round"
      className={className ?? 'size-4 rtl:-scale-x-100'}
    >
      <path d="M4.5 12 20 4l-4.2 16-4.6-6.4L4.5 12Z" />
      <path d="m11.2 13.6 8.8-9.3" />
    </svg>
  );
}

function ShieldIcon({ className }: { className?: string }) {
  return (
    <svg
      aria-hidden
      viewBox="0 0 24 24"
      fill="none"
      stroke="currentColor"
      strokeWidth="1.8"
      strokeLinecap="round"
      strokeLinejoin="round"
      className={className ?? 'size-4'}
    >
      <path d="M12 3 5 6v6c0 4 3 7.4 7 9 4-1.6 7-5 7-9V6l-7-3Z" />
      <path d="m9 12 2 2 4-4" />
    </svg>
  );
}

function factTone(kind: string): 'ok' | 'warn' | 'err' | 'info' | 'mute' {
  if (kind === 'blocked' || kind === 'fail' || kind === 'hold') return 'err';
  if (kind === 'unavailable') return 'mute';
  if (kind === 'available') return 'ok';
  if (kind === 'status' || kind === 'datetime' || kind === 'date') return 'info';
  return 'mute';
}

const factDot: Record<'ok' | 'warn' | 'err' | 'info' | 'mute', string> = {
  ok: 'bg-[var(--ok)]',
  warn: 'bg-[var(--warn)]',
  err: 'bg-[var(--err)]',
  info: 'bg-[var(--accent-ink)]',
  mute: 'bg-[var(--border-strong)]',
};

function displayFact(f: CopilotFact, lang: ReturnType<typeof useLang>['lang']): string {
  if (f.kind === 'datetime') return formatDateTime(f.value, lang);
  if (f.kind === 'date') return formatDate(f.value, lang);
  return f.value;
}

function sourceLabel(t: Dict, kind: string): string {
  switch (kind) {
    case 'case': return t.copSourceCase;
    case 'case-presentation': return t.copSourcePresentation;
    case 'production-job': return t.copSourceJob;
    case 'production-blocker': return t.copSourceBlocker;
    case 'design': return t.copSourceDesign;
    case 'quality': return t.copSourceInspection;
    case 'inspection': return t.copSourceInspection;
    case 'quality-hold': return t.copSourceQualityHold;
    case 'asset': return t.copSourceAsset;
    case 'stock-movement': return t.copSourceMaterial;
    case 'equipment': return t.copSourceEquipment;
    case 'equipment-list': return t.copSourceEquipment;
    case 'navigation': return t.copSourceNavigation;
    case 'cases': return t.copSourceCase;
    case 'workflow-intelligence': return t.copSourceJob;
    case 'quality-intelligence': return t.copSourceInspection;
    case 'forecast': return t.copSourceJob;
    case 'document': return t.copSourceAsset;
    case 'inventory': return t.copSourceMaterial;
    case 'production': return t.copSourceJob;
    case 'quality-center': return t.copSourceInspection;
    default: return kind.replace(/[-_]/g, ' ');
  }
}

function PromptChip({
  label, onClick, disabled,
}: {
  label: string;
  onClick: () => void;
  disabled?: boolean;
}) {
  return (
    <button
      type="button"
      onClick={onClick}
      disabled={disabled}
      className="group inline-flex min-h-[44px] max-w-full items-center gap-2 rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface)] px-3.5 py-2 text-start text-xs font-semibold shadow-[var(--shadow-1)] transition-[background-color,border-color,color] duration-[var(--dur-std)] hover:border-[var(--accent)] hover:bg-[var(--accent-soft)] hover:text-[var(--accent-ink)] disabled:opacity-50 dark:hover:text-[var(--accent)]"
    >
      <span className="min-w-0 truncate">{label}</span>
      <ArrowIcon className="size-3 shrink-0 opacity-50 transition-transform duration-[var(--dur-std)] group-hover:translate-x-0.5 rtl:group-hover:-translate-x-0.5" />
    </button>
  );
}

export function CopilotPage() {
  const { t, lang } = useLang();
  const { orgId } = useParams();
  const [params, setParams] = useSearchParams();
  const caseId = params.get('caseId');
  const jobId = params.get('jobId');
  const contextKind = caseId ? 'case' : jobId ? 'productionJob' : null;
  const contextId = caseId ?? jobId;
  const [input, setInput] = useState('');
  const [messages, setMessages] = useState<ChatMessage[]>([]);
  const [pending, setPending] = useState(false);
  const [error, setError] = useState<unknown>(null);
  // External-only consent: the question plus minimized records leave the
  // machine only on the external provider path with this checked. Local and
  // deterministic paths never read it.
  const [consentExternal, setConsentExternal] = useState(false);
  const endRef = useRef<HTMLDivElement>(null);
  const composerRef = useRef<HTMLTextAreaElement>(null);
  const seq = useRef(0);

  const capabilities = useApi<CapabilityList>(
    orgId ? `/orgs/${orgId}/copilot/capabilities?lang=${lang}` : null,
  );
  // The engine panel is honest: deterministic templates vs a local LLM that
  // only rephrases verified records. Copy switches with the live provider.
  const engineProvider = capabilities.data?.engine.provider ?? 'local-deterministic';
  const isLlmEngine = engineProvider !== 'local-deterministic';
  const isExternalEngine = capabilities.data?.engine.externalModel === true;
  const lastReply = [...messages].reverse().find((m) => m.reply)?.reply ?? null;
  const lastUserText = [...messages].reverse().find((m) => m.role === 'user')?.text ?? '';
  // Context shown in the header reflects what the NEXT question will carry
  // (URL params), never a previous reply's context after "Remove context".
  const activeContext = caseId
    ? { kind: 'case', id: caseId, label: t.copContextCase, route: null }
    : jobId
      ? { kind: 'productionJob', id: jobId, label: t.copContextJob, route: null }
      : null;

  useEffect(() => {
    const reduce = window.matchMedia?.('(prefers-reduced-motion: reduce)').matches;
    endRef.current?.scrollIntoView({ block: 'end', behavior: reduce ? 'auto' : 'smooth' });
  }, [messages.length, pending]);

  function nextId(): string {
    seq.current += 1;
    return `${Date.now()}-${seq.current}`;
  }

  async function send(question?: string) {
    const text = (question ?? input).trim();
    if (!text || pending || !orgId) return;
    // External-model gate: refuse to send until the operator explicitly
    // consents. The server enforces the same rule (ai-consent-required).
    if (isExternalEngine && !consentExternal) {
      setError(new Error(t.copConsentRequired));
      return;
    }
    setError(null);
    setPending(true);
    setInput('');
    setMessages((m) => [...m, { id: nextId(), role: 'user', text }]);
    try {
      const reply = await api<CopilotReply>(`/orgs/${orgId}/copilot/ask`, {
        method: 'POST',
        body: JSON.stringify({
          question: text,
          lang,
          contextKind: contextKind ?? null,
          contextId: contextId ?? null,
          consentExternal: isExternalEngine ? consentExternal : false,
        }),
      });
      setMessages((m) => [...m, { id: nextId(), role: 'assistant', reply }]);
    } catch (err) {
      setError(err);
    } finally {
      setPending(false);
      composerRef.current?.focus();
    }
  }

  async function sendFeedback(message: ChatMessage, helpful: boolean) {
    if (!orgId || !message.reply || message.feedback === 'sent') return;
    setMessages((m) => m.map((x) => (x.id === message.id ? { ...x, feedback: undefined } : x)));
    try {
      await api(`/orgs/${orgId}/copilot/feedback`, {
        method: 'POST',
        body: JSON.stringify({ intent: message.reply.intent, helpful, reason: null }),
      });
      setMessages((m) => m.map((x) => (x.id === message.id ? { ...x, feedback: 'sent' } : x)));
    } catch {
      setMessages((m) => m.map((x) => (x.id === message.id ? { ...x, feedback: 'error' } : x)));
    }
  }

  function reset() {
    setMessages([]);
    setError(null);
    setParams(new URLSearchParams(), { replace: true });
    composerRef.current?.focus();
  }

  const prompts = lastReply?.suggestions?.length
    ? lastReply.suggestions
    : activeContext
      ? [
        { label: t.copAskAboutCase, prompt: t.copAskAboutCase },
        { label: t.copSugBlocked, prompt: t.copSugBlocked },
        { label: t.copSugQuality, prompt: t.copSugQuality },
        { label: t.copSugAssets, prompt: t.copSugAssets },
      ]
      : [
        { label: t.copSugAttention, prompt: t.copSugAttention },
        { label: t.copSugBlocked, prompt: t.copSugBlocked },
        { label: t.copSugNavigation, prompt: t.copSugNavigation },
        { label: t.copSugCapabilities, prompt: t.copSugCapabilities },
      ];

  if (!orgId) return <Page title={t.copTitle}><ErrorBox error={new Error('Organization context required.')} /></Page>;

  // The route requires ai.read; a 403 is a real permission state, not a crash.
  const forbidden = capabilities.error instanceof ApiError && capabilities.error.problem.status === 403;
  // Budget errors keep the deterministic template answer: the failure panel
  // names the fallback and offers the same retry as every other error.
  const isBudgetError = error instanceof ApiError && error.problem.code === 'ai-budget-exceeded';

  return (
    <Page
      title={t.copTitle}
      eyebrow={t.copEyebrow}
      description={t.copIntro}
      actions={
        <div className="flex flex-wrap items-center gap-2 print:hidden">
          <Pill tone="mute">{t.copReadOnly}</Pill>
          <Button type="button" variant="secondary" onClick={reset}>
            {t.copNewConversation}
          </Button>
        </div>
      }
    >
      {forbidden ? (
        <div className="rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-5 shadow-[var(--shadow-1)]">
          <span className="inline-flex h-10 w-10 items-center justify-center rounded-full bg-[var(--warn-soft)] text-[var(--warn)]">
            <ShieldIcon className="size-5" />
          </span>
          <h2 className="mt-3 text-base font-bold">{t.copPermissionTitle}</h2>
          <p className="mt-1 max-w-prose text-sm st-mute">{t.copPermissionBody}</p>
        </div>
      ) : (
        <div className="grid min-w-0 gap-4 xl:grid-cols-[minmax(0,1fr)_320px]">
          <div className="flex min-w-0 flex-col gap-3">
            <div className="flex flex-wrap items-center gap-1.5">
              <Pill tone="info">{isLlmEngine ? t.copEngineGroundedLlm : t.copEngineDeterministic}</Pill>
              <Pill tone="mute">{!isLlmEngine ? t.copLocalOnly : isExternalEngine ? t.copExternalModel : t.copLoopbackOnly}</Pill>
              {activeContext ? (
                <span className="inline-flex min-h-[26px] max-w-full flex-wrap items-center gap-1.5 rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface)] px-2.5 py-1 text-xs shadow-[var(--shadow-1)]">
                  <span className="font-semibold">{t.copContext}:</span>
                  <span className="min-w-0 truncate">{activeContext.label}</span>
                  <Link
                    to={`/org/${orgId}/copilot`}
                    className="font-semibold text-[var(--accent-ink)] underline decoration-dotted underline-offset-2 dark:text-[var(--accent)]"
                  >
                    {t.copRemoveContext}
                  </Link>
                </span>
              ) : (
                <span className="text-xs st-faint">{t.copContextNone}</span>
              )}
            </div>

            <section
              aria-label={t.copConversation}
              className="overflow-hidden rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] shadow-[var(--shadow-1)]"
            >
              <div className="flex flex-wrap items-center justify-between gap-2 border-b border-[var(--border)] bg-[var(--surface-tint)] px-4 py-2.5">
                <p className="eyebrow">{t.copConversation}</p>
                <span className="inline-flex max-w-full items-center gap-1 rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface)] px-2 py-0.5 text-[10px] font-semibold st-mute">
                  <ShieldIcon className="size-3 shrink-0" />
                  <span className="min-w-0 truncate" dir="ltr">{capabilities.data?.engine.model ?? 'rule-template-v1'}</span>
                </span>
              </div>

              {messages.length === 0 ? (
                <div className="flex flex-col items-center gap-4 px-4 py-10 text-center sm:px-8">
                  <span className="inline-flex h-12 w-12 items-center justify-center rounded-full bg-[var(--accent-soft)] text-[var(--accent-ink)] dark:text-[var(--accent)]">
                    <FactIcon className="size-6" />
                  </span>
                  <div>
                    <h2 className="font-display text-lg font-bold tracking-tight">{t.copEmptyTitle}</h2>
                    <p className="mx-auto mt-1.5 max-w-md text-sm st-mute">{t.copEmptyBody}</p>
                  </div>
                  <div className="flex max-w-2xl flex-wrap justify-center gap-2">
                    {prompts.map((p) => (
                      <PromptChip
                        key={p.prompt}
                        label={p.label}
                        onClick={() => void send(p.prompt)}
                        disabled={pending}
                      />
                    ))}
                  </div>
                  {capabilities.loading ? (
                    <div className="mt-2 w-full max-w-sm">
                      <Skeleton lines={2} />
                    </div>
                  ) : null}
                </div>
              ) : (
                <div
                  className="flex max-h-[min(62vh,720px)] min-h-[280px] flex-col gap-4 overflow-y-auto p-3 sm:p-4"
                  role="log"
                  aria-live="polite"
                  aria-relevant="additions"
                >
                  {messages.map((m) => (
                    <MessageRow
                      key={m.id}
                      message={m}
                      pending={pending}
                      onFeedback={sendFeedback}
                      onPrompt={(prompt) => void send(prompt)}
                    />
                  ))}
                  {pending ? <TypingRow /> : null}
                  <div ref={endRef} />
                </div>
              )}
            </section>

            {error ? (
              <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-1)]">
                <ErrorBox error={error} onRetry={lastUserText && !pending ? () => void send(lastUserText) : undefined} />
                {isBudgetError ? <p className="mt-2 text-xs st-mute">{t.copBudgetFallback}</p> : null}
                <p className="mt-2 text-xs st-faint">{t.copError}</p>
              </div>
            ) : null}

            {isExternalEngine ? (
              <section
                aria-label={t.copConsentTitle}
                className="rounded-[var(--r-md)] border border-[var(--warn)] bg-[var(--warn-soft)] p-3 shadow-[var(--shadow-1)]"
              >
                <p className="text-sm font-bold">{t.copConsentTitle}</p>
                <p className="mt-1 text-xs leading-6 st-mute">{t.copConsentBody}</p>
                <label className="mt-2 flex min-h-[44px] cursor-pointer items-start gap-2.5 text-xs font-semibold">
                  <input
                    type="checkbox"
                    checked={consentExternal}
                    onChange={(e) => setConsentExternal(e.target.checked)}
                    className="mt-0.5 size-5 shrink-0 accent-[var(--accent)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]"
                  />
                  <span className="leading-6">{t.copConsentCheck}</span>
                </label>
              </section>
            ) : null}

            <div className="rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-2.5 shadow-[var(--shadow-2)]">
              <label htmlFor="copilot-input" className="sr-only">{t.copComposerLabel}</label>
              <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--bg)] transition-[border-color,box-shadow] duration-[var(--dur-std)] focus-within:border-[var(--accent)] focus-within:ring-2 focus-within:ring-[var(--accent-soft)]">
                <textarea
                  id="copilot-input"
                  ref={composerRef}
                  value={input}
                  onChange={(e) => setInput(e.target.value)}
                  onKeyDown={(e) => {
                    if (e.key === 'Enter' && !e.shiftKey && !e.nativeEvent.isComposing) {
                      e.preventDefault();
                      void send();
                    }
                  }}
                  rows={2}
                  maxLength={500}
                  placeholder={t.copPlaceholder}
                  className="block min-h-[64px] w-full resize-y bg-transparent px-3 pt-2.5 pb-1 text-sm outline-none placeholder:text-[var(--ink-3)]"
                />
                <div className="flex flex-wrap items-center justify-between gap-2 border-t border-[var(--border)] px-2.5 py-1.5">
                  <p className="text-[11px] st-faint">{t.copEnterHint}</p>
                  <div className="flex items-center gap-2">
                    <span className="tnum text-[11px] st-faint" aria-hidden>{input.length}/500</span>
                    <Button
                      type="button"
                      onClick={() => void send()}
                      disabled={pending || !input.trim() || (isExternalEngine && !consentExternal)}
                      className="gap-1.5"
                    >
                      <SendIcon />
                      {pending ? t.copSending : t.copSend}
                    </Button>
                  </div>
                </div>
              </div>
            </div>
          </div>

          <aside className="flex min-w-0 flex-col gap-3">
            <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-1)]">
              <div className="flex items-center justify-between gap-2">
                <p className="eyebrow">{t.copEngine}</p>
                <span className="inline-flex items-center gap-1 rounded-[var(--r-pill)] bg-[var(--ok-soft)] px-2 py-0.5 text-[10px] font-bold text-[var(--ok)]">
                  <span aria-hidden className="inline-block h-1.5 w-1.5 rounded-full bg-current" />
                  {!isLlmEngine ? t.copLocalOnly : isExternalEngine ? t.copExternalModel : t.copLoopbackOnly}
                </span>
              </div>
              <p className="mt-1.5 text-sm font-semibold">{isLlmEngine ? t.copEngineGroundedLlm : t.copEngineDeterministic}</p>
              <dl className="mt-2.5 flex flex-col divide-y divide-[var(--border)] text-[11px]">
                <div className="flex items-center justify-between gap-2 py-1">
                  <dt className="st-faint">{t.copProvider}</dt>
                  <dd className="tnum min-w-0 truncate font-semibold" title={capabilities.data?.engine.provider ?? 'local-deterministic'}>
                    {capabilities.data?.engine.provider ?? 'local-deterministic'}
                  </dd>
                </div>
                <div className="flex items-center justify-between gap-2 py-1">
                  <dt className="st-faint">{t.copModel}</dt>
                  <dd className="tnum min-w-0 truncate font-semibold" title={capabilities.data?.engine.model ?? 'rule-template-v1'}>
                    {capabilities.data?.engine.model ?? 'rule-template-v1'}
                  </dd>
                </div>
                <div className="flex items-center justify-between gap-2 py-1">
                  <dt className="st-faint">{t.copNetwork}</dt>
                  <dd className="font-semibold">{capabilities.data?.engine.networkAccess ? t.copYes : t.copNo}</dd>
                </div>
                <div className="flex items-center justify-between gap-2 py-1">
                  <dt className="st-faint">{t.copExternalModel}</dt>
                  <dd className="font-semibold">{capabilities.data?.engine.externalModel ? t.copYes : t.copNo}</dd>
                </div>
              </dl>
              <p className="mt-2 text-[11px] st-faint">{!isLlmEngine ? t.copEngineNote : isExternalEngine ? t.copEngineNoteCloud : t.copEngineNoteLlm}</p>
              <p className="tnum mt-1 text-[10px] st-faint" dir="ltr">{t.copUsageNote}</p>
            </div>

            <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-1)]">
              <p className="eyebrow">{t.copContext}</p>
              <p className="mt-1.5 break-words text-sm font-semibold">{activeContext?.label ?? t.copContextNone}</p>
              {activeContext?.route ? (
                <Link
                  to={activeContext.route}
                  className="mt-1 inline-flex items-center gap-1 text-xs font-semibold text-[var(--accent-ink)] underline decoration-dotted underline-offset-2 dark:text-[var(--accent)]"
                >
                  {t.copOpenSource}
                  <ArrowIcon className="size-3" />
                </Link>
              ) : null}
              <p className="mt-2 text-[11px] st-faint">{t.copSessionOnly}</p>
            </div>

            <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-1)]">
              <p className="eyebrow">{t.copCapabilities}</p>
              {capabilities.loading ? <Skeleton lines={4} /> : capabilities.error ? (
                <div className="mt-1">
                  <ErrorBox error={capabilities.error} onRetry={capabilities.refresh} />
                  <p className="mt-1 text-xs st-mute">{t.copCapabilitiesUnavailable}</p>
                </div>
              ) : (
                <ul className="mt-2 flex flex-col gap-1.5">
                  {(capabilities.data?.items ?? []).map((c) => (
                    <li
                      key={c.intent}
                      className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-2.5 py-1.5"
                    >
                      <div className="flex items-center justify-between gap-2">
                        <span className="min-w-0 truncate text-xs font-semibold">{c.title}</span>
                        <Pill tone={c.available ? 'ok' : 'mute'}>
                          {c.available ? t.copAvailable : t.copUnavailable}
                        </Pill>
                      </div>
                      {!c.available && c.permission ? (
                        <p className="tnum mt-0.5 text-[10px] st-faint" dir="ltr">{c.permission}</p>
                      ) : null}
                    </li>
                  ))}
                </ul>
              )}
            </div>

            <p className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2 text-[11px] st-mute">
              {t.copHumanReview}
            </p>
          </aside>
        </div>
      )}
    </Page>
  );
}

function TypingRow() {
  const { t } = useLang();
  return (
    <div className="flex items-end gap-2.5" role="status" aria-live="polite">
      <span
        aria-hidden
        className="mb-0.5 inline-flex h-7 w-7 shrink-0 items-center justify-center rounded-full bg-[var(--accent-soft)] text-[var(--accent-ink)] dark:text-[var(--accent)]"
      >
        <FactIcon className="size-3.5" />
      </span>
      <div className="rounded-[var(--r-lg)] rounded-ss-[4px] border border-[var(--border)] bg-[var(--surface-tint)] px-3.5 py-2.5">
        <span className="flex items-center gap-2 text-xs st-mute">
          <span aria-hidden className="flex items-center gap-1">
            {[0, 140, 280].map((delay) => (
              <span
                key={delay}
                className="inline-block h-1.5 w-1.5 rounded-full bg-[var(--accent)] motion-safe:animate-bounce"
                style={{ animationDelay: `${delay}ms`, animationDuration: '900ms' }}
              />
            ))}
          </span>
          {t.copSending}
        </span>
      </div>
    </div>
  );
}

function MessageRow({
  message, pending, onFeedback, onPrompt,
}: {
  message: ChatMessage;
  pending: boolean;
  onFeedback: (m: ChatMessage, helpful: boolean) => void;
  onPrompt: (prompt: string) => void;
}) {
  const { t, lang } = useLang();
  if (message.role === 'user') {
    return (
      <div className="flex flex-col items-end gap-1">
        <span className="eyebrow">{t.copYou}</span>
        <div className="max-w-[85%] rounded-[var(--r-lg)] rounded-ee-[4px] bg-[var(--accent)] px-3.5 py-2.5 text-sm text-[var(--on-accent)] shadow-[var(--shadow-1)]">
          <span className="sr-only">{t.copYou}: </span>
          <p className="whitespace-pre-wrap break-words">{message.text}</p>
        </div>
      </div>
    );
  }
  const reply = message.reply;
  if (!reply) return null;
  return (
    <article className="flex items-start gap-2.5">
      <span
        aria-hidden
        className="mt-0.5 inline-flex h-7 w-7 shrink-0 items-center justify-center rounded-full bg-[var(--accent-soft)] text-[var(--accent-ink)] dark:text-[var(--accent)]"
      >
        <FactIcon className="size-3.5" />
      </span>
      <div className="min-w-0 flex-1 rounded-[var(--r-lg)] rounded-ss-[4px] border border-[var(--border)] bg-[var(--surface-tint)] p-3.5 shadow-[var(--shadow-1)]">
        <div className="flex flex-wrap items-center gap-1.5">
          <span className="eyebrow">{t.copAssistant}</span>
          <Pill tone="mute">{reply.engine.provider}</Pill>
          {reply.readOnly ? <Pill tone="info">{t.copReadOnly}</Pill> : null}
        </div>
        <h3 className="mt-1.5 font-display text-base font-bold tracking-tight">{reply.title}</h3>
        <p className="mt-1 whitespace-pre-wrap break-words text-sm leading-relaxed">{reply.answer}</p>

        {reply.facts.length > 0 ? (
          <dl className="mt-3 grid gap-1.5 sm:grid-cols-2">
            {reply.facts.map((f) => {
              const tone = factTone(f.kind);
              return (
                <div
                  key={f.key}
                  className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-2.5 py-1.5"
                >
                  <dt className="flex items-center gap-1.5 text-[10px] st-faint">
                    <span aria-hidden className={`inline-block h-1.5 w-1.5 shrink-0 rounded-full ${factDot[tone]}`} />
                    <span className="min-w-0 truncate">{f.label}</span>
                  </dt>
                  <dd className="mt-0.5 break-words text-xs font-semibold">{displayFact(f, lang)}</dd>
                </div>
              );
            })}
          </dl>
        ) : null}

        {reply.sources.length > 0 ? (
          <div className="mt-3.5">
            <p className="eyebrow">{t.copSources}</p>
            <ul className="mt-1.5 grid gap-1.5 sm:grid-cols-2">
              {reply.sources.map((s) => (
                <li
                  key={`${s.kind}-${s.id}`}
                  className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-2.5 py-2"
                >
                  <div className="flex items-center gap-1.5">
                    <span className="shrink-0 rounded-[3px] border border-[var(--border-strong)] bg-[var(--surface-tint)] px-1 py-0.5 text-[9px] font-bold st-faint">
                      {sourceLabel(t, s.kind)}
                    </span>
                    <span className="min-w-0 flex-1 truncate text-xs font-semibold" title={s.label}>{s.label}</span>
                    {s.route ? (
                      <Link
                        to={s.route}
                        className="inline-flex shrink-0 items-center gap-0.5 text-[11px] font-semibold text-[var(--accent-ink)] underline decoration-dotted underline-offset-2 dark:text-[var(--accent)]"
                      >
                        {t.copOpenSource}
                        <ArrowIcon className="size-2.5" />
                      </Link>
                    ) : null}
                  </div>
                  {s.occurredAtUtc ? (
                    <p className="tnum mt-1 text-[10px] st-faint">{formatDateTime(s.occurredAtUtc, lang)}</p>
                  ) : null}
                </li>
              ))}
            </ul>
          </div>
        ) : null}

        {reply.limitations.length > 0 ? (
          <details className="group mt-3 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-2.5 py-1.5">
            <summary className="flex cursor-pointer list-none items-center justify-between gap-2 text-xs font-semibold">
              <span>{t.copLimitations} ({reply.limitations.length})</span>
              <svg
                aria-hidden
                viewBox="0 0 24 24"
                fill="none"
                stroke="currentColor"
                strokeWidth="2"
                strokeLinecap="round"
                strokeLinejoin="round"
                className="size-3.5 shrink-0 transition-transform duration-[var(--dur-std)] group-open:rotate-180"
              >
                <path d="m6 9 6 6 6-6" />
              </svg>
            </summary>
            <ul className="mt-1 flex list-disc flex-col gap-0.5 ps-4 text-[11px] st-mute">
              {reply.limitations.map((l, i) => <li key={i}>{l}</li>)}
            </ul>
          </details>
        ) : null}

        {reply.suggestions.length > 0 ? (
          <div className="mt-3 flex flex-wrap gap-1.5">
            {reply.suggestions.map((s) => (
              <PromptChip
                key={s.prompt}
                label={s.label}
                onClick={() => onPrompt(s.prompt)}
                disabled={pending}
              />
            ))}
          </div>
        ) : null}

        {reply.humanReviewWarning ? (
          <p className="mt-2.5 flex items-start gap-1.5 rounded-[var(--r-sm)] border border-[var(--warn)] bg-[var(--warn-soft)] px-2.5 py-1.5 text-[11px] st-mute">
            <ShieldIcon className="mt-0.5 size-3 shrink-0 text-[var(--warn)]" />
            <span>{reply.humanReviewWarning}</span>
          </p>
        ) : null}

        <div className="mt-3 flex flex-wrap items-center gap-x-2 gap-y-1.5 border-t border-[var(--border)] pt-2.5">
          <span className="tnum text-[10px] st-faint">
            {t.copGenerated}: {formatDateTime(reply.generatedAtUtc, lang)}
          </span>
          {reply.inputChars !== undefined || reply.outputChars !== undefined || reply.durationMs !== undefined ? (
            <span className="tnum text-[10px] st-faint" dir="ltr" title={t.copUsageNote}>
              {tx(t.copUsage, {
                input: reply.inputChars ?? 0,
                output: reply.outputChars ?? 0,
                ms: reply.durationMs ?? 0,
              })}
            </span>
          ) : null}
          <span className="ms-auto text-[10px] st-faint">{t.copFeedbackPrompt}</span>
          <div className="flex items-center gap-1.5">
            <Button
              type="button"
              variant="ghost"
              size="sm"
              className="min-h-[44px]"
              onClick={() => onFeedback(message, true)}
              disabled={message.feedback === 'sent'}
              aria-pressed={message.feedback === 'sent'}
            >
              {t.copFeedbackHelpful}
            </Button>
            <Button
              type="button"
              variant="ghost"
              size="sm"
              className="min-h-[44px]"
              onClick={() => onFeedback(message, false)}
              disabled={message.feedback === 'sent'}
            >
              {t.copFeedbackNotHelpful}
            </Button>
          </div>
          {message.feedback ? (
            <span
              className={`text-[10px] ${message.feedback === 'error' ? 'st-err' : 'st-faint'}`}
              role="status"
            >
              {message.feedback === 'sent' ? t.copFeedbackThanks : t.copFeedbackError}
            </span>
          ) : null}
        </div>
      </div>
    </article>
  );
}
