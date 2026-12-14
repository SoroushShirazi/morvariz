# Dependency graph (generated)

Rules: sequential chain inside each capability; first phase of a capability chains from the previous capability; first phase of a domain chains from the last phase of each prereq domain (49 domains declare prereqs; D01 is the root). Acyclic by construction (every edge points to a lower ID) and machine-checked by validate-roadmap.

Total edges: 4999

Full edge list ships in PHASE_INDEX.jsonl (`dependencies`). First 20 edges:

- P0002 <- P0001
- P0003 <- P0002
- P0004 <- P0003
- P0005 <- P0004
- P0006 <- P0005
- P0007 <- P0006
- P0008 <- P0007
- P0009 <- P0008
- P0010 <- P0009
- P0011 <- P0010
- P0012 <- P0011
- P0013 <- P0012
- P0014 <- P0013
- P0015 <- P0014
- P0016 <- P0015
- P0017 <- P0016
- P0018 <- P0017
- P0019 <- P0018
- P0020 <- P0019
- P0021 <- P0020
