# Acceptance Criteria (Program-Level Templates)

Per-batch minimum (adapted from program §5 + Batch 57 quality gates): baseline recorded (HEAD/status/DBs); gap analysis with source locations + evidence classes (P0–P3 only on evidence); plan with files/DB/tests/risks/rollback; implementation limited to approved scope; tests (`dotnet build`, unit, arch, integration selection→full where `src/` changed, frontend build + tsc if UI changed, E2E only on UI deltas, security regression where authZ/touching trust boundaries); docs with IMPLEMENTED/VERIFIED/PARTIAL/DESIGN ONLY/BLOCKED/NOT IMPLEMENTED + exact source/test/evidence cites; final report answering the 20-point program list (incl. explicit Dev/Test-untouched confirmation).

Batch 58 gate (program §2 + Batch 58 report): result accurately recorded = TECHNICALLY EXECUTED — SIGN-OFF PENDING (NOT closed). Batch 59 may proceed (its acceptance does not require P1-01 closure — only isolation + synthetic data + no Dev/Test contact).
