# Phase 36 — Communication

## Actual channels (verified)

| Channel | Actual state | Phase 36 claim |
|---|---|---|
| In-app notifications | Existing notification service/store and unread count | Reused; no change |
| Case notes | Portal/lab case notes; customer-visible subset | Reused; no change |
| Email confirmation / invitations | Development file inbox (`dev-inbox`) writes a file; no external provider delivery receipt | Development helper only |
| SMS/OTP | Existing dev/logging sender and OTP infrastructure | Not a customer communication center |
| Email/SMS provider delivery | No configured provider delivery confirmation in this environment | **Not claimed** |
| Push | Not verified | **Not claimed** |

The platform does not currently expose a general customer conversation
aggregate with message/delivery states. `ClinicNote` is internal-only; case notes
are case-bound and are not a general conversation model.

## Internal vs customer-visible separation

- `ClinicNote` is internal by construction; no portal endpoint reads it.
- The new account history is internal (`crm.CustomerAccountEvents`); no portal
  endpoint exposes it.
- Case notes remain the existing customer-visible communication path, filtered
  by the portal service.
- No internal search/document endpoint was added that could leak notes.

## Templates and delivery

No template/versioning or provider-delivery model was added. The dev invitation
file is not proof of email delivery. No message is marked delivered, read or
acknowledged in Phase 36.

## Recipient authorization

The existing membership/invitation flow validates the recipient. Account owner
assignment does not send a message. No new notification recipient path exists.

## Future work

- Conversation aggregate with participants and typed source references.
- Internal note vs customer message API/projection separation beyond case notes.
- Provider adapters with queued/submitted/accepted/delivered/failed states.
- Inbound replies, duplicate webhook handling and idempotent retries.
- Template versioning/localization and preference enforcement.

Until then, the product must not present a channel as provider-confirmed.
