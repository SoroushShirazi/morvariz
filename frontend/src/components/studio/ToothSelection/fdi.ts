// ITEM 02 — Tooth Selection, STEP B: canonical FDI identity (frontend mirror).
//
// Canonical source of truth is the server: `src/DentalLab.Domain/Cases/ToothNumbering.cs`
// (FDI is the stored clinical identity on `CaseLine.Tooth`; Universal and Palmer are
// display/export notations derived from it). This module mirrors that catalog 1:1 so the
// Studio 2D map, the info panel, and validation share one identity without inventing
// positions. Anything outside the 52-position catalog is rejected — never rendered,
// never persisted. Client format gate reuses `utils/tooth.isValidFdiTooth`.
//
// ORIENTATION CONVENTION (documented once, shared by map + panel):
//   * Anatomical layout is always LTR: patient-right quadrants on the VIEWER'S left,
//     patient-left quadrants on the viewer's right — even inside an RTL (fa/ar) page.
//     The grid carries `dir="ltr"`; only the surrounding prose follows page direction.
//   * FDI codes themselves are LTR islands (`dir="ltr"`, `.tnum`): "16" never flips to "61".
//   * FDI 11–18  = permanent upper right (patient right, viewer's left).
//     FDI 21–28  = permanent upper left  (patient left, viewer's right).
//     FDI 31–38  = permanent lower left  (patient left, viewer's right).
//     FDI 41–48  = permanent lower right (patient right, viewer's left).
//     FDI 51–55/61–65/71–75/81–85 = deciduous, same quadrant geography.
//   * No fake anatomy: kinds (incisor/canine/premolar/molar) come from this catalog only;
//     the buttons render FDI numbers + localized kind/status text, never tooth drawings.

import { isValidFdiTooth } from '../../../utils/tooth';
import type { Dict } from '../../../i18n/strings';

export type ToothNotation = 'fdi' | 'universal' | 'palmer';
export type Dentition = 'permanent' | 'deciduous';
export type ToothArch = 'maxilla' | 'mandible';
export type ToothKind = 'incisor' | 'canine' | 'premolar' | 'molar';

/** Display notation for one catalog tooth while canonical identity stays FDI. */
export function toothNotation(tooth: ToothDescriptor, notation: ToothNotation = 'fdi'): string {
  if (notation === 'universal') return tooth.universal;
  if (notation === 'palmer') return tooth.palmer;
  return tooth.code;
}

/** Case-aware presence of one FDI position. Never a treatment record. */
export type ToothStatus =
  | 'anatomical' // in the 52 catalog, no case data attached
  | 'inCase' // at least one CaseLine.Tooth references this FDI on the active case
  | 'restoration' // an assigned restoration references this FDI (CaseLine unit role)
  | 'pendingDesign' // a pending DesignRevisionRequest references this FDI
  | 'blocked' // case/task state blocks work on this tooth (still selectable, read-only intent)
  | 'invalid'; // failed the FDI gate — rendered as a notice, never as a tooth

export interface ToothDescriptor {
  code: string;
  dentition: Dentition;
  arch: ToothArch;
  quadrant: number;
  position: number;
  kind: ToothKind;
  universal: string;
  palmer: string;
}

function kindOf(position: number, permanent: boolean): ToothKind {
  if (position === 1 || position === 2) return 'incisor';
  if (position === 3) return 'canine';
  if (position === 4 || position === 5) return permanent ? 'premolar' : 'molar';
  return 'molar';
}

function toUniversal(dentition: Dentition, quadrant: number, position: number): string {
  if (dentition === 'deciduous') {
    const index =
      quadrant === 5 ? 5 - position : quadrant === 6 ? 4 + position : quadrant === 7 ? 15 - position : 14 + position;
    return String.fromCharCode('A'.charCodeAt(0) + index);
  }
  const n =
    quadrant === 1 ? 9 - position : quadrant === 2 ? 8 + position : quadrant === 3 ? 25 - position : 33 - position;
  return String(n);
}

function toPalmer(dentition: Dentition, quadrant: number, position: number): string {
  const mark = dentition === 'deciduous' ? String.fromCharCode('A'.charCodeAt(0) + position - 1) : String(position);
  if (quadrant === 1 || quadrant === 5) return `${mark}┘`;
  if (quadrant === 2 || quadrant === 6) return `└${mark}`;
  if (quadrant === 3 || quadrant === 7) return `┌${mark}`;
  return `${mark}┐`;
}

function buildCatalog(): ToothDescriptor[] {
  const out: ToothDescriptor[] = [];
  for (const quadrant of [1, 2, 3, 4]) {
    const dentition: Dentition = 'permanent';
    const arch: ToothArch = quadrant <= 2 ? 'maxilla' : 'mandible';
    for (let position = 1; position <= 8; position++) {
      const code = `${quadrant}${position}`;
      out.push({
        code,
        dentition,
        arch,
        quadrant,
        position,
        kind: kindOf(position, true),
        universal: toUniversal(dentition, quadrant, position),
        palmer: toPalmer(dentition, quadrant, position),
      });
    }
  }
  for (const quadrant of [5, 6, 7, 8]) {
    const dentition: Dentition = 'deciduous';
    const arch: ToothArch = quadrant <= 6 ? 'maxilla' : 'mandible';
    for (let position = 1; position <= 5; position++) {
      const code = `${quadrant}${position}`;
      out.push({
        code,
        dentition,
        arch,
        quadrant,
        position,
        kind: kindOf(position, false),
        universal: toUniversal(dentition, quadrant, position),
        palmer: toPalmer(dentition, quadrant, position),
      });
    }
  }
  return out;
}

const CATALOG: ToothDescriptor[] = buildCatalog();

const BY_CODE: ReadonlyMap<string, ToothDescriptor> = new Map(CATALOG.map((t) => [t.code, t]));

/** All 52 supported positions in FDI order (permanent 11–48, deciduous 51–85). */
export function allTeeth(): ToothDescriptor[] {
  return [...CATALOG];
}

/** Format gate: shared client helper (trims; rejects anything outside the catalog). */
export function isFdi(input: string): boolean {
  return isValidFdiTooth(input);
}

/** Canonical lookup. Returns null for anything outside the 52-position catalog. */
export function describeFdi(input: string): ToothDescriptor | null {
  const code = (input ?? '').trim();
  if (!isValidFdiTooth(code)) return null;
  return BY_CODE.get(code) ?? null;
}

export function teethOfDentition(dentition: Dentition): ToothDescriptor[] {
  return CATALOG.filter((t) => t.dentition === dentition);
}

function rowOf(quadrant: number, reverse: boolean): ToothDescriptor[] {
  return CATALOG.filter((t) => t.quadrant === quadrant).sort((a, b) =>
    reverse ? b.position - a.position : a.position - b.position,
  );
}

export interface ArchDisplayRows {
  upperRight: ToothDescriptor[];
  upperLeft: ToothDescriptor[];
  lowerLeft: ToothDescriptor[];
  lowerRight: ToothDescriptor[];
}

/**
 * Display order for the anatomical grid (viewer perspective, always LTR):
 * upper row = right-quadrant (reversed, distal→mesial toward midline) then left-quadrant;
 * lower row = left-quadrant then right-quadrant (reversed). The midline sits between
 * the two quadrant groups in both rows.
 */
export function archDisplayRows(dentition: Dentition): ArchDisplayRows {
  const q = dentition === 'permanent' ? [1, 2, 3, 4] : [5, 6, 7, 8];
  return {
    upperRight: rowOf(q[0], true),
    upperLeft: rowOf(q[1], false),
    lowerLeft: rowOf(q[2], false),
    lowerRight: rowOf(q[3], true),
  };
}

export interface ToothCaseContext {
  /** FDI codes referenced by CaseLine.Tooth on the active case. */
  inCase: ReadonlySet<string>;
  /** FDI codes with an assigned restoration (CaseLine unit role). */
  restoration: ReadonlySet<string>;
  /** FDI codes referenced by a pending DesignRevisionRequest.Tooth. */
  pendingDesign: ReadonlySet<string>;
  /** FDI codes blocked by case/task state (selectable, read-only intent). */
  blocked: ReadonlySet<string>;
}

export const EMPTY_CASE_CONTEXT: ToothCaseContext = {
  inCase: new Set(),
  restoration: new Set(),
  pendingDesign: new Set(),
  blocked: new Set(),
};

/**
 * Case-aware status for one FDI code. Precedence is explicit and documented:
 * invalid > blocked > pendingDesign > restoration > inCase > anatomical.
 * Selection is never treatment: this status only describes recorded data.
 */
export function resolveToothStatus(code: string, ctx: ToothCaseContext = EMPTY_CASE_CONTEXT): ToothStatus {
  const c = (code ?? '').trim();
  if (!isValidFdiTooth(c)) return 'invalid';
  if (ctx.blocked.has(c)) return 'blocked';
  if (ctx.pendingDesign.has(c)) return 'pendingDesign';
  if (ctx.restoration.has(c)) return 'restoration';
  if (ctx.inCase.has(c)) return 'inCase';
  return 'anatomical';
}

function quadrantLabel(t: Dict, quadrant: number): string {
  if (quadrant === 1 || quadrant === 5) return t.chartUpperRight;
  if (quadrant === 2 || quadrant === 6) return t.chartUpperLeft;
  if (quadrant === 3 || quadrant === 7) return t.chartLowerLeft;
  return t.chartLowerRight;
}

function kindLabel(t: Dict, kind: ToothKind): string {
  if (kind === 'incisor') return t.kindIncisor;
  if (kind === 'canine') return t.kindCanine;
  if (kind === 'premolar') return t.kindPremolar;
  return t.kindMolar;
}

/**
 * Screen-reader label for one tooth, e.g. "Upper right first molar, FDI 16".
 * Built from existing dictionary keys (quadrant + kind + FDI code island) so no new
 * dictionary entry is required; locales without an ordinal pattern fall back to the
 * "quadrant · kind · position N · FDI code" composition.
 */
export function screenReaderLabel(t: Dict, tooth: ToothDescriptor): string {
  return `${quadrantLabel(t, tooth.quadrant)} · ${kindLabel(t, tooth.kind)} · ${t.chartPosition} ${tooth.position} · FDI ${tooth.code}`;
}
