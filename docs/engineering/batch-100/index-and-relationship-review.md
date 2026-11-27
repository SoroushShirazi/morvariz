# Index & Relationship Review (Batch100)

67 unique indexes map 1:1 to business identity per org (numbers, codes, hashes, tokens, idempotency keys, org+revision, org+feature). Query indexes follow filter+sort columns of the capped searches. No duplicate/redundant indexes identified; no per-field index spam. Relationships: required where lifecycle demands (case→org), optional where lawful (dentist→case); historical refs preserved (no cascade deletes). FKs stay inside schemas (no-cross-schema-FK rule, arch-enforced).
