# Application Shell (MP01)

As built: topbar (global search Ctrl+K, notifications, lang, theme, density, profile), shell aside (brand + collapse + search + palette + groups + footer), content column, bottom nav (<md), drawer (<lg). Breakpoints: rail <1280 (forced) or user-collapsed; drawer trigger bottom-nav (mobile) / topbar hamburger (tablet). Alt: `md:flex` aside, `lg:hidden` drawer chrome.

MP01 evaluation: meets §6.1/6.3/6.4 (breadcrumbs excepted — see audit P3). No shell changes made; shell churn would invalidate the 70+ green shell/nav specs.
