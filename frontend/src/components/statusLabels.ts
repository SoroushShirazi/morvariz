// Shared label maps for server codes that are not covered by StatusText:
// production priorities travel as enum names (Low/Normal/High/Urgent) but every
// surface must render the localized dictionary label, never the raw code.

export interface PriorityLabelDict {
  prioLow: string;
  prioNormal: string;
  prioHigh: string;
  prioUrgent: string;
}

/** Localized production priority. Unknown codes fall back to the raw code so a
 *  future server value degrades to readable text instead of a blank cell. */
export function priorityLabel(dict: PriorityLabelDict, code?: string | null): string {
  switch (code) {
    case 'Low': return dict.prioLow;
    case 'Normal': return dict.prioNormal;
    case 'High': return dict.prioHigh;
    case 'Urgent': return dict.prioUrgent;
    default: return code ?? dict.prioNormal;
  }
}
