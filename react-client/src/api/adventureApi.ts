import { SectorumApi } from './client';

export class AdventureApi {
  constructor(private readonly api: SectorumApi) {}

  /**
   * Send the goonadventure command.
   * Args: [galaxyId, shipId, sectorNumber, isNavHaz (0 or 1)]
   * Returns: raw result string from server — either "0" on failure, or
   * "rewardType___TW___rewardData" on success.
   */
  async goOnAdventure(
    galaxyId: number,
    shipId: number,
    sectorNumber: number,
    isNavHaz: boolean,
    sessionGuid = '',
  ): Promise<string> {
    return this.api.command(
      'goonadventure',
      [galaxyId, shipId, sectorNumber, isNavHaz ? 1 : 0],
      sessionGuid,
    );
  }
}
