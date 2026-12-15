import { TW_SEPARATOR } from '../../../api/protocol';
import type { PortSummary } from '../../../models';
import { formatEntityKey } from '../../../utils/formatters';
import { strongUnescape } from '../../../utils/unescape';

export interface StardockMercenary {
  name: string;
  itemKey: string;
  role: string;
  description: string;
  race: string;
  price: number;
  purchasedBy: number;
}

const CREW_ROLE_DESCRIPTIONS: Record<string, string> = {
  crewscienceofficer: 'Creating a planet with a Science Officer on board lets a planet start with 50% more raw materials.',
  crewtacticalofficer: 'Increases Combat Odds by .5.',
  crewcommunicationsofficer: 'Improves alien communications and relations, and picks up nearby distress signals, adventures, and enemy ship signatures within 2 jumps.',
  crewcaptain: 'Aliens attack 50% less. 50% off cloaking devices. Allows trade routes to run even if blocked.',
  crewchiefengineer: 'Turns per move is 1 less. Shields grow 10% per day. Fighters grow 5% per day.',
  crewsecuritychief: 'Reduces raid success odds by 50% against your ship. Also prevents pirates from ambushing you on adventures.',
  crewhelmsman: 'Avoids navhaz on sector entry.',
  crewmedicalofficer: 'Reduces death rate on your planets (must land on planet to trigger).',
  crewnavigator: 'Can safely use Wormdrive without fighters and reduces Wormdrive fuel cost by 50%.',
  crewcargospecialist: '10% discount on new hold purchases.',
  crewdiplomat: "Aliens like you better, and won't attack you.",
  crewoperationsexpert: 'Planets produce 5% more goods (must land on planet to trigger).',
  crewbountyhunter: '50% bonus on all bounties collected.',
  crewimporterexporter: 'Trade routes produce 30% more profit when on trade ship.',
  crewscavenger: 'Increases chances of successfully searching navhaz and reduces the chance of finding nothing in adventures.',
};

function positiveInteger(value: string): number | null {
  const parsed = Number(value);
  return Number.isInteger(parsed) && parsed > 0 ? parsed : null;
}

function normalizeItemKey(role: string): string {
  return role.replace(/crew/gi, 'crew');
}

export function getCrewRoleDescription(itemKey: string): string {
  return CREW_ROLE_DESCRIPTIONS[itemKey.toLowerCase()] || 'A skilled officer ready to serve aboard your ship.';
}

export function parseStardockMercenaries(rawMercs = ''): StardockMercenary[] {
  if (!rawMercs) return [];

  return strongUnescape(rawMercs)
    .split(TW_SEPARATOR)
    .map((record) => record.split('|').map((field) => field.trim()))
    .filter((fields) => fields.length >= 6)
    .map(([name, rawRole, description, race, rawPrice, rawPurchasedBy]) => {
      const itemKey = normalizeItemKey(rawRole);
      const price = positiveInteger(rawPrice);
      const purchasedBy = Number(rawPurchasedBy);
      if (!name || !itemKey || !race || price === null || !Number.isInteger(purchasedBy) || purchasedBy < 0) {
        return null;
      }

      return {
        name,
        itemKey,
        role: formatEntityKey(itemKey),
        description: description || getCrewRoleDescription(itemKey),
        race: formatEntityKey(race),
        price,
        purchasedBy,
      } satisfies StardockMercenary;
    })
    .filter((mercenary): mercenary is StardockMercenary => mercenary !== null);
}

export function portHasMercenaryRoster(port: Pick<PortSummary, 'portType' | 'mercs'> | null | undefined): boolean {
  return port?.portType === 3 && parseStardockMercenaries(port.mercs).length > 0;
}
