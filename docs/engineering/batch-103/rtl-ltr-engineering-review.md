# RTL/LTR Engineering Review (Batch103)

Document dir + logical CSS; LTR islands (`dir="ltr"`) for IDs/SKUs/FDI codes/tooth rows (anatomical, never mirrored); odontogram quadrants group correctly in both dirs; tables/drawers/dialogs/modal use logical properties; breadcrumbs/palette/keyboard unaffected by dir. fa+en verified live in E2E (`dl.lang` forcing); ar/de key parity via check-i18n. Units/currency/dates formatted per locale prefs; manufacturer codes never translated; no geo-inferred locale. No defects found.
