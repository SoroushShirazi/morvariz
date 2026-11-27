# Feature 46 — Developer Guide (Partner Onboarding & Training)

UI: `frontend/src/pages/Partners.tsx` Developer tab (quickstart, recipes, tips, go-live checklist, troubleshooting).
Text below mirrors it; code samples use fake values (`dlp_example_*`, `api.example.com`) and never run against production.

## 13-step onboarding

1. Register application (`POST /api/v1/orgs/{orgId}/partners`, `IsTest=true`).
2. Wait for approval (status `PendingReview` → operator `DecidePartner`).
3. Get credential (operator issues; raw `dlp_...` key shown exactly once — store in a secret manager first).
4. Confirm scopes (7 scopes; approved subset enforced per call; orders scopes stay reserved).
5. Read docs (`/openapi/v1.json` in dev + this guide).
6. Make first request (curl recipe below) with `X-Api-Key` header (never query string).
7. Create webhook subscription (SSRF-validated URL; `test-only` allows localhost, live requires public https).
8. Verify signature (HMAC-SHA256 procedure + receiver skeleton below).
9. Trigger an event, process the queue, check delivery history (attempt timeline, same `EventId` on retry).
10. Diagnose via integration activity (redacted search by kind/outcome/correlation; no secrets).
11. Rotate credential before expiry/suspicion (old dies immediately — rotate in a maintenance window).
12. Handle suspension/revocation (403 `forbidden`; keys stay dead until reinstatement).
13. Contact support with the `correlationId` from the problem+json response.

## Copy-ready recipes (fake values)

```bash
# First call
curl -H "X-Api-Key: dlp_example_REPLACE_ME" \
  "https://api.example.com/api/v1/partner/v1/cases?clinicId=00000000-0000-0000-0000-000000000000"
```

```ts
// 429-aware fetch: honor Retry-After with jitter; the cap is per credential prefix
async function partnerGet<T>(url: string, key = process.env.PARTNER_API_KEY!): Promise<T> {
  for (;;) {
    const res = await fetch(url, { headers: { "X-Api-Key": key } });
    if (res.status === 429) {
      const waitMs = (Number(res.headers.get("Retry-After") ?? 60) + Math.random() * 5) * 1000;
      await new Promise((r) => setTimeout(r, Math.min(waitMs, 70000)));
      continue;
    }
    if (!res.ok) throw new Error(res.status + " " + (await res.text()).slice(0, 200));
    return (await res.json()) as T;
  }
}
```

```csharp
// Verify a webhook signature (constant-time compare, never ==)
using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
var input = $"{timestamp}.{eventId}.{sha256Hex(rawBody)}";
var signature = Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(input))).ToLowerInvariant();
// compare with CryptographicOperations.FixedTimeEquals
```

```js
// Minimal receiver: ack 200 fast, verify, dedupe by EventId, process async
import { createHmac, timingSafeEqual, createHash } from "node:crypto";
const seen = new Set(); // Redis/DB in production
app.post("/dental-webhook", express.raw({ type: "application/json" }), (req, res) => {
  const ts = req.header("X-DentalLab-Timestamp") ?? "";
  const eventId = req.header("X-DentalLab-Event") ?? "";
  const sig = (req.header("X-DentalLab-Signature") ?? "").toLowerCase();
  if (Math.abs(Date.now() / 1000 - Number(ts)) > 300) return res.sendStatus(400); // stale
  if (seen.has(eventId)) return res.sendStatus(200); // redelivery: ack, skip
  const payloadHash = createHash("sha256").update(req.body).digest("hex");
  const expect = createHmac("sha256", process.env.WEBHOOK_SECRET!)
    .update(ts + "." + eventId + "." + payloadHash).digest("hex");
  const a = Buffer.from(expect), b = Buffer.from(sig);
  if (a.length !== b.length || !timingSafeEqual(a, b)) return res.sendStatus(400);
  seen.add(eventId);
  res.sendStatus(200);
  void processEvent(JSON.parse(req.body.toString()));
});
```

## Signature verification

1. Read `X-DentalLab-Timestamp`, `X-DentalLab-Signature` (hex), `X-DentalLab-Event`, `X-DentalLab-Key-Version` headers.
2. Reject if `|now - timestamp| > 300s` (stale-event rule; sync clocks via NTP).
3. Compute `HMAC_SHA256(secret, timestamp + "." + eventId + "." + sha256hex(rawBody))` over the **raw** body bytes.
4. Compare with `FixedTimeEquals`/`timingSafeEqual`; never use `==` on secrets.
5. After a secret rotation, use the new version immediately — the old one stops verifying at once.

## Practical tips (mirrors the UI cards)

1. **One key per environment/app.** Never use the production key in dev/test.
2. **Copy once, deploy, then smoke-test.** Secrets show exactly once; verify with a cheap read (clinic list).
3. **Rotate in a maintenance window.** No overlap: old key dies on rotation commit.
4. **Respect `Retry-After: 60`.** Jittered backoff; the 300/min cap is per credential prefix.
5. **Ack 200 fast, process async.** Webhook timeout is 10s; heavy work belongs in a queue.
6. **Test-only first.** localhost subscription → trigger → process → inspect attempts → then go live.
7. **Replay, don't re-trigger.** Same `EventId` redelivery; `DeadLetter` is terminal — read the timeline first.
8. **No deliveries? Walk the chain:** partner `Approved`? subscription active? org entitled (`api.access`)? test-only needs manual process?

## Go-live checklist

- [ ] Live URL is public https on the default port (no localhost/loopback/private IP).
- [ ] Signing secret rotated for live; its version is recorded.
- [ ] Receiver answers 2xx under 10s, verifies signature+timestamp, dedupes `EventId`.
- [ ] Retry policy (max 8 attempts, 30m cap) and the post-`DeadLetter` replay path are understood.
- [ ] Rotation calendar + expiry/`LastUsedAtUtc` monitoring are active.
- [ ] Support path: attach the response `correlationId` to every failure report.

## Troubleshooting (real codes from the problem+json contract)

| Symptom | Likely cause | Fix |
|---|---|---|
| 401 `authentication.failed` | Wrong/unknown/missing key | Re-copy key; check `dlp_` prefix; header only, never URL |
| 403 `forbidden` (scope) | Route scope not granted | Request scope approval; test with approved scopes only |
| 403 `forbidden` revoked/expired | Rotation/expiry | Issue a new credential; old never recovers |
| 403 `forbidden` suspended | Partner suspended | Admin reinstatement required; history stays for admins |
| 429 `rate-limited` | >300/min per prefix | Honor `Retry-After: 60`; jitter; lower rate |
| 400 `validation` | Bad field/URL/eventType | Check lengths, URL shape, event spelling |
| 404 `not-found` | Wrong or foreign id | Blind 404 is by design; take ids from v1 reads |
| 503 `dependency-unavailable` | Webhook signing unconfigured | Live blocked until HMAC master set; test-only works |
| Signature mismatch | Skew/hash/version | NTP sync, raw-body hash, secret version, canonical input |
| Silent (no deliveries, no errors) | Inactive sub / unapproved / no entitlement | Walk tip 8; inspect Deliveries + Activity |
