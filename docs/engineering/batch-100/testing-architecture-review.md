# Testing Architecture Review (Batch100)

Unit 113 (invariants/calculations/validators), arch 10 (layer + boundary rules incl. 2 new), integration 559 (real SQL, Respawn reset, TestScope pinning), frontend unit 27, mocked browser 97 (route interception + real auth/org), real E2E (isolated Test_E2E, run-tagged). No in-memory-EF-as-proof; no full-shared-Test runs. Rules have documented reasons; no stylistic tests.
