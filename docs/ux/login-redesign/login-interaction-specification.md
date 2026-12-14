# Login Interaction Specification (As Implemented)

Identifier: free text (`userOrEmail`, `autocomplete=username`); no client-side format gate (server validates; anti-enumeration preserved). Password: masked by default, `PasswordField` toggle with `aria-label` (`show/hidePassword`), `autocomplete=current-password`, never trimmed/logged/persisted; cleared after org-pick submit.
Validation: required-field gating on Continue/submit buttons only; server is authoritative (no duplicate client rules).
Submit: busy-guarded single flight (email+password, OTP request, OTP verify, org pick, resend all disable while pending); loading implied by disabled state + `waitSecs` countdown for OTP cooldown; success → `goNext()` (`?next=` safe resume or `/gate`); failure → `ErrorBox` with problem-code message, form state preserved.
Method switch: `SegmentedControl` — click, ArrowLeft/Right (RTL-aware), Home/End, roving tabindex; selection clears stale errors.
Org picker: shown only when `requiresSelection && memberships.length > 1`; cards show org + roles; re-verifies credential for the chosen org (password retained in memory only for this step, OTP creds likewise); cleared after success.
Recovery: forgot-password link (real flow), register link (real flow), resend-confirm `<details>` (anti-enumeration honest messaging), new expired-link hint on ConfirmEmail error states pointing to the sign-in resend flow.
Redirect: authenticated visits to `/login` → `?next=` destination (unless it points back at `/login`) else `/gate`; mid-selection picker exempted (`!options` guard); no loops (gate routes authed users onward).
