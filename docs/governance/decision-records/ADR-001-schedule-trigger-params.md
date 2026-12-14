# ADR-001 — Schedule trigger parameters are editable in AutomationBuilder

Status: accepted. Date: 2026-11-16 (Phase 7, verified Phase 8–10).

Context: `AutomationGraphEngine.Validate` requires `time` (HH:mm) and
`timezone` for schedule triggers, but the trigger-node config panel only
rendered a disabled trigger select. Schedule automations could never validate
from the UI — a load-bearing gap, not a cosmetic one.

Decision: add `time` (`type="time"`), `timezone` (IANA text + datalist), and
`weekday` (localized select, weekly only) inputs to the trigger panel; default
new schedule graphs to `09:00`/`UTC`/`weekday=1`; add i18n keys
(`autoTime/autoTimezone/autoWeekday`) in all four locales.

Consequences: backend contract unchanged; validation now reachable from the
UI; covered by `e2e/automation-schedule-params.spec.ts` (invalid without
params → valid with params).
