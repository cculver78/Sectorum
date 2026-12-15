import type { Player, Ship } from '../../models';

type ShipPasswordOwner = Pick<Ship, 'owningPlayerID' | 'owningCorporationID'>;
type PasswordManager = Pick<Player, 'playerID' | 'corporationID' | 'corporation'>;

export function isCorporationCeo(player: PasswordManager): boolean {
  return Boolean(
    player.corporation
    && player.corporationID > 0
    && player.corporation.corporationID === player.corporationID
    && player.corporation.owningPlayerID === player.playerID,
  );
}

/** Personal hull owners may manage their own passwords; corporate hulls are CEO-managed. */
export function canManageShipPassword(ship: ShipPasswordOwner, player: PasswordManager): boolean {
  if (ship.owningCorporationID > 0) return isCorporationCeo(player);
  return ship.owningPlayerID === player.playerID;
}
