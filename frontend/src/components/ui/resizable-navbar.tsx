"use client";

import { cn } from "@/lib/utils";
import { Menu, X } from "lucide-react";
import {
  motion,
  AnimatePresence,
  useScroll,
  useMotionValueEvent,
  useReducedMotion,
} from "motion/react";

import React, { useRef, useState } from "react";

interface NavbarProps {
  children: React.ReactNode;
  className?: string;
}

interface NavBodyProps {
  children: React.ReactNode;
  className?: string;
  visible?: boolean;
  /** "auto" keeps the original light frosted pill; "midnight" tints the
   *  scrolled pill for dark brand surfaces (blur + ring stay identical). */
  tone?: "auto" | "midnight";
}

interface NavItemsProps {
  items: {
    name: string;
    link: string;
  }[];
  className?: string;
  onItemClick?: () => void;
  /** Currently active href (scroll-spy). Renders white text + aria-current. */
  activeHref?: string;
  /** Extra inline content rendered after the links (e.g. a "More" menu trigger). */
  extra?: React.ReactNode;
  /** "midnight" renders the hover pill + link tones for dark brand surfaces. */
  tone?: "auto" | "midnight";
}

interface MobileNavProps {
  children: React.ReactNode;
  className?: string;
  visible?: boolean;
  /** "midnight" tints the scrolled bar for dark brand surfaces. */
  tone?: "auto" | "midnight";
}

interface MobileNavHeaderProps {
  children: React.ReactNode;
  className?: string;
}

interface MobileNavMenuProps {
  children: React.ReactNode;
  className?: string;
  isOpen: boolean;
  onClose: () => void;
}

/**
 * Resizable navbar — the bar is full-width at the top of the page and springs
 * into a compact floating pill once the page scrolls past ~100px.
 *
 * Adaptation notes (kept faithful where it shows):
 * - RTL: physical `space-x`/`mr`/`paddingRight` from the original are replaced
 *   with logical properties (`me-*`, `paddingInline`), so the effect mirrors
 *   in fa/ar without duplicating math.
 * - `NavItems` accepts an `activeHref` (scroll-spy) and an `extra` slot so a
 *   "More" menu trigger can ride inline with the links.
 * - `NavbarLogo` takes a local `src`/`name` instead of hotlinking a demo
 *   image, so the boot chunk never depends on a third-party CDN.
 * - `MobileNavToggle` is a real 44px button with an accessible name (the
 *   original renders a bare icon, which is not keyboard-focusable).
 * - All springs collapse to `duration: 0` under `prefers-reduced-motion`.
 */
export const Navbar = ({ children, className }: NavbarProps) => {
  const ref = useRef<HTMLDivElement>(null);
  const { scrollY } = useScroll({
    target: ref,
    offset: ["start start", "end start"],
  });
  const [visible, setVisible] = useState<boolean>(false);

  useMotionValueEvent(scrollY, "change", (latest) => {
    if (latest > 100) {
      setVisible(true);
    } else {
      setVisible(false);
    }
  });

  return (
    <motion.div
      ref={ref}
      // Sticky (not fixed): the bar sits in flow at the top and sticks to the
      // viewport top. The inner body floats once `visible` flips.
      className={cn("sticky inset-x-0 top-0 z-40 w-full", className)}
    >
      {React.Children.map(children, (child) =>
        React.isValidElement(child)
          ? React.cloneElement(
              child as React.ReactElement<{ visible?: boolean }>,
              { visible },
            )
          : child,
      )}
    </motion.div>
  );
};

export const NavBody = ({ children, className, visible, tone = "auto" }: NavBodyProps) => {
  const reduce = useReducedMotion();
  const frosted =
    tone === "midnight"
      ? "border border-[var(--m-night-line)] bg-[rgb(8_18_38/0.82)]"
      : "bg-white/80 dark:bg-neutral-950/80";
  return (
    <motion.div
      data-testid="navbar-body"
      animate={{
        backdropFilter: visible ? "blur(10px)" : "none",
        boxShadow: visible
          ? "0 0 24px rgba(34, 42, 53, 0.06), 0 1px 1px rgba(0, 0, 0, 0.05), 0 0 0 1px rgba(34, 42, 53, 0.04), 0 0 4px rgba(34, 42, 53, 0.08), 0 16px 68px rgba(47, 48, 55, 0.05), 0 1px 0 rgba(255, 255, 255, 0.1) inset"
          : "none",
        width: visible ? "40%" : "100%",
        y: visible ? 20 : 0,
      }}
      transition={
        reduce ? { duration: 0 } : { type: "spring", stiffness: 200, damping: 50 }
      }
      style={{
        minWidth: "800px",
      }}
      className={cn(
        "relative z-[60] mx-auto hidden w-full max-w-7xl flex-row items-center justify-between self-start rounded-full bg-transparent px-4 py-2 xl:flex dark:bg-transparent",
        visible && frosted,
        className,
      )}
    >
      {children}
    </motion.div>
  );
};

export const NavItems = ({
  items,
  className,
  onItemClick,
  activeHref,
  extra,
  tone = "auto",
}: NavItemsProps) => {
  const [hovered, setHovered] = useState<number | null>(null);
  const hoverPill =
    tone === "midnight" ? "bg-white/10" : "bg-gray-100 dark:bg-neutral-800";

  return (
    <motion.div
      onMouseLeave={() => setHovered(null)}
      className={cn(
        "absolute inset-0 hidden flex-1 flex-row items-center justify-center gap-2 text-sm font-medium transition duration-200 xl:flex",
        tone === "midnight"
          ? "text-[var(--m-night-body)] hover:text-white"
          : "text-zinc-600 hover:text-zinc-800",
        className,
      )}
    >
      {items.map((item, idx) => {
        const active = activeHref === item.link;
        return (
          <a
            key={`link-${idx}`}
            href={item.link}
            data-t={item.name}
            data-href={item.link}
            onMouseEnter={() => setHovered(idx)}
            onClick={onItemClick}
            aria-current={active ? "true" : undefined}
            className={cn(
              "m-roll relative z-[1] whitespace-nowrap px-4 py-2 text-[0.86rem] font-semibold transition-colors",
              tone === "midnight"
                ? active
                  ? "text-white"
                  : "text-[var(--m-night-body)] hover:text-white"
                : active
                  ? "text-neutral-900 dark:text-white"
                  : "text-neutral-600 dark:text-neutral-300",
            )}
          >
            {hovered === idx && (
              <motion.div
                layoutId="hovered"
                className={cn("absolute inset-0 h-full w-full rounded-full", hoverPill)}
              />
            )}
            <span className="m-roll-t relative z-20">{item.name}</span>
          </a>
        );
      })}
      {extra}
    </motion.div>
  );
};

export const MobileNav = ({ children, className, visible, tone = "auto" }: MobileNavProps) => {
  const reduce = useReducedMotion();
  const frosted =
    tone === "midnight"
      ? "border border-[var(--m-night-line)] bg-[rgb(8_18_38/0.82)]"
      : "bg-white/80 dark:bg-neutral-950/80";
  return (
    <motion.div
      data-testid="navbar-mobile"
      animate={{
        backdropFilter: visible ? "blur(10px)" : "none",
        boxShadow: visible
          ? "0 0 24px rgba(34, 42, 53, 0.06), 0 1px 1px rgba(0, 0, 0, 0.05), 0 0 0 1px rgba(34, 42, 53, 0.04), 0 0 4px rgba(34, 42, 53, 0.08), 0 16px 68px rgba(47, 48, 55, 0.05), 0 1px 0 rgba(255, 255, 255, 0.1) inset"
          : "none",
        width: visible ? "90%" : "100%",
        paddingInline: visible ? "12px" : "0px",
        borderRadius: visible ? "4px" : "2rem",
        y: visible ? 20 : 0,
      }}
      transition={
        reduce ? { duration: 0 } : { type: "spring", stiffness: 200, damping: 50 }
      }
      className={cn(
        "relative z-50 mx-auto flex w-full max-w-[calc(100vw-2rem)] flex-col items-center justify-between bg-transparent px-0 py-2 xl:hidden",
        visible && frosted,
        className,
      )}
    >
      {children}
    </motion.div>
  );
};

export const MobileNavHeader = ({
  children,
  className,
}: MobileNavHeaderProps) => {
  return (
    <div
      className={cn(
        "flex w-full flex-row items-center justify-between",
        className,
      )}
    >
      {children}
    </div>
  );
};

export const MobileNavMenu = ({
  children,
  className,
  isOpen,
  onClose,
}: MobileNavMenuProps) => {
  React.useEffect(() => {
    if (!isOpen) return;
    const onKey = (event: KeyboardEvent) => {
      if (event.key === "Escape") onClose();
    };
    document.addEventListener("keydown", onKey);
    return () => document.removeEventListener("keydown", onKey);
  }, [isOpen, onClose]);
  return (
    <AnimatePresence>
      {isOpen && (
        <motion.div
          initial={{ opacity: 0 }}
          animate={{ opacity: 1 }}
          exit={{ opacity: 0 }}
          className={cn(
            "absolute inset-x-0 top-16 z-50 flex w-full flex-col items-start justify-start gap-4 rounded-lg bg-white px-4 py-8 shadow-[0_0_24px_rgba(34,_42,_53,_0.06),_0_1px_1px_rgba(0,_0,_0,_0.05),_0_0_0_1px_rgba(34,_42,_53,_0.04),_0_0_4px_rgba(34,_42,_53,_0.08),_0_16px_68px_rgba(47,_48,_55,_0.05),_0_1px_0_rgba(255,_255,_255,_0.1)_inset] dark:bg-neutral-950",
            className,
          )}
        >
          {children}
        </motion.div>
      )}
    </AnimatePresence>
  );
};

export const MobileNavToggle = ({
  isOpen,
  onClick,
  label,
  controls,
  expanded,
  className,
}: {
  isOpen: boolean;
  onClick: () => void;
  label: string;
  controls?: string;
  expanded?: boolean;
  className?: string;
}) => {
  const Icon = isOpen ? X : Menu;
  return (
    <button
      type="button"
      onClick={onClick}
      aria-label={label}
      aria-expanded={expanded ?? isOpen}
      aria-controls={controls}
      className={cn(
        "inline-flex min-h-[44px] min-w-[44px] items-center justify-center text-black dark:text-white",
        className,
      )}
    >
      <Icon aria-hidden className="h-5 w-5" />
    </button>
  );
};

export const NavbarLogo = ({
  src = "/icons/icon-192.png",
  name = "Startup",
  href = "#",
}: {
  src?: string;
  name?: string;
  href?: string;
}) => {
  return (
    <a
      href={href}
      className="relative z-20 me-4 flex items-center gap-2 px-2 py-1 text-sm font-normal text-black"
    >
      <img src={src} alt="" width={30} height={30} />
      <span className="font-medium text-black dark:text-white">{name}</span>
    </a>
  );
};

export const NavbarButton = ({
  href,
  as: Tag = "a",
  children,
  className,
  variant = "primary",
  ...props
}: {
  href?: string;
  as?: React.ElementType;
  children: React.ReactNode;
  className?: string;
  variant?: "primary" | "secondary" | "dark" | "gradient";
} & (
  | React.ComponentPropsWithoutRef<"a">
  | React.ComponentPropsWithoutRef<"button">
)) => {
  const baseStyles =
    "px-4 py-2 rounded-md bg-white button bg-white text-black text-sm font-bold relative cursor-pointer hover:-translate-y-0.5 transition duration-200 inline-block text-center";

  const variantStyles = {
    primary:
      "shadow-[0_0_24px_rgba(34,_42,_53,_0.06),_0_1px_1px_rgba(0,_0,_0,_0.05),_0_0_0_1px_rgba(34,_42,_53,_0.04),_0_0_4px_rgba(34,_42,_53,_0.08),_0_16px_68px_rgba(47,_48,_55,_0.05),_0_1px_0_rgba(255,_255,_255,_0.1)_inset]",
    secondary: "bg-transparent shadow-none dark:text-white",
    dark: "bg-black text-white shadow-[0_0_24px_rgba(34,_42,_53,_0.06),_0_1px_1px_rgba(0,_0,_0,_0.05),_0_0_0_1px_rgba(34,_42,_53,_0.04),_0_0_4px_rgba(34,_42,_53,_0.08),_0_16px_68px_rgba(47,_48,_55,_0.05),_0_1px_0_rgba(255,_255,_255,_0.1)_inset]",
    gradient:
      "bg-gradient-to-b from-blue-500 to-blue-700 text-white shadow-[0px_2px_0px_0px_rgba(255,255,255,0.3)_inset]",
  };

  return (
    <Tag
      href={href || undefined}
      className={cn(baseStyles, variantStyles[variant], className)}
      {...props}
    >
      {children}
    </Tag>
  );
};
