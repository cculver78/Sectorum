import { SectorumApi } from './client';

export class SectorActionsApi {
  constructor(private readonly api: SectorumApi) {}

  async runSpectrographicScanner(
    galaxyId: number,
    shipId: number,
    targetSectorNumber: number,
    sessionGuid = ''
  ): Promise<string> {
    return this.api.command(
      'runspectrographicscanner',
      [galaxyId, shipId, targetSectorNumber],
      sessionGuid
    );
  }

  async fireMineDisruptors(
    galaxyId: number,
    shipId: number,
    targetSectorNumber: number,
    cnt: number,
    ownership: string,
    sessionGuid = ''
  ): Promise<string> {
    return this.api.command(
      'fireminedisruptors',
      [galaxyId, shipId, targetSectorNumber, cnt, ownership],
      sessionGuid
    );
  }

  async launchPhotonMissiles(
    galaxyId: number,
    shipId: number,
    targetSectorNumber: number,
    cnt: number,
    ownership: string,
    sessionGuid = ''
  ): Promise<string> {
    return this.api.command(
      'launchphotonmissiles',
      [galaxyId, shipId, targetSectorNumber, cnt, ownership],
      sessionGuid
    );
  }

  async fireBloomMissile(
    galaxyId: number,
    shipId: number,
    sectorNumber: number,
    inventoryId: number,
    claimAsCorporate: number,
    sessionGuid = ''
  ): Promise<string> {
    return this.api.command(
      'firebloommissile',
      [galaxyId, shipId, sectorNumber, inventoryId, claimAsCorporate],
      sessionGuid
    );
  }

  async launchSubspaceProbe(
    galaxyId: number,
    shipId: number,
    sectorNumber: number,
    inventoryId: number,
    startSector: number,
    sessionGuid = ''
  ): Promise<string> {
    let res = await this.api.command(
      'launchsubspaceprobe',
      [galaxyId, shipId, sectorNumber, inventoryId, startSector],
      sessionGuid
    );
    if (!res || res === '0') {
      // Fallback for legacy live server signature (4 parameters)
      res = await this.api.command(
        'launchsubspaceprobe',
        [galaxyId, shipId, sectorNumber, inventoryId],
        sessionGuid
      );
    }
    return res;
  }

  async buildPort(
    galaxyId: number,
    shipId: number,
    sectorNumber: number,
    portClassification: number,
    startProductivity: number,
    startCredits: number,
    sessionGuid = ''
  ): Promise<string> {
    return this.api.command(
      'buildport',
      [galaxyId, shipId, sectorNumber, portClassification, startProductivity, startCredits],
      sessionGuid
    );
  }

  async attackPort(
    galaxyId: number,
    shipId: number,
    sectorNumber: number,
    sessionGuid = ''
  ): Promise<string> {
    return this.api.command(
      'attackport',
      [galaxyId, shipId, sectorNumber],
      sessionGuid
    );
  }

  async getPlanetsWithCitadelInRange(
    galaxyId: number,
    sectorNumber: number,
    sessionGuid = ''
  ): Promise<string> {
    return this.api.command(
      'getplanetswithcitadelinrange',
      [galaxyId, sectorNumber],
      sessionGuid
    );
  }

  async jettisonCargo(
    galaxyId: number,
    shipId: number,
    sectorNumber: number,
    itemKey: string,
    inventoryId: number,
    amount: number,
    sessionGuid = ''
  ): Promise<string> {
    return this.api.command(
      'jettisoncargo',
      [galaxyId, shipId, sectorNumber, itemKey, inventoryId, amount],
      sessionGuid
    );
  }
}
