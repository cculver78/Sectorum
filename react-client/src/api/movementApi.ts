import { SectorumApi } from './client';

export class MovementApi {
  constructor(private readonly api: SectorumApi) {}

  async moveShip(
    galaxyId: number,
    shipId: number,
    toSn: number,
    usingWormDrive = false,
    usingAutopilot = false,
    pathStr = 'NONE',
    apMode = 'NONE',
    usingCompass = false,
    sessionGuid = '',
    allowRedSectors = false,
    requestedDestinationSector = 0,
  ): Promise<string> {
    return this.api.command(
      'moveship',
      [
        galaxyId,
        shipId,
        toSn,
        usingWormDrive ? 1 : 0,
        usingAutopilot ? 1 : 0,
        pathStr,
        apMode,
        usingCompass ? 1 : 0,
        allowRedSectors ? 1 : 0,
        requestedDestinationSector,
      ],
      sessionGuid,
    );
  }

  async continueShipMove(
    galaxyId: number,
    shipId: number,
    toSn: number,
    startStatus: number,
    stepAction: string,
    sessionGuid = '',
  ): Promise<string> {
    return this.api.command(
      'continueshipmove',
      [galaxyId, shipId, toSn, startStatus, stepAction],
      sessionGuid,
    );
  }

  async clearSectorEntryReport(
    galaxyId: number,
    shipId: number,
    sessionGuid = '',
  ): Promise<string> {
    return this.api.command('clearsectorentryreport', [galaxyId, shipId], sessionGuid);
  }

  async doesPlayerHaveWormDriveBeaconInSector(
    galaxyId: number,
    sectorNumber: number,
    sessionGuid = '',
  ): Promise<string> {
    return this.api.command(
      'doesplayerhavewormdrivebeaconinsector',
      [galaxyId, sectorNumber],
      sessionGuid,
    );
  }

  async navSentinelScan(
    galaxyId: number,
    shipId: number,
    targetSectorNumber: number,
    sessionGuid = '',
  ): Promise<string> {
    return this.api.command('navsentinelscan', [galaxyId, shipId, targetSectorNumber], sessionGuid);
  }
}
