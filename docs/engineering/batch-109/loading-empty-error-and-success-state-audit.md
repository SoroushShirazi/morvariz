# Loading / Empty / Error / Success State Audit (Batch109)

Pattern (shared kit, verified on every reviewed page): Skeleton → data/Empty → ErrorBox+retry → persisted lists + history + next action. Empty states instruct (Studio: "Pick a file from this case…"; case readiness lists exact warnings; work queue explains filters). Errors are problem+json surfaced with retry (no stack traces; `failed && !ready` gate keeps dashboards from blanking on partial failure). Success = new persisted state visible in list + timeline (no toast-only flows found).

Unsaved-changes guards: Studio has `has-unsaved` session awareness (sessions draft note), forms use dirty-aware dialogs where destructive; navigation never blocks when clean. No data-loss paths found in V1 flows.
