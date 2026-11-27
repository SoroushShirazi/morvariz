# Stitch Design Skills in Morvariz

This repository vendors Google Labs' **Stitch design skills** (Agent Skills
open standard) and adds a project-specific workflow so every new session can
design and code Morvariz interfaces without re-installing anything.

Upstream: <https://github.com/google-labs-code/stitch-skills> · Apache-2.0
Pinned revision: see `.agents/skills/stitch-skills.lock.json`.

## What was added

### Vendored skills (`.agents/skills/stitch-*`)

| Group | Skills |
| --- | --- |
| Design | `stitch-code-to-design`, `stitch-generate-design`, `stitch-manage-design-system`, `stitch-extract-design-md`, `stitch-extract-static-html`, `stitch-upload-to-stitch` |
| Build | `stitch-react-components`, `stitch-react-native`, `stitch-react-vite-dashboard`, `stitch-remotion`, `stitch-shadcn-ui` |
| Utilities | `stitch-design-md`, `stitch-site-md`, `stitch-enhance-prompt`, `stitch-loop`, `stitch-taste-design` |

Upstream names such as `stitch::generate-design` are rewritten to OpenCode's
required lowercase kebab-case (`stitch-generate-design`), and every `SKILL.md`
has an OpenCode tool-mapping note.

### Project layer

- `.agents/skills/stitch-dental-lab-os/SKILL.md` — the entry point that tells an
  agent which Stitch skill to use, in what order, and which Morvariz rules
  apply.
- `.stitch/DESIGN.md` — the semantic design system: colors, typography, spacing,
  components, motion, RTL, accessibility, anti-patterns.
- `.stitch/SITE.md` — product constitution, route map, boundaries, build-loop
  rules.
- `scripts/sync-stitch-skills.mjs` — reproducible upstream sync.

## Why it survives a new session

- Skills are **project files** under `.agents/skills/`, which OpenCode discovers
  in every session.
- The design system and site constitution are **project files** under `.stitch/`.
- The Stitch MCP entry lives in the **global** OpenCode config, not in a chat
  transcript and not in the repository (so a personal URL/key is never
  committed). A project-level server with the same name would override the
  global one, so this repository intentionally ships no project `stitch` MCP
  entry.
- The upstream commit is pinned, so a fresh clone has the same skills.

## One-time Stitch MCP setup

The skills can be discovered without the MCP server, but they cannot generate
or fetch Stitch screens until it is connected.

The official endpoint is `https://stitch.googleapis.com/mcp` (verified against
the server's `initialize` and `tools/list` responses). This workspace already
has the global entry registered; the only remaining step is the Google sign-in
below. For a fresh machine, register it once:

```powershell
.\scripts\setup-stitch-mcp.ps1
```

Or manually, so it persists across projects and sessions:

```powershell
opencode mcp add stitch --global --url "https://stitch.googleapis.com/mcp"
opencode mcp list
```

Then complete the Google sign-in:

1. Open `/mcps` in OpenCode.
2. Select `stitch` → **Sign in**.
3. Authorize with the Google account that has Stitch access.

OAuth credentials are stored outside the repository. Tool calls return
“requires a login before it can register a client” until this step is done.
If Google gives you a different account-specific URL, pass it with
`.\scripts\setup-stitch-mcp.ps1 -Url "<URL>"` instead.

Never commit an API key. For a team-shared project config, use an environment
variable, but note that a project `stitch` entry **overrides** a global one with
the same name:

```jsonc
{
  "$schema": "https://opencode.ai/config.json",
  "mcp": {
    "servers": {
      "stitch": {
        "type": "remote",
        "url": "{env:STITCH_MCP_URL}"
      }
    }
  }
}
```

## How to use it in a fresh session

Ask naturally, or name the entry point explicitly:

```text
Use stitch-dental-lab-os to redesign the case detail header. Read
.stitch/DESIGN.md first, then generate 2 variants, and convert the chosen one
to React using the existing components.
```

```text
Use stitch-dental-lab-os to turn the current /org/:orgId/cases page into a
Stitch design. Extract static HTML, refresh DESIGN.md, and upload it.
```

```text
Use stitch-dental-lab-os to design a 5-page marketing site for the portal.
Update SITE.md first, then run the Stitch loop.
```

The agent should:

1. Read `.stitch/DESIGN.md`, `.stitch/SITE.md`, `frontend/src/index.css`, and the
   closest existing page.
2. Enhance the prompt (`stitch-enhance-prompt`).
3. Generate/edit screens (`stitch-generate-design`) and apply the design system
   (`stitch-manage-design-system`).
4. Convert to React (`stitch-react-components`) or capture code to Stitch
   (`stitch-code-to-design`).
5. Validate with `npm run verify`, `npm run build`, and the matching Playwright
   spec.

## Updating the vendored skills

```powershell
node scripts/sync-stitch-skills.mjs
```

The script clones the upstream repository at its latest `main`, copies the 16
skills, rewrites names, injects the OpenCode note, and updates the lock file.
Review the diff before committing; upstream may add or remove skills.

## Windows notes

- Upstream `.sh` helpers require Git Bash or WSL. Run them with `bash script.sh`
  from Git Bash; prefer the Node/Python helpers where they exist.
- `stitch-react-components` and `stitch-react-native` ship an optional AST
  validator. Install its dependency only when needed:
  `cd .agents/skills/stitch-react-components && npm install`. That
  `node_modules/` is ignored by git.
- The vendored files are UTF-8 (CRLF normalized). `npm run check:encoding`
  covers the repository.
- Do not run `npx plugins` / `npx skills`; those install into Claude/Codex
  layouts and bypass this project setup.

## License

The vendored skills are Apache-2.0. The upstream license is kept at
`.agents/skills/stitch-skills-LICENSE.txt`.
