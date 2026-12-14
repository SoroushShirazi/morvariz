import * as React from 'react';
import { cva, type VariantProps } from 'class-variance-authority';
import { Slot as SlotPrimitive } from 'radix-ui';
import { cn } from '@/lib/utils';

/**
 * shadcn-style Button bound to the clinical-blue tokens (see @theme in
 * index.css). Sits beside the legacy `components/ui.tsx` Button — new surfaces
 * import this one; nothing legacy was changed.
 * Min height is 44px from `md` up so every control clears the app's touch
 * target floor by default.
 */
const buttonVariants = cva(
  [
    'inline-flex shrink-0 cursor-pointer items-center justify-center gap-1.5 whitespace-nowrap rounded-[var(--r-sm)] text-sm font-semibold',
    'transition-[background-color,border-color,color,box-shadow,transform] duration-[var(--dur-std)] ease-[var(--ease-out)]',
    'focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] focus-visible:ring-offset-2 focus-visible:ring-offset-[var(--bg)]',
    'disabled:pointer-events-none disabled:opacity-55',
    '[&_svg]:shrink-0 [&_svg:not([class*=size-])]:size-4',
  ].join(' '),
  {
    variants: {
      variant: {
        default:
          'bg-[var(--accent)] text-[var(--on-accent)] shadow-[var(--shadow-1)] hover:bg-[var(--accent-ink)] hover:text-white dark:hover:bg-[var(--accent-2)] dark:hover:text-[var(--on-accent)]',
        secondary:
          'border border-[var(--border-strong)] bg-[var(--surface)] text-[var(--ink)] shadow-[var(--shadow-1)] hover:border-[var(--accent)] hover:bg-[var(--surface-tint)]',
        outline:
          'border border-[var(--border-strong)] bg-transparent text-[var(--ink)] hover:border-[var(--accent)] hover:bg-[var(--accent-soft)] hover:text-[var(--accent-ink)] dark:hover:text-[var(--accent)]',
        ghost:
          'bg-transparent text-[var(--ink-2)] hover:bg-[var(--surface-tint)] hover:text-[var(--ink)]',
        destructive:
          'bg-[var(--err)] text-[var(--on-err)] shadow-[var(--shadow-1)] hover:brightness-110',
        link: 'h-auto min-h-0 bg-transparent p-0 text-[var(--accent-ink)] underline-offset-4 hover:underline dark:text-[var(--accent)]',
      },
      size: {
        sm: 'min-h-[44px] px-2.5 text-xs',
        default: 'min-h-[44px] px-3.5',
        lg: 'min-h-[48px] px-5 text-base',
        icon: 'min-h-[44px] min-w-[44px] p-0',
      },
    },
    defaultVariants: { variant: 'default', size: 'default' },
  },
);

export interface ButtonProps
  extends React.ButtonHTMLAttributes<HTMLButtonElement>,
    VariantProps<typeof buttonVariants> {
  asChild?: boolean;
}

function Button({ className, variant, size, asChild = false, ...props }: ButtonProps) {
  const Comp = asChild ? SlotPrimitive.Slot : 'button';
  return (
    <Comp
      data-slot="button"
      className={cn(buttonVariants({ variant, size }), className)}
      {...(Comp === 'button' ? { type: props.type ?? 'button' } : {})}
      {...props}
    />
  );
}

export { Button, buttonVariants };
