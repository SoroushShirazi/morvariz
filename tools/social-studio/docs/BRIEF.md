# Social Studio — Master Brief

Canonical decisions for the Morvariz social publishing system.
Every subagent working on this folder MUST follow this file. If a decision here
conflicts with a guess, this file wins.

## What we are building

A self-hosted social operations system for Morvariz (dental laboratory) that
runs on the owner's Windows machine with **no Docker requirement**, is driven by
n8n, and publishes to **every relevant platform**, not just LinkedIn.

The owner supervises. Nothing publishes without an explicit, recorded approval.

## Non-negotiables

1. **No rogue behaviour.** Every publish is approval-gated. The system never
   edits or deletes content that is already live. It never deletes user files.
2. **One source of truth.** `content/calendar.json` is the only place a post
   exists. Drafts live in `content/drafts/`. Assets in `content/assets/`.
3. **Four locales.** `fa`, `en`, `ar`, `de`. `fa` and `ar` are RTL.
4. **No invented facts.** No fabricated metrics, certifications, customer counts,
   testimonials, awards, vendor partnerships, prices, or guarantees. Prices only
   from the product catalog. No medical or clinical claims about outcomes.
5. **Kill switch wins.** If `runtime/PAUSED` exists, nothing publishes. Ever.
6. **Dry-run is the default.** `DRY_RUN=true` until the owner flips it.
7. **No dependency on Google Drive.** The old template pack links to Drive; those
   links are dead. All assets and templates must be local files.
8. **Works without Docker.** Native Node on Windows is the supported path.
   Docker is an optional later path, never a prerequisite.

## Platform scope

Tier 1 (v1): LinkedIn personal, LinkedIn company page, Instagram, Facebook Page,
X, YouTube (Shorts), Telegram channel, TikTok, Pinterest, Threads.

Tier 2 (Persian-market, same adapters): Aparat, Bale, Eitaa.

Every platform is described by one adapter contract so adding a platform is
data, not code surgery:

```js
{
  id: 'linkedin-company',
  kind: 'linkedin' | 'meta' | 'x' | 'youtube' | 'tiktok' | 'telegram' | 'pinterest' | 'threads',
  targets: ['company'],          // account slots
  supports: { text, image, carousel, video, link, mentions },
  limits: { chars, mediaCount, videoSeconds, aspectRatios },
  caps: { perDay: 1, perWeek: 5 },
  requiresApproval: true
}
```

## Content lifecycle

One post moves through exactly these states, in order. No skipping.

| State | Meaning | Who moves it |
|---|---|---|
| `idea` | raw concept, no text | planner |
| `drafted` | text + assets exist, not checked | generator |
| `validated` | guardrails + platform limits passed | validator |
| `quoted` | price/claim fields verified against catalog | validator |
| `approved` | owner signed off on this exact payload hash | owner |
| `scheduled` | has publish time inside the window | scheduler |
| `publishing` | adapter call in flight | publisher |
| `published` | platform returned an id | publisher |
| `verified` | post confirmed readable at its URL | verifier |
| `failed` | adapter returned an error, retryable flag set | publisher |
| `quarantined` | guardrail or safety violation, needs human | guardian |
| `archived` | terminal, kept for audit | any |

`approved` stores: approver id, timestamp, sha256 of the exact payload that will
be sent, and the platform target list. If the payload changes after approval, the
hash no longer matches and the post reverts to `validated`.

## Approval surface

Primary: a Telegram bot with inline keyboard — `Approve`, `Edit`, `Reject`,
`Snooze 1h`. One message per post, showing locale, target platforms, the text
preview and the image.

Fallback: a local review page rendered from the queue (`review/index.html`),
works offline, no bot token needed.

Approval records are append-only in `runtime/audit.jsonl`.

## Safety controls

- `runtime/PAUSED` — global kill switch, checked by every workflow.
- `runtime/DRY_RUN` — when present, adapters log instead of sending.
- Per-platform daily caps, per-account cooldowns.
- Idempotency: `sha256(postId + platform + payloadHash)`; duplicates are dropped.
- Dedupe: the same payload hash cannot be published twice to the same target.
- Rate limiting with exponential backoff and jitter.
- `quarantine/` folder for anything the validator rejects; nothing is discarded.
- Preflight refuses to start when config is invalid or secrets are missing.
- Audit log is JSONL, append-only, one line per state transition.

## Repository layout

```
tools/social-studio/
  docs/{BRIEF,ARCHITECTURE,PLAN,SAFETY,OPERATIONS}.md
  docs/research/*.md
  config/{platforms,guardrails,calendar-policy,accounts.example}.json
  content/{calendar,drafts,assets}/
  lib/                       # shared Node helpers (guardrails, hashing, adapters)
  workflows/                 # importable n8n JSON
  scripts/                   # start, preflight, doctor, validate, backup
  runtime/                   # data, logs, audit, PAUSED, DRY_RUN (gitignored)
  review/                    # offline approval page
```

## Quality bar

- Persian documentation is written for a non-developer owner: numbered steps,
  exact commands, expected output, and what to do when it fails.
- Every script prints a clear Persian status line and a non-zero exit on failure.
- Every n8n workflow JSON imports cleanly and contains sticky notes explaining
  each stage in Persian.
- No secrets committed. `config/accounts.example.json` only.
- Nothing in this folder is imported by the main app build, so it must not
  touch `frontend/` or `src/`.
