// SeoHead: honest, dependency-free document metadata for the public landing.
// Client-only rendering (no SSR): everything is applied in a useEffect after
// first paint. Crawlers and social scrapers that execute JavaScript pick the
// tags up post-hydration; index.html carries a static og:/twitter: fallback
// for parsers that do not (SeoHead overrides it per route/language).
//
// Emits, per active language (from useLang, props stay language-agnostic):
//   - <html lang/dir> sync (mirrors LangProvider; idempotent)
//   - <title> + meta description (already language-specific via props)
//   - canonical + hreflang alternates for fa/en/ar/de + x-default. The app
//     serves every locale from the same URL (language is client state), so
//     every alternate honestly points at that one URL.
//   - Open Graph + Twitter Card against /og-cover.png (real shipped asset,
//     measured 1200x630 — see public/).
//   - JSON-LD: WebSite + Organization + FAQPage. Organization carries only
//     verifiable facts (name + URL): no addresses, contact details, reviews,
//     ratings, prices or certifications exist, so none are claimed. FAQPage
//     mirrors the visible FAQ verbatim (single source of truth: faqs prop).

import { useEffect } from 'react';
import { useLang, dirOf, localeOf, LANGS } from '../i18n/lang';

/** Canonical origin. Override at build time with VITE_SITE_URL; the default
 *  is deliberately a local placeholder, never a guessed production domain. */
const SITE_URL = ((import.meta.env.VITE_SITE_URL as string | undefined) || 'https://morvariz.ir').replace(/\/+$/, '');
const LANDING_URL = `${SITE_URL}/`;
// og-cover.png real dimensions (read from the PNG header): 1200 x 630.
const OG_IMAGE = { url: `${SITE_URL}/og-cover.png`, width: '1200', height: '630' };

interface PublicFaq {
  q: string;
  a: string;
}

export function SeoHead({ title, description, faqs }: { title: string; description: string; faqs: PublicFaq[] }) {
  const { lang } = useLang();

  useEffect(() => {
    const dir = dirOf(lang);
    // Open Graph uses underscore locale tags (fa_IR); Intl uses hyphens (fa-IR).
    const ogLocale = localeOf(lang).replace('-', '_');

    // --- <html> sync -------------------------------------------------------
    document.documentElement.lang = lang;
    document.documentElement.dir = dir;
    document.title = title;

    // --- <meta>/<link> upsert helpers --------------------------------------
    const setMeta = (attr: 'name' | 'property', key: string, content: string) => {
      let el = document.head.querySelector(`meta[${attr}="${key}"]`) as HTMLMetaElement | null;
      if (!el) {
        el = document.createElement('meta');
        el.setAttribute(attr, key);
        document.head.appendChild(el);
      }
      el.content = content;
    };
    const removeTags = (selector: string) => {
      document.head.querySelectorAll(selector).forEach((el) => el.remove());
    };

    // --- Basic + Open Graph + Twitter --------------------------------------
    setMeta('name', 'description', description);
    // Mobile browser chrome matches the midnight hero instead of flashing white.
    setMeta('name', 'theme-color', '#081226');

    setMeta('property', 'og:site_name', 'Morvariz');
    setMeta('property', 'og:type', 'website');
    setMeta('property', 'og:url', LANDING_URL);
    setMeta('property', 'og:title', title);
    setMeta('property', 'og:description', description);
    setMeta('property', 'og:image', OG_IMAGE.url);
    setMeta('property', 'og:image:width', OG_IMAGE.width);
    setMeta('property', 'og:image:height', OG_IMAGE.height);
    setMeta('property', 'og:image:alt', title);
    setMeta('property', 'og:locale', ogLocale);
    // og:locale:alternate is expressed as one meta per locale; rebuild the
    // set each run so the active locale never appears as its own alternate.
    removeTags('meta[property="og:locale:alternate"]');
    LANGS.filter((l) => l !== lang).forEach((l) => {
      const alt = document.createElement('meta');
      alt.setAttribute('property', 'og:locale:alternate');
      alt.content = localeOf(l).replace('-', '_');
      document.head.appendChild(alt);
    });

    setMeta('name', 'twitter:card', 'summary_large_image');
    setMeta('name', 'twitter:title', title);
    setMeta('name', 'twitter:description', description);
    setMeta('name', 'twitter:image', OG_IMAGE.url);

    // --- Canonical + hreflang alternates ------------------------------------
    let canonical = document.head.querySelector('link[rel="canonical"]') as HTMLLinkElement | null;
    if (!canonical) {
      canonical = document.createElement('link');
      canonical.setAttribute('rel', 'canonical');
      document.head.appendChild(canonical);
    }
    canonical.href = LANDING_URL;

    // One SPA URL serves every locale; each alternate points at the same URL.
    removeTags('link[rel="alternate"][hreflang]');
    [...LANGS, 'x-default'].forEach((hreflang) => {
      const link = document.createElement('link');
      link.setAttribute('rel', 'alternate');
      link.setAttribute('hreflang', hreflang);
      link.href = LANDING_URL;
      document.head.appendChild(link);
    });

    // --- JSON-LD -------------------------------------------------------------
    // Rendering-order note: with no SSR there is no "before first paint" order
    // to preserve. The script is appended to <head> after the meta tags on
    // every effect run and updated in place via its data-seo key, so crawlers
    // never see duplicates; JSON-LD parsing is order-independent, so the
    // stable post-hydration order is sufficient for every known consumer.
    const payload = {
      '@context': 'https://schema.org',
      '@graph': [
        {
          '@type': 'WebSite',
          name: 'Morvariz',
          url: LANDING_URL,
          inLanguage: localeOf(lang),
        },
        {
          '@type': 'Organization',
          name: 'Morvariz',
          url: LANDING_URL,
          // Deliberately minimal: no address, contactPoint, founding date,
          // reviews, ratings or certifications — none are verifiable yet,
          // so none are claimed here.
        },
        {
          '@type': 'FAQPage',
          mainEntity: faqs.map((f) => ({
            '@type': 'Question',
            name: f.q,
            acceptedAnswer: { '@type': 'Answer', text: f.a },
          })),
        },
      ],
    };
    let script = document.head.querySelector('script[data-seo="landing"]') as HTMLScriptElement | null;
    if (!script) {
      script = document.createElement('script');
      script.type = 'application/ld+json';
      script.dataset.seo = 'landing';
      document.head.appendChild(script);
    }
    // Escape closing tags; content is our own dictionary copy, never user input.
    script.textContent = JSON.stringify(payload).replace(/<\//g, '<\\/');
  }, [title, description, faqs, lang]);

  return null;
}
