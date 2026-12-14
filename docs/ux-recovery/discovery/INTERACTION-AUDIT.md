# Discovery: interaction audit

Every new control maps to a real endpoint; mutations use `useMutation`
(busy guard, single error slot, refresh-on-success); failures surface via
`ErrorBox` + retry with correlationId. Verified live: create (409 on dup),
publish (200), tasks/onboarding/search (200s), validation errors (500→fixed,
422 paths server-guarded).
