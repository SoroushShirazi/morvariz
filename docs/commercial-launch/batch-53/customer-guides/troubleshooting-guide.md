# Troubleshooting Guide (Release Candidate `bacb410`)

- Cannot login: check confirmation (unconfirmed accounts cannot log in); 5 wrong attempts lock the account for 10 minutes; use password recovery (request always succeeds silently — check spam; the link is single-use).
- OTP code rejected: codes expire after 5 minutes and allow 5 attempts; wait out the 60s resend cooldown; ensure the authenticator/clock source is the requesting device flow (login vs link purposes differ).
- 403 Forbidden: missing permission (ask your administrator) — or your organization was suspended (reads keep working, writes are blocked; contact your administrator).
- 404 Not Found: the record is not in your organization/clinic scope. IDs from another tenant always report 404 (this is intentional protection, not a bug).
- Upload rejected (422): type not in the 9 allowed, over 200MB, or content does not match its type (rename/export the file properly and retry).
- Case action unavailable (409/422): wrong state for the transition (e.g., tasks need an Accepted case; fail verdicts need reasons; closed tickets are terminal) — the message states the rule; follow it.
- Something looks stuck: note the correlation ID from the error, the org/case IDs, and timestamps; send all three to support (see support channel once assigned). Never share passwords or tokens.
