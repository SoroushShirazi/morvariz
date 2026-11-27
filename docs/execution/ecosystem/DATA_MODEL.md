# Patient Data Model (additive design — NOT implemented yet)

> Extends DATA_RELATIONSHIPS.md. Naming follows repo conventions
> (`patient.*` schema, Guid keys, `OrgId`-style tenant key where org-scoped).
> All tables get EF configurations + indexes; migrations additive + tested.

## New tables

- `patient.Profiles(ProfileId PK, UserId unique→identity.Users, DisplayName, Locale, TimeZone, AvatarAssetId?, VerificationState, CreatedAtUtc, RowVersion)`
- `patient.ClinicLinks(LinkId PK, ProfileId, OrgId, ClinicId, State, VerifiedAtUtc?, VerifiedByMembershipId?, ExpiresAtUtc?, CreatedAtUtc)` — index (ProfileId, State); index (OrgId, ClinicId, State).
- `patient.Consents(ConsentId PK, ProfileId, DocKey, DocVersion, Status, SignedAtUtc?, Method, ScopeJson, WithdrawnAtUtc?)` — index (ProfileId, DocKey, DocVersion).
- `patient.FamilyLinks(LinkId PK, GuardianProfileId, DependentProfileId, Relation, ScopeJson, ExpiresAtUtc?, RevokedAtUtc?, CreatedAtUtc)` — unique (Guardian, Dependent) where not revoked.
- `clinical.Records(RecordId PK, OrgId, ProfileId?, CaseId?, Kind, Title, BodyRef?, Visibility, CreatedByMembershipId, CreatedAtUtc, SupersedesId?)` — patient reads only `Visibility='patient-visible'` + active link.
- `clinical.TimelineEvents` — derived read model (no separate writes): case events + treatment + delivery milestones already in audit/case tables, filtered per visibility.
- `patient.Documents` — reuse files/assets tables + `Visibility` + `patient.Shares(GrantId, AssetId, ProfileId, ExpiresAtUtc, RevokedAtUtc)`.
- `patient.Appointments(AppointmentId PK, OrgId, ClinicId, ProfileId?, SlotStartUtc, SlotEndUtc, Status, ServiceKey, CreatedBy, Version ROWVERSION)` — optimistic concurrency for double-book prevention.
- `patient.Messages` — extend collaboration core with `(ClinicId, ProfileId)` threads (no second chat system).
- `patient.Reminders(ReminderId PK, ProfileId, Kind, DueAtUtc, Channel, State, SnoozedUntilUtc?)` — fed by scheduler/outbox, never by direct timers.
- `patient.LearningProgress(ProfileId, LessonKey, State, UpdatedAtUtc)` + `patient.TipState` (dismissed/bookmarked per tip).

## Invariants

- Every patient row resolves to exactly one `identity.Users` row; deleting a user cascades per retention policy doc (legal review required before implementing hard delete).
- `ClinicId` always validated against an org the clinic belongs to; roster checks mirror the invitation path.
- No `PatientRef` parsing anywhere; the opaque case field stays internal.
- Migrations: one per bounded area (identity → relationships → clinical → appointments → messaging → consent → learning), each independently applicable and tested.
