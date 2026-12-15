import { SectorumApi } from './client';
import { parseJsonPayload } from './protocol';
import { parsePlanet, type Planet } from '../models';

export class PlanetApi {
  constructor(private readonly api: SectorumApi) {}

  async landShip(
    galaxyId: number,
    shipId: number,
    sectorNumber: number,
    planetId: number,
    sessionGuid = '',
  ): Promise<string> {
    return this.api.command('landship', [galaxyId, shipId, sectorNumber, planetId], sessionGuid);
  }

  async launchShip(
    galaxyId: number,
    shipId: number,
    sectorNumber: number,
    planetId: number,
    sessionGuid = '',
  ): Promise<string> {
    return this.api.command('launchship', [galaxyId, shipId, sectorNumber, planetId], sessionGuid);
  }

  async getPlanetFromSector(
    galaxyId: number,
    sectorNumber: number,
    planetId: number,
    sessionGuid = '',
  ): Promise<Planet> {
    const response = await this.api.command(
      'getplanetfromsector',
      [galaxyId, sectorNumber, planetId],
      sessionGuid,
    );
    return parsePlanet(parseJsonPayload<Record<string, unknown>>(response));
  }

  async moveColonistsOnPlanet(
    galaxyId: number,
    shipId: number,
    sectorNumber: number,
    planetId: number,
    from: string,
    to: string,
    numberToMove: number,
    sessionGuid = '',
  ): Promise<string> {
    return this.api.command(
      'movecolonistsonplanet',
      [galaxyId, shipId, sectorNumber, planetId, from, to, numberToMove],
      sessionGuid,
    );
  }

  async savePlanetClaim(
    galaxyId: number,
    sectorNumber: number,
    planetId: number,
    personal: boolean,
    corporate: boolean,
    sessionGuid = '',
  ): Promise<string> {
    return this.api.command(
      'saveplanetclaim',
      [galaxyId, sectorNumber, planetId, personal ? 1 : 0, corporate ? 1 : 0],
      sessionGuid,
    );
  }

  async moveGoodsOnPlanet(
    galaxyId: number,
    shipId: number,
    sectorNumber: number,
    planetId: number,
    from: string,
    to: string,
    numberToMove: number,
    sessionGuid = '',
  ): Promise<string> {
    return this.api.command(
      'movegoodsonplanet',
      [galaxyId, shipId, sectorNumber, planetId, from, to, numberToMove],
      sessionGuid,
    );
  }

  async transferInventoryBetweenShipAndPlanet(
    galaxyId: number,
    shipId: number,
    sectorNumber: number,
    planetId: number,
    itemKey: string,
    amount: number,
    shipSourceMode: boolean,
    sourceInventoryId: number,
    sessionGuid = '',
  ): Promise<string> {
    return this.api.command(
      'transferinventorybetweenshipandplanet',
      [galaxyId, shipId, sectorNumber, planetId, itemKey, amount, shipSourceMode ? 1 : 0, sourceInventoryId],
      sessionGuid,
    );
  }

  async setFighterProductionEnabled(
    galaxyId: number,
    sectorNumber: number,
    planetId: number,
    enabled: boolean,
    sessionGuid = '',
  ): Promise<string> {
    return this.api.command(
      'setfighterproductionenabled',
      [galaxyId, sectorNumber, planetId, enabled ? 1 : 0],
      sessionGuid,
    );
  }

  async setMedicalPopulationControlEnabled(
    galaxyId: number,
    sectorNumber: number,
    planetId: number,
    enabled: boolean,
    sessionGuid = '',
  ): Promise<string> {
    return this.api.command(
      'setmedicalpopulationcontrol',
      [galaxyId, sectorNumber, planetId, enabled ? 1 : 0],
      sessionGuid,
    );
  }

  async upgradeCitadel(
    galaxyId: number,
    sectorNumber: number,
    planetId: number,
    sessionGuid = '',
  ): Promise<string> {
    return this.api.command('upgradecitadel', [galaxyId, sectorNumber, planetId], sessionGuid);
  }

  async rushCitadel(
    galaxyId: number,
    sectorNumber: number,
    planetId: number,
    sessionGuid = '',
  ): Promise<string> {
    return this.api.command('rushcitadel', [galaxyId, sectorNumber, planetId], sessionGuid);
  }

  async enterCitadel(
    galaxyId: number,
    shipId: number,
    sectorNumber: number,
    planetId: number,
    sessionGuid = '',
  ): Promise<string> {
    return this.api.command('entercitadel', [galaxyId, shipId, sectorNumber, planetId], sessionGuid);
  }

  async validateCitadelPassword(
    galaxyId: number,
    shipId: number,
    sectorNumber: number,
    planetId: number,
    password: string,
    sessionGuid = '',
  ): Promise<string> {
    return this.api.command('validatecitadelpassword', [galaxyId, shipId, sectorNumber, planetId, password], sessionGuid);
  }

  async setIonCannonMode(
    galaxyId: number,
    sectorNumber: number,
    planetId: number,
    sectorPct: number,
    groundPct: number,
    sessionGuid = '',
  ): Promise<string> {
    return this.api.command('setioncannonmode', [galaxyId, sectorNumber, planetId, sectorPct, groundPct], sessionGuid);
  }

  async transferCredits(
    galaxyId: number,
    shipId: number,
    sectorNumber: number,
    planetId: number,
    from: string,
    to: string,
    amount: number,
    sessionGuid = '',
  ): Promise<string> {
    return this.api.command('transfercredits', [galaxyId, shipId, sectorNumber, planetId, from, to, amount], sessionGuid);
  }

  async setCitadelPassword(
    galaxyId: number,
    shipId: number,
    sectorNumber: number,
    planetId: number,
    password: string,
    sessionGuid = '',
  ): Promise<string> {
    return this.api.command('setcitadelpassword', [galaxyId, shipId, sectorNumber, planetId, password], sessionGuid);
  }

  async setCombatComputerPct(
    galaxyId: number,
    sectorNumber: number,
    planetId: number,
    pct: number,
    sessionGuid = '',
  ): Promise<string> {
    return this.api.command('setcombatcomputerpct', [galaxyId, sectorNumber, planetId, pct], sessionGuid);
  }



  async movePlanet(
    galaxyId: number,
    planetId: number,
    currentSector: number,
    destinationSector: number,
    fuelCost: number,
    turnsNeeded: number,
    sessionGuid = '',
  ): Promise<string> {
    return this.api.command('moveplanetandshipsonplanet', [galaxyId, planetId, currentSector, destinationSector, fuelCost, turnsNeeded], sessionGuid);
  }

  async deployRedMatter(
    galaxyId: number,
    shipId: number,
    sectorNumber: number,
    planetId: number,
    deviceId: number,
    sessionGuid = '',
  ): Promise<string> {
    return this.api.command('deployredmatterdevice', [galaxyId, shipId, sectorNumber, planetId, deviceId], sessionGuid);
  }

  async deactivateRedMatter(
    galaxyId: number,
    shipId: number,
    sectorNumber: number,
    planetId: number,
    sessionGuid = '',
  ): Promise<string> {
    return this.api.command('deactivateredmatterdevice', [galaxyId, shipId, sectorNumber, planetId], sessionGuid);
  }

  async setTradeAgreementDetails(
    galaxyId: number,
    shipId: number,
    sectorNumber: number,
    planetId: number,
    fuelTradePct: number,
    organicsTradePct: number,
    equipmentTradePct: number,
    tradeAgreementActive: boolean,
    fuelBuyWeight: number,
    organicsBuyWeight: number,
    equipmentBuyWeight: number,
    sessionGuid = '',
    importAllocationIsPercentage = false,
  ): Promise<string> {
    return this.api.command(
      'settradeagreementdetails',
      [
        galaxyId,
        shipId,
        sectorNumber,
        planetId,
        fuelTradePct,
        organicsTradePct,
        equipmentTradePct,
        tradeAgreementActive ? 1 : 0,
        importAllocationIsPercentage
          ? `PCT:${fuelBuyWeight},${organicsBuyWeight},${equipmentBuyWeight}`
          : `${fuelBuyWeight},${organicsBuyWeight},${equipmentBuyWeight}`,
      ],
      sessionGuid,
    );
  }
}
