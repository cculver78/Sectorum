import { SectorumApi } from './client';

export class ShipApi {
  constructor(private readonly api: SectorumApi) {}

  async setShipPassword(
    galaxyId: number,
    shipId: number,
    password: string,
    sessionGuid = ''
  ): Promise<string> {
    return this.api.command(
      'setshippassword',
      [galaxyId, shipId, password],
      sessionGuid,
    );
  }

  async reRegisterShip(
    galaxyId: number,
    shipId: number,
    shipName: string,
    sessionGuid = '',
  ): Promise<string> {
    return this.api.command(
      'reregistership',
      [galaxyId, shipId, shipName],
      sessionGuid,
    );
  }

  async boardShip(
    galaxyId: number,
    shipToBoardId: number,
    sectorNumber: number,
    oldPassword = '',
    newPassword = '',
    claimAsCorporate = 0,
    sessionGuid = ''
  ): Promise<string> {
    return this.api.command(
      'boardship',
      [
        galaxyId,
        shipToBoardId,
        sectorNumber,
        oldPassword,
        newPassword,
        claimAsCorporate,
      ],
      sessionGuid
    );
  }

  async validateShipBoardPassword(
    galaxyId: number,
    shipToBoardId: number,
    sectorNumber: number,
    oldPassword = '',
    sessionGuid = ''
  ): Promise<string> {
    return this.api.command(
      'validateshipboardpassword',
      [galaxyId, shipToBoardId, sectorNumber, oldPassword],
      sessionGuid
    );
  }

  async transferInventoryBetweenShips(
    galaxyId: number,
    fromShipId: number,
    toShipId: number,
    toPlayerId: number,
    itemKey: string,
    amountToTransfer: number,
    sourceInventoryId: number,
    sessionGuid = ''
  ): Promise<string> {
    return this.api.command(
      'transferinventorybetweenships',
      [
        galaxyId,
        fromShipId,
        toShipId,
        toPlayerId,
        itemKey,
        amountToTransfer,
        sourceInventoryId,
      ],
      sessionGuid
    );
  }

  async towShip(
    galaxyId: number,
    shipToTowId: number,
    sectorNumber: number,
    password = '',
    sessionGuid = ''
  ): Promise<string> {
    return this.api.command(
      'towship',
      [galaxyId, shipToTowId, sectorNumber, password],
      sessionGuid
    );
  }

  async activateCloakingDevice(
    galaxyId: number,
    shipId: number,
    sessionGuid = '',
  ): Promise<string> {
    return this.api.command(
      'activatecloakingdevice',
      [galaxyId, shipId],
      sessionGuid,
    );
  }

  async releaseTow(
    galaxyId: number,
    shipId: number,
    sessionGuid = ''
  ): Promise<string> {
    return this.api.command('releasetow', [galaxyId, shipId], sessionGuid);
  }

  async breakTow(
    galaxyId: number,
    shipId: number,
    sessionGuid = ''
  ): Promise<string> {
    return this.api.command('breaktow', [galaxyId, shipId], sessionGuid);
  }
}
