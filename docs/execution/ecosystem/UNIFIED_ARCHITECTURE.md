# Unified Architecture — One Platform, Three Experiences

> Status: design record (implements nothing by itself). Every "exists" claim verified
> 2026-11-15 (code read or live test); everything else is explicitly marked NEW.

## Principle

Modular monolith, same process, same database, three shell experiences over a
shared kernel. No second app, no parallel identity, no competing event bus.

## Runtime topology (single deployable)

```
Browser (SPA, served by the API itself)
  ├─ /welcome · /login · /register · /gate        (public)
  ├─ /portal/*  → PortalShell   (dentist/clinic, clinic-scoped token)
  ├─ /patient/* → PatientShell  (NEW; patient-scoped token, mirrors PortalShell)
  └─ /org/:orgId/* → AppShell   (lab staff, full membership token)
API (ASP.NET Core, same host serves SPA + /api/v1 + /health)
  ├─ MembershipScopeMiddleware (per-request scope re-check, never trust claims)
  ├─ Permission policies perm:* + AllowMemberless / AllowPatient markers
  └─ Outbox relay + scheduler + job runner (existing background workers)
SQL Server (one logical database per environment; Dev = single dev DB)
Ollama loopback LLM (optional provider; deterministic default always works)
```

## Shared kernel (reuse, don't duplicate)

Identity (users, credentials, tokens, lockout), organizations/memberships/roles,
audit log, files/assets store, notifications core (recipient-agnostic rows),
outbox + background jobs, automation engine (deterministic), AI provider
abstraction + grounded composition, i18n dictionaries, design tokens, PWA shell.

## Experience shells (separate UI, shared services)

| Shell | Principal | Scope source (server-side) | May see |
|---|---|---|---|
| AppShell (exists) | lab staff member | `MembershipContext` full | everything the permission set allows |
| PortalShell (exists) | clinic user | `DentistPortalScope` row re-read per request | scoped cases/orders/catalog subset; never prices, staff, other clinics |
| PatientShell (NEW) | patient (+guardian delegates) | NEW `PatientScope` row re-read per request | only consented, visibility-flagged own data |

## Bounded contexts and owners

Identity/Org (A-Arch), Patient Identity+Relationships (NEW, A-Arch), Clinical
(staff UI exists; patient views NEW), Lab ops (exists), Cases (exists),
Documents (exists infra; patient grants NEW), Messaging (extend collaboration
core with patient threads; NOT a second chat system), Notifications (extend
recipient model + real provider behind interface), Scheduling (production
engine exists; patient booking is a NEW bounded context on top), Finance
(exists; patient-scoped read + validated provider callbacks), AI (shared
registry, per-experience entry points), Learning (NEW, shared infra),
Analytics (aggregates only, tenant-scoped).

## Explicit non-duplication rules

1. One identity table set; patients are users + profile/relationship rows.
2. One notification pipeline (outbox → relay → channel senders); add channels, not pipelines.
3. One automation engine; patient workflows are templates + actions, not a new runner.
4. One portal pattern (`PortalShell` layout, `BrandingProvider`, scope-store + blind-404 conventions); new `PatientShell` copies the pattern, never branches `PortalShell`.
5. One i18n system (`patientStrings.ts` added, not a new framework).
6. One PWA manifest/service worker (bump cache version on release).
