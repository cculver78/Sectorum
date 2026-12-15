import { Ship } from '../../models';
import { usePlayerStore } from '../../state/stores';

export type EffectiveOwnershipType =
  | 'personalOwner'
  | 'corporateOwner'
  | 'friendlyCorporate'
  | 'capturedNpcHull'
  | 'outsideOwner'
  | 'unowned';

export interface EffectiveOwnership {
  type: EffectiveOwnershipType;
  ownerName: string;
  isFriendly: boolean;
  canManage: boolean;
}

export function getEffectiveOwnership(ship: Ship): EffectiveOwnership {
  const playerState = usePlayerStore.getState();
  const player = playerState.player;

  if (!player) {
    return {
      type: 'outsideOwner',
      ownerName: ship.owningCorporationID > 0 ? (ship.owningCorporationName || 'Corporation') : (ship.owningPlayerName || 'Unknown'),
      isFriendly: false,
      canManage: false,
    };
  }

  // Handle unowned (disabled/abandoned/NPC)
  if (ship.owningPlayerID === 0 && ship.owningCorporationID === 0) {
    return {
      type: 'unowned',
      ownerName: ship.owningPlayerName || 'Unowned',
      isFriendly: false,
      canManage: false,
    };
  }

  // Handle corporate ownership
  if (ship.owningCorporationID > 0) {
    const isFriendly = player.corporationID > 0 && ship.owningCorporationID === player.corporationID;
    const corpName = ship.owningCorporationName || (isFriendly ? player.corporationName : '') || 'Corporation';
    return {
      type: isFriendly ? 'corporateOwner' : 'outsideOwner',
      ownerName: corpName,
      isFriendly,
      canManage: isFriendly,
    };
  }

  // Handle personal ownership
  if (ship.owningPlayerID === player.playerID) {
    return {
      type: 'personalOwner',
      ownerName: player.playerName,
      isFriendly: true,
      canManage: true,
    };
  }

  // Handle outside owner
  return {
    type: 'outsideOwner',
    ownerName: ship.owningPlayerName || 'Unknown',
    isFriendly: false,
    canManage: false,
  };
}

export function isCapturedNpcHull(ship: Ship): boolean {
  // If it's a known NPC class (like alien/police/pirate) but has a real player owner.
  return ship.owningPlayerID > 0 && 
         (ship.shipClassKey?.startsWith('alien') || ship.shipClassKey?.startsWith('police') || ship.shipClassKey?.startsWith('pirate') || ship.shipClassKey?.startsWith('story'));
}
