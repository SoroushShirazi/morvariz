# Feature 40 — EMAIL-BRANDING.md

## Reality of the email subsystem (verified)

No SMTP provider, no HTML templates, no background mailer. Outbound mail
= `IUserTokenSender`: `FileDevInbox` (dev file outbox) and `LoggingSender`
(prod, delivery=manual). Only token emails exist: invitation (org-aware),
password reset and email confirmation (user-level, no org context).

## What email branding means here (no over-claiming)

- **Shared renderer**: `BrandedEmailComposer` (subject + plain-text body,
  en/fa, masked tokens, org display name, optional footer, optional portal
  URL, automated-message fallback footer).
- **Integration point**: invitation emails carry the *published* org display
  name in the existing `Org:` line (`MembershipService` resolves it
  best-effort, LegalName fallback; branding can never break invitations).
- **Preview**: `GET .../email/preview?template=&lang=&draft=` renders the
  composed text from draft/published/fallback with synthetic masked tokens.
  Never sends.
- Reset/confirm emails stay platform-generic (no org context exists at send
  time) — documented, not faked.

## Explicitly not done

Custom sender domains / SPF/DKIM/DMARC flows: no provider or DNS-auth
verification exists, so no `From` customization is offered or implied.
HTML email: no template engine exists; introducing one is out of scope
(new subsystem + sanitization burden). Both are recorded as external
blockers in FINAL-REPORT, not as implemented features.

## Localization and fallback

fa/en bodies (RTL note: plain-text direction is client-rendered; fa text
included verbatim); missing logo ⇒ text identity; invalid config ⇒ last
valid published branding, else platform fallback; failure to resolve
branding never fails the invitation (try/catch + fallback).
