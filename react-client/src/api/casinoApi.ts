import { SectorumApi } from './client';

function createCasinoRequestId(): string {
  if (globalThis.crypto?.randomUUID) {
    return globalThis.crypto.randomUUID();
  }

  return `${Date.now().toString(36)}-${Math.random().toString(36).slice(2)}`;
}

/**
 * Casino API methods — all three casino server commands.
 *
 * Route parameter mapping:
 *   startcasinogame:       galaxyId(long0), game(string1), wager(long2)
 *   casinocommand:         galaxyId(long0), shipId(long1), sectorNumber(int2),
 *                          game(string3), arg1-5(string4-8) — empty strings sent as "_E_"
 *   playerendscasinogame:  galaxyId(long0), shipId(long1), game(string2), creditsWon(long3)
 */
export class CasinoApi {
  constructor(private readonly api: SectorumApi) {}

  async startGame(
    galaxyId: number,
    game: string,
    wager: number,
    sessionGuid = '',
  ): Promise<string> {
    return this.api.command('startcasinogame', [galaxyId, game, wager], sessionGuid);
  }

  async sendCommand(
    galaxyId: number,
    shipId: number,
    sectorNumber: number,
    game: string,
    args: string[] = [],
    sessionGuid = '',
  ): Promise<string> {
    // Pad to 5 args, using '_E_' for empty (server translates '_E_' to '').
    // Procyon also validates the body request ID, so keep it identical to the
    // idempotency header generated for this command.
    const paddedArgs: string[] = [];
    for (let i = 0; i < 5; i++) {
      paddedArgs.push(args[i] || '_E_');
    }

    const requestId = paddedArgs[4] === '_E_' ? createCasinoRequestId() : paddedArgs[4];
    paddedArgs[4] = requestId;

    return this.api.command(
      'casinocommand',
      [galaxyId, shipId, sectorNumber, game, ...paddedArgs],
      sessionGuid,
      0,
      false,
      requestId,
    );
  }

  async endGame(
    galaxyId: number,
    shipId: number,
    game: string,
    creditsWon: number,
    sessionGuid = '',
  ): Promise<string> {
    return this.api.command(
      'playerendscasinogame',
      [galaxyId, shipId, game, creditsWon],
      sessionGuid,
    );
  }
}
