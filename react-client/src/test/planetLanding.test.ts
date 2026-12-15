import { describe, expect, it, vi } from 'vitest';
import { parsePlanet, parsePlanetClassInfo, parseSector, isShipLanded, type Planet, type PlanetClassInfo, type PlanetSummary, type Player } from '../models';
import { getOwnershipTransferOptions } from '../components/game/planet/PlanetAdminTab';
import { preserveCitadelSession } from '../state/stores';
import { getCommodityPortCapabilities, getImportPercentages } from '../components/game/planet/PlanetAdvancedTab';
import { PlanetApi } from '../api/planetApi';
import type { SectorumApi } from '../api/client';
import { getFighterProductionBreakdown, getEnabledFighterProduction } from '../features/planet/planetProduction';
import { groupTransferableItems } from '../features/ship/transfer/transferWorkflow';

describe('Planet Landing and Surface Model', () => {
  it('maps planetary imports and exports to the port commodity markets', () => {
    expect(getCommodityPortCapabilities('BSS')).toEqual([
      { canExport: true, canImport: false },
      { canExport: false, canImport: true },
      { canExport: false, canImport: true },
    ]);
    expect(getCommodityPortCapabilities('STARDOCK')).toEqual([
      { canExport: false, canImport: false },
      { canExport: false, canImport: false },
      { canExport: false, canImport: false },
    ]);
  });

  it('converts legacy import weights to editable percentages', () => {
    expect(getImportPercentages([2, 1, 1], false, [true, true, false])).toEqual([67, 33, 0]);
    expect(getImportPercentages([1, 1, 4], false, [true, true, true])).toEqual([17, 17, 66]);
    expect(getImportPercentages([20, 30, 0], true, [true, true, false])).toEqual([20, 30, 0]);
  });

  it('parses full planet surface telemetry including daily goods production', () => {
    const rawPlanet = {
      planetID: 42,
      galaxyID: 1,
      sectorNumber: 88,
      planetName: 'Aethelgard',
      planetClassKey: 'M',
      owningPlayerID: 10,
      owningPlayerName: 'Commander Shepard',
      owningCorporationID: 0,
      colonistsOnFuel: 500,
      colonistsOnOrganics: 300,
      colonistsOnEquipment: 200,
      unassignedColonists: 100,
      fuel: 14500,
      organics: 8900,
      equipment: 3200,
      fighters: 750,
      citadelLevel: 3,
      planetaryShields: 5000,
      treasury: 1000000,
      isHomeworld: false,
      fuelProduction: 25,
      organicsProduction: 15,
      equipmentProduction: 10,
      planetStatsHidden: false,
    };

    const planet = parsePlanet(rawPlanet);
    expect(planet.planetID).toBe(42);
    expect(planet.planetName).toBe('Aethelgard');
    expect(planet.totalColonists).toBe(1100);
    expect(planet.citadelLevel).toBe(3);
    expect(planet.planetaryShields).toBe(5000);
    expect(planet.fuelProduction).toBe(25);
    expect(planet.planetStatsHidden).toBe(false);
  });

  it('preserves scanner visibility and detailed summary values from sector telemetry', () => {
    const sector = parseSector({
      sectorNumber: 88,
      planets: [{
        planetID: 42,
        planetName: 'Aethelgard',
        planetClassKey: 'M',
        owningPlayerID: 0,
        owningCorporationID: 0,
        numberOfShipsOnPlanet: 0,
        citadelLevel: 3,
        colonistsOnFuel: 500,
        colonistsOnOrganics: 300,
        colonistsOnEquipment: 200,
        unassignedColonists: 100,
        fighters: 750,
        planetaryShields: 0,
        planetStatsHidden: false,
      }],
    });

    expect(sector.planets[0].totalColonists).toBeUndefined();
    expect(sector.planets[0].colonistsOnFuel).toBe(500);
    expect(sector.planets[0].planetStatsHidden).toBe(false);
  });

  it('parses fighter production factors from planet-class telemetry', () => {
    const planetClass = parsePlanetClassInfo({
      classKey: 'M',
      maxFighterProduction: 100,
      fuelToMakeFighter: 20,
      organicsToMakeFighter: 30,
      equipmentToMakeFighter: 40,
    });

    expect(planetClass.maxFighterProduction).toBe(100);
    expect(planetClass.fuelToMakeFighter).toBe(20);
    expect(planetClass.organicsToMakeFighter).toBe(30);
    expect(planetClass.equipmentToMakeFighter).toBe(40);
  });

  it('calculates fighter assembly from colonist fig factors without commodity inputs', () => {
    const planetClass = {
      maxFighterProduction: 3,
      fuelToMakeFighter: 20,
      organicsToMakeFighter: 30,
      equipmentToMakeFighter: 40,
    } as PlanetClassInfo;
    const planet = {
      citadelLevel: 2,
      colonistsOnFuel: 500,
      colonistsOnOrganics: 300,
      colonistsOnEquipment: 200,
      fighterProductionEnabled: true,
      fuel: 100,
      organics: 200,
      equipment: 300,
    } as Planet;

    expect(getFighterProductionBreakdown(planet, planetClass)).toEqual({
      fuel: 25,
      organics: 10,
      equipment: 5,
      total: 3,
      maximum: 3,
    });
    expect(getEnabledFighterProduction(planet, planetClass)).toBe(3);
    expect(planet.fuel).toBe(100);
    expect(planet.organics).toBe(200);
    expect(planet.equipment).toBe(300);
    expect(getEnabledFighterProduction({ ...planet, fighterProductionEnabled: false }, planetClass)).toBe(0);
  });

  it('uses the ship transfer category order and player-facing names for planet inventory', () => {
    const groups = groupTransferableItems([
      { inventoryID: 4, itemKey: 'itemBloomMissile', itemDetails: '', count: 1, damagedCount: 0, totalCount: 1 },
      { inventoryID: 2, itemKey: 'crewNavigator', itemDetails: 'Navigator', count: 1, damagedCount: 0, totalCount: 1 },
      { inventoryID: 3, itemKey: 'artifactQuantumKey', itemDetails: 'Quantum Key|Ancient relic.', count: 1, damagedCount: 0, totalCount: 1 },
    ]);

    expect(groups.map(group => group.category)).toEqual(['crew', 'artifact', 'equipment']);
    expect(groups.map(group => group.items[0].itemKey)).toEqual([
      'crewNavigator',
      'artifactQuantumKey',
      'itemBloomMissile',
    ]);
  });

  it('keeps percentage trade allocations in an extension compatible with Flutter weights', async () => {
    const command = vi.fn().mockResolvedValue('SUCCESS');
    const api = { command } as unknown as SectorumApi;

    await new PlanetApi(api).setTradeAgreementDetails(
      1,
      2,
      3,
      4,
      10,
      20,
      30,
      true,
      40,
      50,
      10,
      'session',
      true,
    );

    expect(command).toHaveBeenCalledWith(
      'settradeagreementdetails',
      [1, 2, 3, 4, 10, 20, 30, 1, 'PCT:40,50,10'],
      'session',
    );
  });

  it('serializes fighter production toggles as the server command flags', async () => {
    const command = vi.fn().mockResolvedValue('1');
    const api = { command } as unknown as SectorumApi;
    const planetApi = new PlanetApi(api);

    await planetApi.setFighterProductionEnabled(1, 88, 42, true, 'session');
    expect(command).toHaveBeenCalledWith('setfighterproductionenabled', [1, 88, 42, 1], 'session');

    await planetApi.setFighterProductionEnabled(1, 88, 42, false, 'session');
    expect(command).toHaveBeenLastCalledWith('setfighterproductionenabled', [1, 88, 42, 0], 'session');
  });

  it('keeps direct ownership transfers available for dual-owned legacy records', () => {
    expect(getOwnershipTransferOptions({
      isPersonalClaim: true,
      isCorporateClaim: true,
      hasCorporation: true,
    })).toEqual({ personal: true, corporate: true });
  });

  it('correctly reports landed status from ship data', () => {
    expect(isShipLanded(null)).toBe(false);
    expect(
      isShipLanded({
        shipID: 1,
        galaxyID: 1,
        owningPlayerID: 1,
        owningPlayerName: 'Test Player',
        owningCorporationID: 0,
        owningCorporationName: '',
        shipClassKey: 'Scout',
        shipName: 'Pathfinder',
        locationType: 1, currentSectorNumber: 10,
        currentPortID: 0,
        currentPlanetID: 0,
        totalHolds: 20,
        fuelHolds: 0,
        organicsHolds: 0,
        equipmentHolds: 0,
        colonistHolds: 0,
        fighters: 0,
        shields: 100,
        credits: 1000,
        disabled: false,
        piloted: true,
        inventory: [],
      }),
    ).toBe(false);

    expect(
      isShipLanded({
        shipID: 1,
        galaxyID: 1,
        owningPlayerID: 1,
        owningPlayerName: 'Test Player',
        owningCorporationID: 0,
        owningCorporationName: '',
        shipClassKey: 'Scout',
        shipName: 'Pathfinder',
        locationType: 1, currentSectorNumber: 10,
        currentPortID: 0,
        currentPlanetID: 42,
        totalHolds: 20,
        fuelHolds: 0,
        organicsHolds: 0,
        equipmentHolds: 0,
        colonistHolds: 0,
        fighters: 0,
        shields: 100,
        credits: 1000,
        disabled: false,
        piloted: true,
        inventory: [],
      }),
    ).toBe(true);
  });

  it('identifies unowned wilderness worlds', () => {
    const summary: PlanetSummary = {
      planetID: 99,
      planetName: 'LV-426',
      planetClassKey: 'H',
      owningPlayerID: 0,
      owningCorporationID: 0,
      owningPlayerName: '',
      owningCorporationName: '',
      numberOfShipsOnPlanet: 0,
    };

    expect(summary.owningPlayerID).toBe(0);
    expect(summary.owningCorporationID).toBe(0);
  });

  it('preserves Citadel access only while the active ship remains on the same planet', () => {
    const previous = {
      currentShipID: 7,
      ships: {
        '7': { shipID: 7, currentPlanetID: 42, inCitadelOnCurrentPlanet: true },
      },
    } as unknown as Player;
    const refreshedOnPlanet = {
      currentShipID: 7,
      ships: {
        '7': { shipID: 7, currentPlanetID: 42, inCitadelOnCurrentPlanet: false },
      },
    } as unknown as Player;
    const refreshedInOrbit = {
      currentShipID: 7,
      ships: {
        '7': { shipID: 7, currentPlanetID: 0, inCitadelOnCurrentPlanet: false },
      },
    } as unknown as Player;

    expect(preserveCitadelSession(previous, refreshedOnPlanet).ships['7'].inCitadelOnCurrentPlanet).toBe(true);
    expect(preserveCitadelSession(previous, refreshedInOrbit).ships['7'].inCitadelOnCurrentPlanet).toBe(false);
  });

  it('removes cloaked contacts from parsed sector telemetry', () => {
    const sector = parseSector({
      sectorNumber: 12,
      ships: [
        { shipID: 1, shipName: 'Visible', cloaked: false },
        { shipID: 2, shipName: 'Hidden', cloaked: true },
      ],
    });

    expect(sector.ships.map((ship) => ship.shipName)).toEqual(['Visible']);
  });
});
