# Domain Boundaries — One Platform, Three Experiences

> Verified 2026-11-15 against `src/DentalLab.Domain`, `Application`, `Infrastructure`
> (`OperationsDbContext`, configurations), and the running API. Patient domain: NONE
> exists today (only opaque `Case.PatientRef`, never parsed). Customer = clinic (B2B).

## Ownership map (domain → owns → may read)

| Domain | Owns (writes) | May read (explicitly granted) |
|---|---|---|
| Identity & Access | users, credentials, tokens, lockouts, invitations | nothing cross-domain except user existence checks |
| Organizations & Memberships | orgs, branches, memberships, roles, permissions | identity (user refs only, by Id) |
| Patient Identity (NEW) | patient profiles, verification state, consent records | identity (account link by Id only) |
| Patient-Clinic Relationships (NEW) | connection requests, linkages, scope, expiry | organizations (org existence), identity (user refs) |
| Dental (clinic-side) | cases, intake, prescriptions, appointments* (*to verify: no Appointment entity found yet — confirm in A-inventory round 2) | patient profile (explicitly shared fields only) |
| Laboratory | catalog, queue, production, QC, shipments, inventory, equipment | cases (submitted subset), NEVER patient internals beyond what the case carries |
| Clinical Records (NEW) | observations, diagnoses, treatment plans, visibility flags | case refs, patient profile (scoped) |
| Documents & Files | blobs, versions, metadata, share links, audit | owning domain must authorize each access |
| Messaging (NEW) | threads scoped to (clinic, patient|dentist), attachments | notifications (send requests only) |
| Notifications | templates, preferences, dispatch log, outbox relay | events from other domains (no clinical content in payloads beyond references) |
| Consent & Privacy (NEW) | consent docs versions, signatures, withdrawals | all domains must check before disclosure |
| Finance | invoices, payments, reconciliations, dunning | cases (for billing refs), patients (their own invoices only) |
| AI Platform | providers, prompts, usage, evaluations, audit | scoped retrieval through owning domains ONLY (never direct tables) |
| Workflow Automation | definitions, versions, executions | event bus + owning-domain APIs |
| Learning | articles, paths, progress, glossary | nothing clinical |
| Analytics | aggregates, dashboards | read models with tenant scope enforced |

## Rules (non-negotiable)

1. No second identity system: patients are `identity.Users` + a `patient` profile/relationship layer, NOT a parallel auth stack.
2. No second database: patient tables live in the same `OperationsDbContext` under explicit schema (e.g. `patient.*`), additive migrations only.
3. No duplicate notification/messaging/event bus: extend the existing outbox relay + notification center.
4. Portal pattern (scoped shell + server-forced scope) is REUSED for a new `PatientShell`; `PortalShell` itself is NOT extended with patient branches.
5. `Case.PatientRef` stays opaque and internal; the patient-visible record is the NEW consented profile — never auto-derived from the ref string.
6. Cross-domain reads go through application services with permission checks; direct DbSet access across bounded contexts is forbidden in new code.
