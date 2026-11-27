# Release Configuration Audit (Batch109)

Demo/RC-relevant configuration (Development profile — RC is verified from this profile, NOT a production hardening):
- Env: `ASPNETCORE_ENVIRONMENT=Development`; connection string explicit per stack (Demo/Test/Test_E2E isolated); dev Jwt/Otp keys from env with `.example` fallbacks (never production).
- CORS: same-origin (no wildcard needed — web proxies /api); cookies HttpOnly refresh; HTTPS not terminated locally (loopback; documented — public use requires TLS at the edge, owner action).
- Logging: Serilog console + file with correlation IDs; no secret logging (verified problem+json + seed logs).
- Storage: local filestore; upload limits enforced (100MB Studio cap + server limits); rate limits on.
- Swagger/dev endpoints: present in Development (acceptable for RC verification; must be disabled in any real staging — recorded as human signoff item, not code-changed to avoid destabilizing V1).
- Health: `/health/live`, `/health/ready`, `/api/v1/info` all 200 on Demo (status script gates on them).
