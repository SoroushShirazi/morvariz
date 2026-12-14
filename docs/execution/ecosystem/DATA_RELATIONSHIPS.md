# Data Relationships — Verified Core + Patient Extension Design

## Verified today (backend inventory 2026-11-15)

- `org.Organizations(OrgId)` ← `identity.Memberships(UserId, OrgId, BranchId)` ← `identity.Users`; roles via `OrgRoles` + `MembershipRoleGrants`; owner via `OwnerMembershipId`.
- `crm.Clinics(ClinicId, OrgId)` ← `crm.Dentists(ClinicId)` (Guid refs, no FK per ADR-0008); `crm.CustomerAccounts` 1:1 to Clinic (customer = clinic, NOT patient).
- `cases.Cases(OrgId, ClinicId, DentistId?, PatientRef nvarchar(100) opaque)`; indexes on (Org,Number), (Org,Clinic), (Org,Status).
- `identity.DentistPortalScopes(MembershipId, OrgId, ClinicId)` — the clinic-scoped principal model to copy for patient scoping.
- Outbox relay + background jobs exist (`dentalab.outbox.dispatched` observed live).
- **Absent (verified by domain-wide grep):** Patient, Person, FamilyMember, Guardian, Appointment, Treatment, ClinicalRecord, DentalHistory, PatientConsent tables.

## Patient extension (DESIGN — not yet implemented)

New `patient.*` tables, all additive, all with `OrgId`-style tenant key where org-scoped or patient-key where personal:

- `patient.Profiles(UserId unique → identity.Users, display name, locale, timezone, avatar ref, verification state)`
- `patient.ClinicLinks(ProfileId, OrgId, ClinicId, state: invited|pending|active|suspended|revoked|expired, verifiedAt, verifiedBy)`
- `patient.Consents(ProfileId, DocKey, DocVersion, status, signedAt, method, scope, WithdrawnAt)`
- `patient.FamilyLinks Guardian→Dependent (ProfileId, DependentProfileId, relation, scope JSON, expiresAt, audit)`
- `patient.Documents` reuses files/assets infra with `Visibility` enum (patient-visible | dentist-only | internal) + share grants with expiry — NO public URLs.
- Clinical records live in the CLINIC domain (`clinical.*`, new) with per-record visibility flags; patients read only `patient-visible` rows through the relationship scope.
- Appointments: verify first whether a hidden appointment model exists (domain grep found none); if absent, new `scheduling.Appointments` scoped to (OrgId, ClinicId, ProfileId?) with dentist-side management + patient request flow.

## Relationship rules (from prompt §4, adopted)

- Patient↔dentist↔clinic↔lab linked ONLY through the case + explicit relationship rows; membership NEVER implies record access.
- Family link ≠ clinical access; adolescent privacy preserved via scoped grants.
- Revoked/expired links deny reads immediately; history retained, not rewritten.
- `PatientRef` (opaque string) is never parsed, never shown to patients, never used as identity.
