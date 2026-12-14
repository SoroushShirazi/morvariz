# Component Refactoring Register (Batch103)

Considered: (1) Split CaseDetailBody (large file) — REJECTED: cohesive single-case aggregate, sections composed not duplicated; split would scatter one workflow. (2) Generic table framework — REJECTED: server-driven tables differ per domain; PAGE_SIZES + Section pattern already shared. (3) More ui.tsx primitives — REJECTED: current set covers needs; no dozens-of-props generics. (4) Palette record groups for partners/docs/courses — ACCEPTED earlier (BatchUX, verified). Net product change this batch: none (no demonstrated defect).
