# ADR-002 — Migration-governance test checks database calls, not substrings

Status: accepted. Date: 2026-11-16 (Phase 9).

Context: `Migrations_Apply_Only_Via_Explicit_Migrate_Command` asserted
`DoesNotContain("EnsureCreated")` on `Program.cs` and false-positived on
`DevInboxPaths.EnsureCreated()` — a local dev-mail directory helper,
unrelated to database lifecycle. The failure was committed, so it was a stale
assertion, not a product regression.

Decision: scope the guard to the database lifecycle — strip the one known
legitimate `DevInboxPaths.EnsureCreated` occurrence before asserting absence
of `EnsureCreated`, keep `EnsureDeleted` fully forbidden. The governance rule
is unchanged: the only `MigrateAsync` call site sits behind the `--migrate`
flag; the API never migrates on startup.

Consequences: rule intent preserved with identical strength against real
violations (`Database.EnsureCreated/Deleted`, startup `MigrateAsync`);
full integration suite green (849/849).
