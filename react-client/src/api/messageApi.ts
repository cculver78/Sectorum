import { SectorumApi } from './client';

export class MessageApi {
  constructor(private readonly api: SectorumApi) {}

  async getPlayerMessages(
    galaxyId: number,
    playerId: number,
    sessionGuid = '',
  ): Promise<string> {
    return this.api.command(
      'getplayermessages',
      [galaxyId, playerId],
      sessionGuid,
      // Pass bypassLock = true or something? 
      // The old getplayermessages used to skip UI locks.
      // this.api.command doesn't have a bypassLock flag natively unless we add it, but it does have `skipGlobalLoader`!
      0, // timeout
      true, // skipGlobalLoader
    );
  }
}
