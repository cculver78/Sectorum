export interface ParsedGravityScanItem {
  raw: string;
  target: string;
  isCurrentSector: boolean;
  sectorNumber?: number;
  hasAnomaly: boolean;
  density: number | null;
  isEmpty: boolean;
  statusText?: string;
}

export interface ParsedGravityScanReport {
  raw: string;
  items: ParsedGravityScanItem[];
}

/**
 * Safely parses the Gravity Scanner server output string.
 * Example server responses:
 * "Sector #908,ANOMALY13954"
 * "Sector #908,1240"
 * "Sector #908,EMPTY"
 * "Sector #908,ANOMALYEMPTY"
 * "Alpha Centauri,ANOMALY520\nSector #12,EMPTY"
 * "Not enough turns"
 * "0"
 */
export function parseGravityScanResult(rawResult: string): ParsedGravityScanReport {
  if (!rawResult || typeof rawResult !== 'string') {
    return { raw: '', items: [] };
  }

  let raw = rawResult.trim();
  if (!raw) {
    return { raw: '', items: [] };
  }

  // The backend uses ___TW___ as a delimiter for multiple sectors
  raw = raw.replace(/___TW___/g, '\n');

  const lines = raw.split(/\r?\n/).map((l) => l.trim()).filter(Boolean);
  const items: ParsedGravityScanItem[] = [];

  for (const line of lines) {
    if (line.includes(',')) {
      const [targetPart, ...dataParts] = line.split(',');
      const dataPart = dataParts.join(',').trim();
      const target = targetPart.trim();

      const sectorMatch = target.match(/#(\d+)/) || target.match(/Sector\s+(\d+)/i);
      const sectorNumber = sectorMatch ? parseInt(sectorMatch[1], 10) : undefined;

      const hasAnomaly = dataPart.toUpperCase().includes('ANOMALY');
      const cleanData = dataPart.replace(/ANOMALY/gi, '').trim();
      const isEmpty = cleanData.toUpperCase() === 'EMPTY' || cleanData === '0';

      let density: number | null = null;
      if (!isEmpty && /^\d+$/.test(cleanData)) {
        density = parseInt(cleanData, 10);
      }

      items.push({
        raw: line,
        target,
        isCurrentSector: false, // will be evaluated dynamically by the UI
        sectorNumber,
        hasAnomaly,
        density,
        isEmpty,
        statusText: density !== null ? `${density.toLocaleString()} D` : isEmpty ? 'EMPTY' : dataPart,
      });
    } else {
      // Single line status or error like "Not enough turns" or "0"
      items.push({
        raw: line,
        target: 'System',
        isCurrentSector: false,
        hasAnomaly: false,
        density: null,
        isEmpty: line === '0',
        statusText: line,
      });
    }
  }

  return { raw, items };
}
