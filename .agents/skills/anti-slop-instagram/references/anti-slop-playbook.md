# Anti-slop playbook (synthesis of the source repositories)

This playbook distils the rules we actually use for Morvariz Instagram content. Sources and links are in `sources.md`; when rules disagree, specificity and honesty win.

## 1. Fix the concept before styling (deepest layer first)

From `prathameshagrawal/design-anti-slop` (conceptual layer) and `miqdadbadjuber/anti-slop` craftsmanship standard:

- **C1 — no aspirational-empty headline.** “Build the future of work” / “راهکار جامع…” commits to nothing. Replace with the most specific true claim: a verb, a real object, a concrete scene.
- **C2 — no verb slop.** Kill “empower / unlock / streamline / revolutionize / transform / elevate” and Persian equivalents (توانمندسازی، متحول کردن، یکپارچه‌سازی، بهینه‌سازی، تجربهٔ متفاوت). Say what happens to whom.
- **C3 — no section that any competitor could paste.** If a slide could belong to any dental lab software, cut it or replace it with a real workflow detail.
- **C4 — show real product truth or a specific explanatory artifact.** For our Instagram this means real capabilities named precisely, or hand-drawn diagrams/checklists. If using a demo scenario, label it synthetic and do not pretend it is a captured real customer.
- **C5 — take a point of view.** State what the work actually needs, what is wrong with the current habit, or what Morvariz deliberately does. Neutral corporate copy is forgettable.
- **C6 — no fake specificity.** No invented counts, percentages, time savings, awards, testimonials or “studies show”. A qualitative true claim beats a quantitative invented one. Any demo number is labelled.
- **C7 — cover the non-default states.** For workflow content, talk about errors, holds, unclear files, rework, handoffs — not only the happy path.

**Craft standards (miqdadbadjuber):** intentionality (every element has a content reason), functional completeness (states and edge cases), content-driven composition (layout follows the idea), resilience (RTL, long text, missing data), evidence over claims.

## 2. Five structural tests for every claim and slide

From `AgriciDaniel/anti-slop`:

1. **Deletion** — remove the sentence/visual. What is lost? If nothing, cut it.
2. **Inversion** — would anyone assert the opposite? If not, the claim says nothing.
3. **Stranger** — could someone who never saw the product write this slide? If yes, add the specific fact only a reader/user would know.
4. **Attribution** — every “studies show”, number or authority must resolve to a real source, or be cut. Never invent a source.
5. **Load-bearing** — each slide/element must carry one beat. If deleting it changes nothing, it is decoration; remove or make it carry content.

This repo also reminds us not to ask an LLM “does this look like slop?” as the only gate; use deterministic checks (`validate.mjs`, `slop-audit.mjs`) and human-visible artifacts (rendered slides, checklists).

## 3. Visual anti-slop rules

From `prathameshagrawal/design-anti-slop` (visual patterns V1–V9), `Vanszs/AntiSlopUI`, `miqdadbadjuber/anti-slop-ui`, `gustavo-henriq/antislop-ui-ux-skill`:

- No purple/indigo/violet gradients unless brand-supplied; no gradient-fill headlines; no random gradient blobs/glows.
- Do not use one generic geometric sans everywhere at one weight. Pair a distinctive display face with a readable body face and use a clear scale. (For Persian: Estedad display + Vazirmatn body; Manrope for Latin micro-labels only.)
- Avoid uniform large radii (`rounded-2xl` on everything), ubiquitous `shadow-sm`, glassmorphic cards, unstyled icon-library icons and emoji as icons/icon tiles.
- No generic 3D clay illustration, no stock “AI sparkle” motif, no fake device mockup.
- Use contrast verified palette, solid fills, intentional hierarchy, asymmetry and rhythm. Do not replace one template with the “anti-slop aesthetic” (grain + acid green + brutalist chaos) as a new default.
- Motion (if ever used in reels): short, purposeful, respects reduced motion; no parallax typewriter gimmicks.

## 4. Structural anti-slop rules

From `prathameshagrawal/design-anti-slop` (S1–S9), `Vanszs/AntiSlopUI`, `dannynguyen.../vibe-design-harness` (30-gate linter mindset), `Laith0003/ux-skill` (anti-pattern catalogue) and `gustavo-henriq/antislop-ui-ux-skill`:

- Avoid the canonical SaaS composition: centered hero + logo soup + identical 3-column feature grid + 4 KPI cards + bento dashboard + decorative chart.
- Avoid uniform-everything pages: same container width, same section anatomy, same card size, same centered alignment. Vary layout by content.
- Social equivalent of these: every slide being a rounded white card with icon, title, blurb; identical “cover + 3 points + CTA” skeleton; decorative charts/numbers with no source.
- One dominant element per slide/beat; at least one deliberate asymmetric moment per carousel; do not repeat the same slide anatomy consecutively.
- **AntiRedundancy / outside look:** re-read the slides without context, check whether each element has a reason; if unsure, remove it.

## 5. Writing rules

From `adenaufal/anti-slop-writing` (v4.3), `jalaalrd/anti-ai-slop-writing`, `miqdadbadjuber/antislop-copywriting`:

- **Vocabulary:** avoid significance puffers, corporate verbs and poetic nouns — pivotal, crucial, seamless, robust, comprehensive, transformative, delve, leverage, navigate, showcase, tapestry, landscape, journey (figurative), realm, unlock, empower, elevate, streamline; Persian equivalents: جامع، یکپارچه، هوشمند، بهینه، بی‌نظیر، متحول‌کننده، تجربهٔ متفاوت، سفر، اکوسیستم، راهکار، بستری. Keep a term only when it is the precise technical word.
- **Sentence rhythm:** vary length and type (statement, question, instruction, occasional fragment). Avoid staccato “short. Short. Short.” drama, rule-of-three defaults, parallel triplet stacks and identical paragraph structure.
- **Punctuation:** do not lean on em dashes; one per ~500 words max as a review prompt. Avoid exclamation stacks, ellipsis transitions, excessive colons/headings. Use colons/semicolons when they do real work.
- **Structure:** no generic “in conclusion / in summary / at the end of the day / در نهایت / به طور خلاصه” wrappers; no “It’s not just X, it’s Y” / “نه فقط X، بلکه Y” stock contrast; no self-answered rhetorical questions; no “Imagine…” / “تصور کنید…” openings; no “Here’s the truth” / “حقیقت این است” teasers.
- **Hedges:** pick the position the evidence supports. Keep genuine uncertainty explicit (e.g. “برآورد است، نه ماندهٔ قطعی”) instead of vague hedging stacks.
- **Specificity:** name the real moment, place, object, step, role or artifact. A precise detail (“نسخهٔ جدید در واتساپ، برگهٔ کنار میز و صف تولید”) beats “مدیریت پراکنده”. Never fabricate anecdotes; label hypothetical/demo scenarios.
- **Social formatting:** no markdown headings in captions, no bold-label bullet spam, no emoji bullet rows (✅🔥🚀), no “🧵 Thread:” openers, no hashtag stacks. 0–3 integrated hashtags; write the caption so it stands without them.
- **Natural texture:** contractions where the language/register allows; uneven paragraph lengths; paragraphs may end on a plain fact instead of a transition; one or two lines can be fragments. Keep it clean enough for a professional dental audience.
- **Self-check:** banned words? three same-length sentences in a row? three short declaratives in a row? default triplet? hedge instead of claim? >1 em dash? passive padding? fake specificity? every paragraph ending with a transition? could any AI have written this for any brand?

## 5b. Social-feed signals (from OscarC178/anti-slop)

The extension codifies 22 signals that make a feed post read as AI slop, with a threshold so one weak tell never decides alone. Apply them to captions and slide copy:

- **Staging:** “Not X, but Y” / “نه فقط X، بلکه Y”; dramatic one-liners (“Let that sink in”, “Read that again”); staged run-ups (“Here’s the thing”, “Hot take”, “Let’s dive in”, “Let’s be honest”); sayings that sound deep (“The real question is”, “At its core”, “X is the new Y”); arguing with no one (“I’m not saying…”, “Most people think…”); question-then-answer reveals (“The result? …”).
- **Inflation:** AI vocabulary (delve, tapestry, testament, pivotal, leverage, seamless, unlock, showcase…); inflated significance (“a testament to”, “in today’s fast-paced world”, “evolving landscape”); trailing `-ing` phrases (”, ensuring…”, “, highlighting…”); borrowed authority (“Experts argue”, “Studies show” without a source).
- **Rhythm/formatting:** em dashes / spaced dashes joining clauses; emoji bullets and arrows; fake bold Unicode letters; “Label: explanation” rows / leaked markdown; rule-of-three triads; one-line-paragraph “broetry”; hashtag stacks (5+); engagement bait (“Agree?”, “Repost if…”, “Comment X and I’ll send…”); chatbot residue (“I hope this helps”, “Certainly!”); knowledge-limit hedges; summary markers (“In conclusion”, “TL;DR”, “Key takeaways”).
- Platform AI labels and self-disclosures (`#aiart`, “Made with AI”, etc.) are a separate level: never use AI-generated media without disclosure, and prefer our own designed artifacts over generic AI imagery.

Our `scripts/slop-audit.mjs` implements the strongest of these as deterministic errors/warnings. Treat the list as editorial review prompts, not authorship detection; in Persian content the same shapes appear translated (e.g. «حقیقت این است», «بیایید صادق باشیم», «نکتهٔ اصلی اینجاست»).

## 6. Iran / Persian-specific notes

- Use natural, spoken-but-professional Persian; no translated-English stiffness (“ما این را قادر می‌سازیم”, “تجربه‌ای را ارائه می‌دهیم”).
- Avoid generic Persian marketing lexicon: «راهکار جامع و یکپارچه»، «تجربه‌ای بی‌نظیر»، «به صورت هوشمندانه»، «در دنیای امروز»، «با ما همراه شوید»، «گامی مؤثر در».
- Respect RTL typography: zero letter-spacing on Persian text, correct punctuation (،؛؟), Persian digits inside Persian sentences when used, Latin technical terms isolated (FDI, CAPA, v2) so bidi does not scramble them.
- Keep the guardrails hard limits: no clinical diagnosis/treatment claims, no guarantees/certifications/awards, no unsourced numeric claims, no competitor attacks, no fake urgency. See `tools/social-studio/config/guardrails.json`.

## 7. Checklist for an Instagram carousel

- [ ] One sentence idea + real audience moment + point of view written before layout.
- [ ] Slide 1 has a concrete hook and a visual promise readable at thumbnail size.
- [ ] Slides 2–N each carry one beat; none could be deleted without loss.
- [ ] Every claim is true for the product or visibly labelled demo; no invented numbers/quotes/results.
- [ ] Copy passes vocabulary/structure checks (`slop-audit.mjs` + human read).
- [ ] Visuals use the CASE ROOM / editorial dossier system, not a generic template; layouts vary; type sizes readable on a phone; all 10 slides rendered and checked for overflow.
- [ ] Caption expands the idea, ends with one natural action, has 0–3 hashtags.
- [ ] Renders inspected full-size (no overflow, clipping, bidi breakage); alt texts present per slide and summary.
- [ ] `validate.mjs`, `slop-audit.mjs`, staging and review page updated.
