# Phase 36 — Operations

## Open a customer account

1. Create the clinic in **Clinics** (`crm.write`). The customer account is
   created automatically with status `Onboarding`.
2. Open **Customer accounts**, search by clinic name or customer code.
3. Open the account and set the organization's customer code and account type.
4. Review **Possible duplicate accounts**. Exact matching only; confirm manually.
   Automatic merge is not available.
5. Assign a relationship owner from active members, with a reason.

## Verify and activate

1. Record an internal verification note and choose **Mark verified**.
   This records an explicit internal review; it does not claim legal/professional
   verification.
2. Use **Submit for verification** to move `Onboarding → PendingVerification`.
3. Use **Activate** when the clinic is active and verification is `Verified`.
   Activation records the first activation timestamp.
4. If a mistake is found, use **Reset verification** while the account is
   Onboarding/Pending only; active accounts must be restricted/closed first.

## Restrict, close, reopen

- **Restrict**, **Mark dormant** and **Close account** require a reason and
  `crm.deactivate` authority.
- A closed account keeps all history; `Close` is not deletion.
- **Reopen** requires a reason, active clinic and current verification.
- Account lifecycle is CRM metadata; it does **not** yet suspend the portal.
  Portal access remains membership/portal-scope controlled.

## Permissions

- `crm.read` — view accounts.
- `crm.write` — code/type, owner, verification, onboarding/verification steps.
- `crm.deactivate` — restrict/dormant/close/reopen.
- `users.read` — member directory for owner selection (otherwise the membership
  id can be entered manually in the UI).

## Duplicate warnings

Candidates use exact normalized name, customer code, email or phone. They are
review links only. Do not merge records manually outside an approved future
workflow; no merge endpoint exists.

## Troubleshooting

- 404: account belongs to another tenant or does not exist.
- 409: illegal lifecycle transition, duplicate customer code, closed-account
  mutation, or concurrent update.
- 403: missing `crm.write`/`crm.deactivate`, or organization suspended.
- Empty member directory: requires `users.read`; enter the membership id.
- Account activation refuses: verify the account and reactivate the clinic first.
