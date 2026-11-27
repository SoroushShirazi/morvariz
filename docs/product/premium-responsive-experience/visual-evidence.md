# Visual Evidence (MP10)

`docs/product/premium-responsive-experience/evidence/` — real app, Test stack, seeded orgs, light theme.

| File | Route / viewport / lang | Proves |
|---|---|---|
| `mp10-cases-desktop-en.png` | /cases 1440×900 EN | full intake wizard + filter toolbar + list, no overflow |
| `mp10-cases-tablet-en.png` | /cases 768×1024 EN | two-column collapse, readable rows |
| `mp10-cases-mobile-en.png` | /cases 390×844 EN | wrapped steps, single-column form, bottom nav, no overflow |
| `mp10-home-mobile-en.png` | /home 390×844 EN | mobile shell, dashboard stacking |
| `mp10-home-mobile-fa.png` | /home 390×844 FA | RTL mirror, Persian labels/date, bottom nav |
| `mp10-notifications-mobile-en.png` | /notifications 390×844 EN | stacked filters, feed readability |
| `mp10-queue-mobile-en.png` | /queue 390×844 EN | task cards, bulk panel stacking |
| `mp10-production-tablet-en.png` | /production 1180×820 EN | rail + 2×2 board at landscape |
| `mp10-studio-mobile-en.png` | /studio 390×844 EN | contained preset strip scroll, honest empty viewer, bottom nav |
| `mp10-cases-desktop-de.png` | /cases 1440×900 DE | long-compound filter labels unclipped |

Inspected: no page-level overflow (asserted in tests + eyeballed), clipped identities now carry `title`, touch targets keep 44px floor, keyboard-visible focus, reduced motion intact. Studio shot shows viewing-only state honestly (no CAD-on-phone claims).
