import { SectorumApi } from './client';

export class DeploymentApi {
  constructor(private readonly api: SectorumApi) {}

  async deployFighters(
    galaxyId: number,
    playerId: number,
    sectorNumber: number,
    shipId: number,
    itemKey: string,
    deployCount: number,
    ownership: string,
    mode: string,
    sessionGuid = ''
  ): Promise<string> {
    return this.api.command(
      'deployfighters',
      [
        galaxyId,
        playerId,
        sectorNumber,
        shipId,
        itemKey,
        deployCount,
        ownership,
        mode,
      ],
      sessionGuid
    );
  }

  async recoverFighters(
    galaxyId: number,
    playerId: number,
    sectorNumber: number,
    shipId: number,
    sectorItemId: number,
    count: number,
    sessionGuid = ''
  ): Promise<string> {
    return this.api.command(
      'recoverfighters',
      [galaxyId, playerId, sectorNumber, shipId, sectorItemId, count],
      sessionGuid
    );
  }

  async deployMines(
    galaxyId: number,
    playerId: number,
    sectorNumber: number,
    shipId: number,
    itemKey: string,
    deployCount: number,
    ownership: string,
    sessionGuid = ''
  ): Promise<string> {
    return this.api.command(
      'deploymines',
      [
        galaxyId,
        playerId,
        sectorNumber,
        shipId,
        itemKey,
        deployCount,
        ownership,
      ],
      sessionGuid
    );
  }

  async recoverMines(
    galaxyId: number,
    playerId: number,
    sectorNumber: number,
    shipId: number,
    sectorItemId: number,
    sessionGuid = ''
  ): Promise<string> {
    return this.api.command(
      'recovermines',
      [galaxyId, playerId, sectorNumber, shipId, sectorItemId],
      sessionGuid
    );
  }

  async removeTrackingMine(
    galaxyId: number,
    shipId: number,
    sessionGuid = ''
  ): Promise<string> {
    return this.api.command(
      'removetrackingmine',
      [galaxyId, shipId],
      sessionGuid
    );
  }

  async deployMarkerBeacon(
    galaxyId: number,
    playerId: number,
    sectorNumber: number,
    shipId: number,
    inventoryId: number,
    message: string,
    sessionGuid = ''
  ): Promise<string> {
    return this.api.command(
      'deploymarkerbeacon',
      [galaxyId, playerId, sectorNumber, shipId, inventoryId, message],
      sessionGuid
    );
  }

  async destroySectorItem(
    galaxyId: number,
    playerId: number,
    sectorNumber: number,
    shipId: number,
    sectorItemId: number,
    sessionGuid = ''
  ): Promise<string> {
    return this.api.command(
      'destroysectoritem',
      [galaxyId, playerId, sectorNumber, shipId, sectorItemId],
      sessionGuid
    );
  }
}
