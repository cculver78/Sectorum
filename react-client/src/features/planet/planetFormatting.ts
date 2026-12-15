import type { Planet, PlanetClassInfo } from '../../models';

type PlanetDisplayOrder = Pick<Planet, 'planetID' | 'planetName'> & {
  sectorNumber?: number;
};

export type PlanetRegistrySortKey = 'sector' | 'name' | 'type' | 'fighters' | 'citadel' | 'treasury';
export type PlanetRegistrySortDirection = 'asc' | 'desc';

type PlanetRegistryRecord = Pick<
  Planet,
  'planetID' | 'planetName' | 'planetClassKey' | 'sectorNumber' | 'fighters' | 'citadelLevel' | 'treasury'
>;

const PLANET_NAME_COLLATOR = new Intl.Collator(undefined, {
  numeric: true,
  sensitivity: 'base',
});

const FALLBACK_PLANET_CLASS_NAMES: Record<string, string> = {
  M: 'Earth Like',
  K: 'Desert Wasteland',
  O: 'Oceanic',
  L: 'Mountainous',
  C: 'Glacial',
  H: 'Volcanic',
  V: 'Volcanic',
  U: 'Gaseous',
};

function resolvePlanetClassName(
  planet: Pick<Planet, 'planetClassKey'>,
  planetClasses: Record<string, Pick<PlanetClassInfo, 'classKey' | 'className'>>,
): { classKey: string; className: string } {
  const classKey = planet.planetClassKey.trim().toUpperCase();
  const classInfo = Object.values(planetClasses).find(
    (candidate) => candidate.classKey.trim().toUpperCase() === classKey,
  );
  return {
    classKey,
    className: classInfo?.className.trim() || FALLBACK_PLANET_CLASS_NAMES[classKey] || 'Unknown',
  };
}

export function getPlanetTypeLabel(
  planet: Pick<Planet, 'planetClassKey'>,
  planetClasses: Record<string, Pick<PlanetClassInfo, 'classKey' | 'className'>> = {},
): string {
  const { classKey, className } = resolvePlanetClassName(planet, planetClasses);

  return classKey ? `${className} (${classKey})` : className;
}

export function formatPlanetTypeDisplayLabel(
  planet: Pick<Planet, 'planetClassKey'>,
  planetClasses: Record<string, Pick<PlanetClassInfo, 'classKey' | 'className'>> = {},
): string {
  const { classKey, className } = resolvePlanetClassName(planet, planetClasses);
  return classKey ? `(${classKey}) ${className}` : className;
}

export function formatPlanetDisplayName(
  planet: Pick<Planet, 'planetName' | 'planetClassKey'>,
): string {
  return planet.planetName.trim();
}

/**
 * Keep planet lists ordered by the name commanders can actually see.
 * Sector and ID are only deterministic tie-breakers for duplicate names.
 */
export function sortPlanetsForDisplay<T extends PlanetDisplayOrder>(planets: readonly T[]): T[] {
  return [...planets].sort((left, right) => (
    PLANET_NAME_COLLATOR.compare(left.planetName.trim(), right.planetName.trim())
    || (left.sectorNumber ?? 0) - (right.sectorNumber ?? 0)
    || left.planetID - right.planetID
  ));
}

/** Sort the full planet registry by a visible table column. */
export function sortPlanetsForRegistry<T extends PlanetRegistryRecord>(
  planets: readonly T[],
  sortKey: PlanetRegistrySortKey,
  direction: PlanetRegistrySortDirection,
  planetClasses: Record<string, Pick<PlanetClassInfo, 'classKey' | 'className'>> = {},
): T[] {
  const multiplier = direction === 'asc' ? 1 : -1;
  const sorted = [...planets].sort((left, right) => {
    let comparison = 0;
    if (sortKey === 'name') {
      comparison = PLANET_NAME_COLLATOR.compare(left.planetName.trim(), right.planetName.trim());
    } else if (sortKey === 'type') {
      comparison = PLANET_NAME_COLLATOR.compare(
        getPlanetTypeLabel(left, planetClasses),
        getPlanetTypeLabel(right, planetClasses),
      );
    } else if (sortKey === 'sector') {
      comparison = left.sectorNumber - right.sectorNumber;
    } else if (sortKey === 'fighters') {
      comparison = left.fighters - right.fighters;
    } else if (sortKey === 'citadel') {
      comparison = left.citadelLevel - right.citadelLevel;
    } else if (sortKey === 'treasury') {
      comparison = left.treasury - right.treasury;
    }

    if (comparison !== 0) return comparison * multiplier;

    return PLANET_NAME_COLLATOR.compare(left.planetName.trim(), right.planetName.trim())
      || left.sectorNumber - right.sectorNumber
      || left.planetID - right.planetID;
  });

  return sorted;
}
