# Component Inventory (MP01 — `frontend/src/components/ui.tsx` + shell)

Page, Section, Button/SecondaryButton, TextInput, Select, Field, Dialog/ConfirmDialog/ReasonDialog, Drawer (drawer pattern in layout), Tabs (page-level), Tooltip (native title in rail; custom where needed), Popover, Toast (sparingly — mutations refresh data), Empty, Skeleton, ErrorBox, StatusText, Timeline, Pill, Avatar/initials, Icon button, Action menu (row-level), FilePreviewDialog, BrandMark, Breadcrumb: **absent** (see audit P3).

Rules (enforced by review, not new abstractions): one kit, no per-module duplicates found; props include a11y (labels, roles) + responsive behavior; no wrapper proliferation introduced in MP01.
