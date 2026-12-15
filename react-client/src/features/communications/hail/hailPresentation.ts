import type { CompactContact, InventoryItem, Ship } from '../../../models';

const SCRAMBLE_CHARACTERS = 'abcdefghijklmnopqrstuvwxyz.,ABCDEFGHIJKLMNOPQRSTUVWXYZ.,';

function hasUsableInventoryItem(item: InventoryItem): boolean {
  return Math.max(item.totalCount ?? 0, item.count ?? 0) > 0;
}

function inferAlienClassKey(ship: Ship): string | undefined {
  const ownerMatch = ship.owningPlayerName.match(/^Alien \((.+)\)$/i);
  if (ownerMatch?.[1]) return ownerMatch[1].trim().toLowerCase();

  const shipMatch = ship.shipName.match(/^(.+?) Ship$/i);
  return ship.owningPlayerIsAlien && shipMatch?.[1]
    ? shipMatch[1].trim().toLowerCase()
    : undefined;
}

export function createHailContact(ship: Ship): CompactContact {
  const isAlien = Boolean(ship.owningPlayerIsAlien);
  return {
    shipID: ship.shipID,
    ownerID: ship.owningPlayerID,
    name: ship.shipName || ship.owningPlayerName,
    isNpc: Boolean(ship.owningPlayerIsNpc),
    isAlien,
    alienClassKey: isAlien ? inferAlienClassKey(ship) : undefined,
  };
}

export function hasFullAlienTranslation(contact: CompactContact, ship?: Ship): boolean {
  if (!contact.isAlien) return true;
  if (!ship) return false;

  const alienClassKey = contact.alienClassKey?.trim().toLowerCase();
  return ship.inventory.some((item) => {
    if (!hasUsableInventoryItem(item)) return false;
    if (item.itemKey === 'crewCommunicationsOfficer' || item.itemKey === 'artifactMindMelder') {
      return true;
    }

    return Boolean(
      alienClassKey && item.itemDetails.trim().toLowerCase().endsWith(alienClassKey),
    );
  });
}

export function alienReplyScrambleIntensity(incomingReplyIndex: number): number {
  return Math.max(0.05, 0.6 - (incomingReplyIndex * 0.15));
}

export function scrambleAlienMessage(
  message: string,
  intensity: number,
  random: () => number = Math.random,
): string {
  let scrambled = '';
  const threshold = Math.trunc(intensity * 100);

  for (const character of message) {
    if (Math.trunc(random() * 100) < threshold) {
      const replacement = SCRAMBLE_CHARACTERS[
        Math.trunc(random() * SCRAMBLE_CHARACTERS.length)
      ];
      scrambled += replacement;

      if (Math.trunc(random() * 100) < 30) scrambled += replacement;
      if (Math.trunc(random() * 100) < 10) scrambled += replacement;
    } else {
      scrambled += character;
    }
  }

  return scrambled;
}

export function getContactImagePath(contact: CompactContact | null | undefined): string | null {
  if (!contact) return null;

  if (contact.isAlien && contact.alienClassKey) {
    return `${import.meta.env.BASE_URL}assets/images/aliens/${contact.alienClassKey.toLowerCase()}_portrait.png`;
  }

  if (contact.isNpc || contact.isAlien) {
    const nameStr = contact.name.toLowerCase();
    if (nameStr.includes('karen')) return `${import.meta.env.BASE_URL}assets/images/npcs/karen.png`;
    if (nameStr.includes('scraps')) return `${import.meta.env.BASE_URL}assets/images/npcs/scraps.png`;
    if (nameStr.includes('tom')) return `${import.meta.env.BASE_URL}assets/images/npcs/tom.png`;
    if (nameStr.includes('lenny')) return `${import.meta.env.BASE_URL}assets/images/npcs/lenny.png`;
    if (nameStr.includes('blorp')) return `${import.meta.env.BASE_URL}assets/images/npcs/blorp.png`;
  }

  return null;
}
