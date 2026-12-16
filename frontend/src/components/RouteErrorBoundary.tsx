import { Component, type ErrorInfo, type ReactNode } from 'react';
import { Link, useLocation } from 'react-router';
import { AlertTriangle, RotateCcw } from 'lucide-react';
import { useLang } from '../i18n/lang';
import { Button } from './ui/button';

/**
 * Route-level error boundary.
 *
 * Why: with every page code-split (see App.tsx), a failure inside one page used
 * to bubble to the router root and leave an empty document — no message, no way
 * back. This boundary keeps the shell usable, names the problem, and offers two
 * honest exits: retry the page, or return to the start of the workspace.
 *
 * Reset semantics: the wrapper keys the boundary on `location.pathname`, so
 * navigating to another route remounts it and clears the error automatically.
 */

type BoundaryProps = {
  children: ReactNode;
  /** Clear the error state when this key changes (route navigation). */
  resetKey: string;
  title: string;
  body: string;
  retryLabel: string;
  homeLabel: string;
  homeHref: string;
};

type BoundaryState = { error: Error | null };

class Boundary extends Component<BoundaryProps, BoundaryState> {
  state: BoundaryState = { error: null };

  static getDerivedStateFromError(error: Error): BoundaryState {
    return { error };
  }

  componentDidCatch(error: Error, info: ErrorInfo) {
    // Keep the console breadcrumb: in dev this is the only place the component
    // stack survives after the tree unmounts.
    console.error('[route-boundary]', error, info.componentStack);
  }

  componentDidUpdate(prevProps: BoundaryProps) {
    if (prevProps.resetKey !== this.props.resetKey && this.state.error) {
      this.setState({ error: null });
    }
  }

  private retry = () => {
    const msg = this.state.error?.message ?? '';
    // Chrome/Vite emit several different messages for a failed lazy chunk;
    // any of them needs a real reload rather than an immediate re-throw.
    if (
      /ChunkLoadError|Loading chunk|Failed to fetch dynamically imported module|Importing a module script failed|error loading dynamically imported module|Failed to fetch.*chunk/i.test(
        msg,
      )
    ) {
      window.location.reload();
      return;
    }
    this.setState({ error: null });
  };

  render() {
    const { error } = this.state;
    if (!error) return this.props.children;

    const { title, body, retryLabel, homeLabel, homeHref } = this.props;

    return (
      <div
        role="alert"
        className="mx-auto flex min-h-[60vh] w-full max-w-xl flex-col items-center justify-center gap-4 px-4 py-12 text-center"
      >
        <span
          aria-hidden
          className="flex h-12 w-12 items-center justify-center rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--warn-soft,var(--surface-tint))] text-[var(--warn,var(--ink-2))]"
        >
          <AlertTriangle className="h-5 w-5" />
        </span>
        <div className="space-y-1.5">
          <h1 className="text-lg font-semibold leading-[var(--leading-heading,1.4)] text-[var(--ink)]">
            {title}
          </h1>
          <p className="max-w-[46ch] text-sm leading-[var(--leading-body,1.7)] text-[var(--ink-2)]">
            {body}
          </p>
        </div>
        <div className="flex flex-wrap items-center justify-center gap-2">
          <Button onClick={this.retry}>
            <RotateCcw aria-hidden className="h-4 w-4" />
            {retryLabel}
          </Button>
          <Button asChild variant="secondary">
            <Link to={homeHref}>{homeLabel}</Link>
          </Button>
        </div>
        {import.meta.env.DEV ? (
          <pre
            dir="ltr"
            className="mt-2 max-h-40 w-full overflow-auto rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 text-start text-[0.7rem] leading-5 text-[var(--ink-3)]"
          >
            {error.message}
          </pre>
        ) : null}
      </div>
    );
  }
}

export function RouteErrorBoundary({ children }: { children: ReactNode }) {
  const { t } = useLang();
  const location = useLocation();
  // Stay inside the workspace the user was already in: a crash on
  // /org/:id/... returns to that org's home, not the site root (which would
  // bounce through /gate and lose context). Outside an org, fall back to /gate.
  const orgBase = /^\/org\/[^/]+/.exec(location.pathname)?.[0] ?? '/gate';

  return (
    <Boundary
      resetKey={location.pathname}
      title={t.errUnexpected}
      body={t.errUnknown}
      retryLabel={t.retry}
      homeLabel={t.home}
      homeHref={orgBase}
    >
      {children}
    </Boundary>
  );
}

export default RouteErrorBoundary;
