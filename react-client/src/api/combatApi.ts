import { SectorumApi } from './client';

export class CombatApi {
  constructor(private readonly api: SectorumApi) {}

  async attackShip(
    galaxyId: number,
    attackingShipId: number,
    defendingShipId: number,
    attackingFighters: number,
    alienAttacking: boolean,
    sessionGuid = '',
  ): Promise<string> {
    return this.api.command(
      'attackship',
      [
        galaxyId,
        attackingShipId,
        defendingShipId,
        attackingFighters,
        alienAttacking ? 1 : 0,
      ],
      sessionGuid,
    );
  }

  async raidShip(
    galaxyId: number,
    raidingShipId: number,
    defendingShipId: number,
    raidType: string,
    alienRaiding: boolean,
    sessionGuid = '',
  ): Promise<string> {
    return this.api.command(
      'raidship',
      [
        galaxyId,
        raidingShipId,
        defendingShipId,
        raidType,
        alienRaiding ? 1 : 0,
      ],
      sessionGuid,
    );
  }
}
