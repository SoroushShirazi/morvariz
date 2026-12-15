# 08 — P1-7: new permission scopes had no client label

## Defect

The H1/H3 work introduced three new authorization scopes:

| Scope | Introduced by |
|---|---|
| `retention.manage` | H1 (retention hold release) |
| `reports.view` | H3 (saved/report reads) |
| `reports.manage` | H3 (report definition/execute writes) |

`frontend/scripts/check-permissions.mjs` requires **every** backend scope to
have a human label in `frontend/src/lib/permissionLabels.ts` and a dictionary
key in all four locales. The build gate failed because `reports.manage` had no
label, which would have rendered a raw `perm_...` key in the role editor.

## Fix

`frontend/src/lib/permissionLabels.ts`
* `:150` `'reports.manage': 'perm_reports_manage'`
* `:147` `'reports.view': 'perm_reports_view'`
* `:181` `'retention.manage': 'perm_retention_manage'`

`frontend/src/i18n/strings.ts` — `perm_reports_manage` in all four dictionaries:

| Locale | Copy |
|---|---|
| fa | مدیریت گزارش‌ها |
| en | Manage reports |
| ar | إدارة التقارير |
| de | Berichte verwalten |

`reports.view` and `retention.manage` already had copy; the mapping is now
explicitly verified by the gate rather than assumed.

## Evidence

```text
$ node scripts/check-permissions.mjs
permissions: 141 scopes labelled in all locales (fa 141/141, en 141/141, ar 141/141, de 141/141).
perm exit=0
```

`npm run verify` (which runs `check-permissions` via `check:i18n`) → exit 0.

## Status

**FIXED**. Every authorization scope the API enforces now has a localized label
in all four locales; a future scope cannot ship without one.
