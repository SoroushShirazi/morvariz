# Scaling Infrastructure Roadmap (Options Only — Nothing Introduced)

Classification: DECISION REQUIRED + EXTERNAL (all options) — no measured reason exists for any of them today.

| Option | Measured reason | Benefit | Cost/complexity/failure/isolation/migration/reversibility |
|---|---|---|---|
| Multiple API instances | NONE (lab load trivial) | Headroom | Host + LB config; stateless-safe (JWT/bearer, no server session); fully reversible |
| Multiple/separate worker pools | NONE | Burst isolation | Deployment topology; claim protocol already multi-safe; reversible |
| Load balancing | NONE | Availability | Proxy + health-gated routing; no sticky need; reversible |
| SQL capacity | NONE | Headroom | EXTERNAL purchase; OrgId-led indexes carry first; backup/restore plan scales with it |
| Object storage | NONE | Durability story | Key-layout migration; approval + residency review; hard to reverse |
| CDN | NONE (no public assets) | n/a | Not applicable — downloads are authenticated attachments |
| Distributed cache | NONE (no cache exists) | n/a | Do not add caching without a measured read hotspot |
| Queue infra/Redis/broker | NONE | n/a | Explicitly rejected without verified need + approval |
| Read replicas | NONE | n/a | Writes/reads already separated by ports; lag semantics need design first |

Simplest-architecture rule applied: single host + single SQL Server + local disk + in-process workers remain correct until staging measurements say otherwise. No microservices/Kubernetes/sharding. Any purchase needs explicit approval.
