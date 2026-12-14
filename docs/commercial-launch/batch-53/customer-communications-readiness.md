# Customer Communications Readiness

Classification: VERIFIED (seams) | DECISION REQUIRED (content, consent, SLAs)

- Account activation/welcome/invitation/setup-completion: delivery seams exist (dev file inbox / prod metadata-only log / test in-memory) but NO production email/SMS provider is approved or configured (SMS path fail-closes 503). No real messages sent in-batch. Welcome/activation content: NOT approved (no contractual or legal language exists — do not invent).
- Subscription changes: no in-app subscription state exists, so no change notices can be generated; communicate from the agreement record manually.
- Service notices / outages / maintenance / security notifications: no notification system exists; use the agreed manual channel (email list + portal banner copy approved per incident). No response-time/availability targets exist — promising any requires an approved operational agreement (DECISION REQUIRED).
- Testing rule: all template tests use the test mailbox (`TestMailBox`) or dev inbox; production addresses are never test recipients.
