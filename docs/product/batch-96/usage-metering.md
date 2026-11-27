# Usage Metering (Batch96)

- No usage table (by design): every meter is a live computation over existing stores, reported with meter key, display name, unit, value, window, source and counting rule (test asserts all fields populated).
- Meters v1: `members.active` (members, current snapshot, identity.Memberships Status=Active), `members.invited` (invitations, pending invites), `branches.total` (branches, all rows incl. inactive), `storage.used-bytes` (bytes, files.DigitalAssets sum via ops store vs FileStorage:MaxBytes cap), `storage.files` (files, asset count).
- Rules honored: members ≠ branches ≠ bytes ≠ files; currencies never converted (no amounts metered); repeats never double-counted (each membership/branch/asset counted once); windows explicit (all v1 are current snapshots).
- No limits invented: the service reports only. Any future quota must read an explicit configured limit (none exists) and enforce server-side with race-safe checks, clear at-limit behavior, preserved records and audit — documented as unbuilt.
