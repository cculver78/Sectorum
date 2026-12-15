import type { Planet, PlanetSummary, Player } from '../../models';

type PlanetOwnership = Pick<Planet | PlanetSummary, 'owningPlayerID' | 'owningCorporationID'>;
type PlanetAccessPlayer = Pick<Player, 'playerID' | 'corporationID'> & {
  corporation?: Pick<NonNullable<Player['corporation']>, 'owningPlayerID'> | null;
};

/**
 * Planet administration is personal-owner or corporation-CEO access. Other
 * corporation members may still be treated as friendly by combat rules, but
 * they do not receive the owner-only defense controls in the client.
 */
export function isPlanetOwnerOrCorporationCeo(
  planet: PlanetOwnership,
  player: PlanetAccessPlayer | null | undefined,
): boolean {
  if (!player) return false;

  if (planet.owningPlayerID > 0 && planet.owningPlayerID === player.playerID) {
    return true;
  }

  return planet.owningCorporationID > 0
    && planet.owningCorporationID === player.corporationID
    && player.corporation?.owningPlayerID === player.playerID;
}
