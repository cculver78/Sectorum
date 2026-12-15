export function formatEntityKey(key: string): string {
  if (!key) return '';

  // Alien trade goods: "Tradegoodnyx" → "Nyx Trade Goods"
  const tradeGoodMatch = key.match(/^[Tt]rade[Gg]ood(.+)$/);
  if (tradeGoodMatch) {
    const raceName = tradeGoodMatch[1];
    return raceName.charAt(0).toUpperCase() + raceName.slice(1) + ' Trade Goods';
  }

  // Remove item/crew/artifact prefixes
  let formatted = key.replace(/^(item|crew|artifact)(?=[A-Z]|\s)/i, '').trim();
  // Split camel case
  formatted = formatted.replace(/([a-z0-9])([A-Z])/g, '$1 $2').trim();
  // Collapse consecutive spaces
  formatted = formatted.replace(/\s+/g, ' ');
  // Capitalize first letter
  if (formatted.length > 0) {
    formatted = formatted.charAt(0).toUpperCase() + formatted.slice(1);
  }
  // Strip redundant leading "Artifact" prefix if present
  formatted = formatted.replace(/^Artifact\s+/i, '');
  return formatted;
}

export function formatShipClass(key: string): string {
  if (!key) return '';
  const k = key.toLowerCase();
  
  // Specific known classes without camelCase
  if (k === 'imperialcruiser') return 'Imperial Cruiser';
  if (k === 'merchantfreighter') return 'Merchant Freighter';
  if (k === 'scoutship') return 'Scout Ship';
  if (k === 'battleship') return 'Battleship';
  if (k === 'destroyer') return 'Destroyer';
  if (k === 'escapepod') return 'Escape Pod';

  return formatEntityKey(key);
}

export function formatPlanetClass(classKey: string): string {
  if (!classKey) return 'UNKNOWN';
  const k = classKey.toUpperCase();
  switch (k) {
    case 'M': return 'EARTH-LIKE';
    case 'K': return 'DESERT';
    case 'O': return 'OCEANIC';
    case 'L': return 'MOUNTAINOUS';
    case 'C': return 'GLACIAL';
    case 'H': return 'VOLCANIC';
    case 'U': return 'GASEOUS';
    default: return 'UNKNOWN';
  }
}

export function formatItemDetails(itemKey: string, itemDetails: string): { name: string; description: string; species?: string; power?: string } {
  let displayName = formatEntityKey(itemKey);
  let displayDesc = itemDetails || 'Ship Hardware / Equipment';
  let species: string | undefined;
  let power: string | undefined;

  const isCrew = itemKey.toLowerCase().startsWith('crew');
  const isArtifact = itemKey.toLowerCase().startsWith('artifact');

  if (itemDetails && itemDetails.includes('|')) {
    const parts = itemDetails.split('|');

    if (isCrew) {
      // Crew format: Name|Description|Race -> display as Role (Name)
      const crewName = parts[0].trim();
      const role = displayName;
      const hasDistinctName = crewName.length > 0 && crewName.toLowerCase() !== role.toLowerCase();
      displayName = hasDistinctName ? `${role} (${crewName})` : role;
      if (parts.length > 1) {
        displayDesc = parts[1].trim();
      }
      if (parts.length >= 3) {
        species = parts[2].trim();
        if (species) {
          species = species.charAt(0).toUpperCase() + species.slice(1);
        }
      }
    } else if (isArtifact) {
      // Artifact format: Name|Description|Power|PowerDescription
      let cleanName = parts[0].trim();
      if (cleanName.toLowerCase() === itemKey.toLowerCase() || /^artifact[A-Z]/i.test(cleanName)) {
        cleanName = formatEntityKey(cleanName);
      }
      cleanName = cleanName.replace(/^Artifact\s+/i, '');
      displayName = cleanName || displayName;

      if (parts.length >= 4) {
        displayDesc = parts[1].trim();
        const powerName = parts[2].trim();
        const powerDesc = parts[3].trim().replace(/^Power Description:\s*/i, '');
        power = `${powerName} — ${powerDesc}`;
      } else if (parts.length >= 2) {
        displayDesc = parts.slice(1).join(' — ').trim();
      }
    } else if (parts.length >= 2) {
      displayName = `${parts[0].trim()} (${displayName})`;
      displayDesc = parts.slice(1).join(' — ').trim();
    }
  }

  if (isArtifact) {
    displayName = displayName.replace(/^Artifact\s+/i, '');
  }

  return { name: displayName, description: displayDesc, species, power };
}

export function formatNumber(value: number | string | undefined | null): string {
  if (value === undefined || value === null) return '0';
  const num = typeof value === 'string' ? Number(value) : value;
  if (isNaN(num)) return String(value);
  return num.toLocaleString();
}
