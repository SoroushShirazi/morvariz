// Shared AI failure presentation. The server supplies a stable problem code;
// every visible sentence comes from the four-locale dictionary, never from
// provider exceptions, raw HTTP bodies or backend English detail text.

import { useId } from 'react';
import { AlertTriangle, RefreshCw } from 'lucide-react';
import { ApiError } from '../api/client';
import { useLang } from '../i18n/lang';
import type { Dict } from '../i18n/strings';
import { Button } from './ui/button';
import { ErrorBox } from './ui';

interface FailureCopy {
  title: keyof Dict;
  body: keyof Dict;
  grounding: boolean;
}

function failureCopy(code: string): FailureCopy | null {
  switch (code) {
    case 'ai-provider-unavailable':
      return { title: 'aiProviderDownTitle', body: 'aiProviderDownBody', grounding: false };
    case 'ai-provider-timeout':
      return { title: 'aiProviderTimeoutTitle', body: 'aiProviderTimeoutBody', grounding: false };
    case 'ai-budget-exceeded':
      return { title: 'aiBudgetTitle', body: 'aiBudgetBody', grounding: false };
    case 'rate-limited':
      return { title: 'aiRateLimitTitle', body: 'aiRateLimitBody', grounding: false };
    case 'ai-knowledge-empty':
      return { title: 'aiKnowledgeEmptyTitle', body: 'aiKnowledgeEmptyBody', grounding: true };
    case 'ai-ungrounded-answer':
      return { title: 'aiUngroundedTitle', body: 'aiUngroundedBody', grounding: true };
    default:
      return null;
  }
}

export function AiFailureNotice({
  error,
  onRetry,
}: {
  error: unknown;
  onRetry?: () => void;
}) {
  const { t } = useLang();
  const headingId = useId();
  const code = error instanceof ApiError ? error.problem.code : null;
  const copy = code ? failureCopy(code) : null;
  if (!copy) return <ErrorBox error={error} onRetry={onRetry} />;

  return (
    <section
      aria-labelledby={headingId}
      data-ai-failure={code}
      data-grounding-failure={copy.grounding ? 'true' : 'false'}
      className={`rounded-[var(--r-md)] border p-4 text-start shadow-[var(--shadow-1)] ${
        copy.grounding
          ? 'border-[var(--warn)] bg-[var(--warn-soft)]'
          : 'border-[var(--err)] bg-[var(--err-soft)]'
      }`}
      role="alert"
    >
      <div className="flex items-start gap-3">
        <AlertTriangle
          aria-hidden
          className={`mt-0.5 size-5 shrink-0 ${copy.grounding ? 'text-[var(--warn)]' : 'text-[var(--err)]'}`}
        />
        <div className="min-w-0 flex-1">
          <h2 id={headingId} className="break-words text-sm font-bold">
            {t[copy.title]}
          </h2>
          <p className="mt-1 max-w-prose break-words text-sm leading-6 st-mute">{t[copy.body]}</p>
          {onRetry ? (
            <Button type="button" variant="secondary" className="mt-3 gap-2" onClick={onRetry}>
              <RefreshCw aria-hidden className="size-4" />
              {t.retry}
            </Button>
          ) : null}
          {error instanceof ApiError && error.problem.correlationId ? (
            <p className="tnum mt-2 break-all text-[0.6875rem] st-faint" dir="ltr">
              {error.problem.correlationId}
            </p>
          ) : null}
        </div>
      </div>
    </section>
  );
}
