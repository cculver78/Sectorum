import type { Planet, PlanetClassInfo } from '../../models';

export interface FighterProductionBreakdown {
  fuel: number;
  organics: number;
  equipment: number;
  total: number;
  maximum: number;
}

function nonNegativeInteger(value: number | undefined): number {
  return Number.isFinite(value) ? Math.max(0, Math.floor(value as number)) : 0;
}

function fighterContribution(colonists: number, figFactor: number | undefined): number {
  const factor = nonNegativeInteger(figFactor);
  return factor > 0 ? Math.floor(nonNegativeInteger(colonists) / factor) : 0;
}

function preciseFighterContribution(colonists: number, figFactor: number | undefined): number {
  const factor = nonNegativeInteger(figFactor);
  return factor > 0 ? nonNegativeInteger(colonists) / factor : 0;
}

/**
 * Mirrors the server and classic-client fighter estimate: each assigned
 * colonist pool contributes through its class fig factor, then the combined
 * fractional result is floored and capped by the class maximum.
 */
export function getFighterProductionBreakdown(
  planet: Pick<Planet, 'citadelLevel' | 'colonistsOnFuel' | 'colonistsOnOrganics' | 'colonistsOnEquipment'>,
  planetClass?: PlanetClassInfo,
  exturnFraction = 1,
): FighterProductionBreakdown {
  const fuel = fighterContribution(planet.colonistsOnFuel, planetClass?.fuelToMakeFighter);
  const organics = fighterContribution(planet.colonistsOnOrganics, planetClass?.organicsToMakeFighter);
  const equipment = fighterContribution(planet.colonistsOnEquipment, planetClass?.equipmentToMakeFighter);
  const fraction = Number.isFinite(exturnFraction) ? Math.max(0, exturnFraction) : 0;
  const maximum = Math.max(0, Math.floor(nonNegativeInteger(planetClass?.maxFighterProduction) * fraction));

  if (planet.citadelLevel < 2 || !planetClass) {
    return { fuel: 0, organics: 0, equipment: 0, total: 0, maximum };
  }

  const preciseTotal = (
    preciseFighterContribution(planet.colonistsOnFuel, planetClass.fuelToMakeFighter)
    + preciseFighterContribution(planet.colonistsOnOrganics, planetClass.organicsToMakeFighter)
    + preciseFighterContribution(planet.colonistsOnEquipment, planetClass.equipmentToMakeFighter)
  );

  return {
    fuel,
    organics,
    equipment,
    total: Math.min(Math.floor(preciseTotal), maximum),
    maximum,
  };
}

export function getEnabledFighterProduction(
  planet: Pick<Planet, 'citadelLevel' | 'colonistsOnFuel' | 'colonistsOnOrganics' | 'colonistsOnEquipment' | 'fighterProductionEnabled'>,
  planetClass?: PlanetClassInfo,
  exturnFraction = 1,
): number {
  if (!planet.fighterProductionEnabled) return 0;
  return getFighterProductionBreakdown(planet, planetClass, exturnFraction).total;
}
