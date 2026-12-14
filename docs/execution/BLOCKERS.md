# Morvariz — Blockers (named externals only; everything else is worked)

| ID | Blocked phases | Need | Owner | Status |
|---|---|---|---|---|
| X-AI | G16, G17 (full); G03/G18/G19/G24 ML aspects | AI provider account + data-handling approval | Owner | OPEN — rule-based precursors proceed |
| X-MSG | G43 email/SMS aspects | SMTP/SMS account | Owner | OPEN — logging sender only, honestly labeled |
| X-CARRIER | G36 carrier aspect, G43 shipping aspects | Carrier API + credentials | Owner | OPEN — manual tracking implemented instead |
| X-DEVICE | 505, G28 scan path | Android/iOS hardware | Owner/lab | OPEN — emulation + manual entry only |
| X-ADMIN | 508 service path, clean-VM install | Elevated Windows VM | Owner | OPEN — console-run verified instead |
| X-POLICY | G11/G32 (working time), G25 (thresholds/credit/refund), G22 approvals | Business decisions (OQ series) | Owner | OPEN — safe defaults in force, see KNOWN_GAPS |
| X-GIT | push/release publication | Explicit commit/push authorization (+ remote URL) | Owner | OPEN — work stays uncommitted until ordered |
| X-ENV3600 | Debug `dotnet run` / `dotnet ef` (PID 3600 squats :5299 + bin lock) | Elevated shell: `Stop-Process -Id 3600 -Force` | Owner | OPEN — Release-path workaround in use |
| X-TOTP | TOTP 2FA scope | Product decision (OTP-SMS exists) | Owner | OPEN |
