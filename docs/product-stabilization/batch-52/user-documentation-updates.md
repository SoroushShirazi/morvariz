# User Documentation Updates

Classification: none required (no user-visible behavior change except the intended block)

The correction only turns previously-accepted suspended-org writes into `403 "This organization is suspended; writes are blocked."` with reads preserved — matching the long-documented REQ-ORG-01 contract operators already see in other modules. No guide rewrite needed; operational troubleshooting already documents this message. No screenshots changed (no UI changes). No unsupported features documented. Batch 51 training package (`user-training-package.md`) already describes suspension semantics consistently — no update required.
