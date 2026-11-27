# Tablet Navigation UX Specification (Batch107)

Breakpoints: `md` (768px) sidebar appears; `lg` (1024px→ actually 1280 via `useWideScreen`) full expansion + drawer moves to mobile-only.

- 768–1280: forced icon rail (76px) + compact topbar with hamburger (visible `md..lg`) + drawer on demand (`lg:hidden` backdrop). No overlap, no horizontal overflow (verified 834×1112 EN + FA).
- Rail on tablet hides expand/search dead-ends (`canExpand=false`); the palette button stays for global search; drawer provides labels + search.
- Below 768: mobile composition (topbar + bottom nav + More drawer).
- 1280+: full desktop sidebar (expanded or user-collapsed).
- Resize behavior: `matchMedia('(min-width: 1280px)')` listener, no device detection, no remount of nav list on breakpoint change (aside persists; only width class flips).
