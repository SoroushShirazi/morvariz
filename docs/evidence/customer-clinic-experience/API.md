# Phase 36 — API

All routes are authenticated, tenant-scoped and server-authorized. Errors use the
existing problem+json shape; cross-tenant records are blind 404s.

## Account creation

Account creation is the existing clinic creation flow:

`POST /api/v1/orgs/{orgId}/clinics` — permission `crm.write`.

The clinic is created and its `CustomerAccount` profile (`Onboarding`,
`Unverified`) plus `Created` event are added in the same unit of work. There is
no second create-account route.

## Customer accounts

| Method | Path | Permission | Purpose |
|---|---|---|---|
| GET | `/api/v1/orgs/{orgId}/customer-accounts?q=&status=&page=&pageSize=` | `crm.read` | Search/filter accounts (joined clinic name) |
| GET | `/api/v1/clinics/{clinicId}/customer-account` | `crm.read` | Account for a clinic |
| GET | `/api/v1/customer-accounts/{accountId}` | `crm.read` | Detail, duplicates, last 50 events |
| PUT | `/api/v1/customer-accounts/{accountId}` | `crm.write` | Customer code and account type |
| POST | `/api/v1/customer-accounts/{accountId}/owner` | `crm.write` | Assign relationship owner |
| POST | `/api/v1/customer-accounts/{accountId}/verification` | `crm.write` | Set explicit verification |
| POST | `/api/v1/customer-accounts/{accountId}/lifecycle` | service-selected `crm.write` / `crm.deactivate` | Explicit lifecycle transition |

### Update body

```json
{ "customerCode": "C-100", "accountType": "Clinic | ClinicGroup" }
```

- Code ≤40 chars, optional, unique per org when set; immutable after closure.
- Type is a label in this slice; no hierarchy/permission inheritance.

### Owner body

```json
{ "ownerMembershipId": "uuid", "reason": "3-500 char reason" }
```

Owner must be an active member of the org. Same-owner assignment is rejected.

### Verification body

```json
{ "state": "Verified | Unverified", "note": "3-500 char note" }
```

Unverifying an Active/Restricted/Dormant account is a conflict; close/restrict
first. Closed accounts cannot change verification.

### Lifecycle body

```json
{ "toStatus": "Onboarding | PendingVerification | Active | Restricted | Dormant | Closed", "reason": "required for high-impact transitions" }
```

The service applies the lifecycle matrix, verification prerequisite, clinic
active check, reason length and row-version conflict handling. A generic status
update cannot bypass these rules.

### Detail response (shape)

```json
{
  "accountId": "uuid",
  "clinicId": "uuid",
  "clinicName": "Clinic name",
  "clinicIsActive": true,
  "accountType": "Clinic",
  "customerCode": "C-100",
  "status": "Active",
  "verificationState": "Verified",
  "ownerMembershipId": "uuid|null",
  "activatedAtUtc": "2026-11-09T...",
  "createdAtUtc": "...",
  "updatedAtUtc": "...",
  "duplicates": [{ "accountId": "uuid", "clinicId": "uuid", "clinicName": "Similar", "reasons": "email,phone" }],
  "history": [{ "eventId": "uuid", "eventType": "StatusChanged", "fromValue": "PendingVerification", "toValue": "Active", "note": null, "actorMembershipId": "uuid", "createdAtUtc": "..." }]
}
```

## Errors

- 400 validation (shape, reason, code, verification, transition).
- 401 unauthenticated.
- 403 permission/tenant path mismatch or suspended organization writes.
- 404 unknown/foreign account or clinic.
- 409 illegal transition, duplicate customer code, concurrent update, closed
  account mutation.

## Not added

No account-level service-request, conversation, document-share, quote, portal or
merge/split endpoint is claimed.
