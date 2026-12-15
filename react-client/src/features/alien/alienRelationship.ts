import type { AlienClass, Player, Ship } from '../../models';

export type AlienStanding = 'hostile' | 'friendly' | 'neutral';

export interface AlienRelationship {
  underlying: AlienStanding;
  effective: AlienStanding;
  modifiers: string[];
}

function keys(value: string | undefined): Set<string> {
  value ??= '';
  return new Set(value.split(',').map(key => key.trim().toLowerCase()).filter(Boolean));
}

function hasItem(ship: Ship | undefined, itemKey: string): boolean {
  return Boolean(ship?.inventory.some(item =>
    item.count > 0 && item.itemKey.toLowerCase() === itemKey.toLowerCase()));
}

export function getAlienRelationship(player: Player, alien: AlienClass, ship?: Ship): AlienRelationship {
  const alienKey = alien.alienClassKey.trim().toLowerCase();
  const enemies = keys(player.enemyAliens || '');
  const allies = keys(player.tradeAllies || '');

  let underlying: AlienStanding = 'neutral';
  if (enemies.has(alienKey)) {
    underlying = 'hostile';
  } else if (allies.has(alienKey)
    || (alien.alignment === 'good' && player.alignment >= 1000)
    || (alien.alignment === 'evil' && player.alignment <= -1000)
    || (alien.alignment === 'neutral' && player.experience >= 1000)) {
    underlying = 'friendly';
  } else if ((alien.alignment === 'good' && player.experience >= 100 && player.alignment <= -100)
    || (alien.alignment === 'evil' && player.experience >= 100 && player.alignment >= 100)
    || (alien.alignment === 'neutral' && player.experience < 100)) {
    underlying = 'hostile';
  }

  const modifiers: string[] = [];
  if (hasItem(ship, 'artifactCosmicResonator')) modifiers.push('Cosmic Resonator pacification');
  if (hasItem(ship, 'crewDiplomat')) modifiers.push('Diplomat protection');
  if (ship?.inventory.some(item => item.count > 0
    && item.itemKey.toLowerCase().startsWith('crew')
    && item.itemDetails.trim().toLowerCase().endsWith(alienKey))) {
    modifiers.push(`${alien.alienClassName} crew member aboard`);
  }

  const wantedGoods = alien.artifactsWanted.split(',').map(key => key.trim().toLowerCase()).filter(Boolean);
  if (wantedGoods.some(key => hasItem(ship, `tradegood${key}`))) {
    modifiers.push('wanted alien trade good aboard');
  }

  return {
    underlying,
    effective: modifiers.length > 0 ? 'friendly' : underlying,
    modifiers,
  };
}
