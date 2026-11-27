# Authentication & Session Review (Batch105)

Register → email-confirm (dev-inbox/test-mailbox; prod LoggingSender, raw tokens never logged) → login (memberless then org-scoped) → access token (memory-only) + HttpOnly refresh cookie → silent single-flight rotation → logout revokes family. Invitations single-accept (race-safe). Suspended members lose refresh (TokenVersion). OTP binding where configured. No semantics changed; no custom protocol. Verified by auth/portal/E2E suites (8/8 portal + batch97 live).
