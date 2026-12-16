import * as React from 'react';
import { ChevronRight, MoreHorizontal } from 'lucide-react';
import { Slot as SlotPrimitive } from 'radix-ui';
import { cn } from '@/lib/utils';
import { useLang } from '../../i18n/lang';

/**
 * Breadcrumb — shadcn-compatible, RTL-aware.
 * Separator mirroring is handled by `rtl:rotate-180`; logical props (`gap`)
 * keep the flow correct in both directions.
 */
function Breadcrumb({ className, ...props }: React.ComponentProps<'nav'>) {
  let fallback: string | undefined;
  try {
    // Localized default so fa/ar/de never fall back to English.
    // If rendered outside LangProvider, keep the English fallback.
    fallback = useLang().t.breadcrumb as string;
  } catch {
    fallback = 'breadcrumb';
  }
  return (
    <nav
      data-slot="breadcrumb"
      aria-label={props['aria-label'] ?? fallback ?? 'breadcrumb'}
      className={cn('w-full text-[var(--ink-2)]', className)}
      {...props}
    />
  );
}

function BreadcrumbList({ className, ...props }: React.ComponentProps<'ol'>) {
  return (
    <ol
      data-slot="breadcrumb-list"
      className={cn(
        'flex flex-wrap items-center gap-1.5 break-words text-xs sm:text-sm',
        className,
      )}
      {...props}
    />
  );
}

function BreadcrumbItem({ className, ...props }: React.ComponentProps<'li'>) {
  return (
    <li
      data-slot="breadcrumb-item"
      className={cn('inline-flex min-w-0 items-center gap-1.5', className)}
      {...props}
    />
  );
}

function BreadcrumbLink({
  asChild,
  className,
  ...props
}: React.ComponentProps<'a'> & { asChild?: boolean }) {
  const Comp = asChild ? SlotPrimitive.Slot : 'a';
  return (
    <Comp
      data-slot="breadcrumb-link"
      className={cn(
        'inline-flex min-h-[44px] items-center gap-1.5 rounded-[var(--r-sm)] px-1.5 transition-colors hover:text-[var(--accent-ink)] hover:underline hover:decoration-dotted hover:underline-offset-4 dark:hover:text-[var(--accent)]',
        className,
      )}
      {...props}
    />
  );
}

function BreadcrumbPage({ className, ...props }: React.ComponentProps<'span'>) {
  return (
    <span
      data-slot="breadcrumb-page"
      aria-current="page"
      className={cn('inline-flex min-h-[44px] min-w-0 items-center truncate px-1.5 font-semibold text-[var(--ink)]', className)}
      {...props}
    />
  );
}

function BreadcrumbSeparator({ children, className, ...props }: React.ComponentProps<'li'>) {
  return (
    <li
      data-slot="breadcrumb-separator"
      role="presentation"
      aria-hidden="true"
      className={cn('shrink-0 text-[var(--ink-3)] [&>svg]:h-3.5 [&>svg]:w-3.5', className)}
      {...props}
    >
      {children ?? <ChevronRight className="h-3.5 w-3.5 rtl:rotate-180" />}
    </li>
  );
}

function BreadcrumbEllipsis({ className, ...props }: React.ComponentProps<'span'>) {
  return (
    <span
      data-slot="breadcrumb-ellipsis"
      role="presentation"
      aria-hidden="true"
      className={cn('flex min-h-[44px] min-w-[44px] items-center justify-center', className)}
      {...props}
    >
      <MoreHorizontal className="h-4 w-4" />
    </span>
  );
}

export {
  Breadcrumb,
  BreadcrumbEllipsis,
  BreadcrumbItem,
  BreadcrumbLink,
  BreadcrumbList,
  BreadcrumbPage,
  BreadcrumbSeparator,
};
