import { afterEach, describe, expect, it, vi } from 'vitest';
import { ProtocolCodes } from '../api/protocolCodes';
import { sectorumApi } from '../api/client';
import { useCasinoStore, isEmptyZetronaAwaitingBets } from '../stores/useCasinoStore';
import { useGalaxyStore, usePlayerStore, useSessionStore } from '../state/stores';
import type { Player, Ship } from '../models';

describe('casino lifecycle', () => {
  afterEach(() => {
    vi.restoreAllMocks();
    useCasinoStore.getState().reset();
    usePlayerStore.getState().reset();
    useGalaxyStore.getState().reset();
    useSessionStore.setState({ sessionGuid: '' });
  });

  it('recognizes an untouched Zetrona session without treating a bet as empty', () => {
    expect(isEmptyZetronaAwaitingBets('V1|ZETRONA|AWAITING_BETS|0,0,0,0,0,0,0')).toBe(true);
    expect(isEmptyZetronaAwaitingBets('V1|ZETRONA|AWAITING_BETS|401|0,0,0,0,0,0,0')).toBe(true);
    expect(isEmptyZetronaAwaitingBets('V1|ZETRONA|AWAITING_BETS|0,10,0,0,0,0,0')).toBe(false);
    expect(isEmptyZetronaAwaitingBets('V1|ZETRONA|GAME_OVER|1|0,0,0,0,0,0,0|0')).toBe(false);
  });

  it('returns to the selector when the server rejects a new Zetrona start', async () => {
    useGalaxyStore.setState({ activeGalaxyId: 7 });
    useSessionStore.setState({ sessionGuid: 'session-guid' });
    useCasinoStore.setState({ phase: 'playing', activeGame: 'zetronawheel' });
    vi.spyOn(sectorumApi.casino, 'startGame').mockResolvedValue(ProtocolCodes.FAILURE);

    await expect(useCasinoStore.getState().startGame(0)).resolves.toBeNull();

    expect(useCasinoStore.getState().phase).toBe('selector');
    expect(useCasinoStore.getState().activeGame).toBeNull();
    expect(useCasinoStore.getState().error).toBe('Failed to start game.');
  });

  it('abandoning Zetrona clears the server session before returning to the selector', async () => {
    const ship = {
      shipID: 101,
      credits: 5000,
    } as Ship;
    const player = {
      galaxyID: 7,
      currentShipID: 101,
      activeCasinoGame: 'zetronawheel',
      ships: { '101': ship },
    } as unknown as Player;
    const load = vi.fn().mockResolvedValue(undefined);

    useGalaxyStore.setState({ activeGalaxyId: 7 });
    useSessionStore.setState({ sessionGuid: 'session-guid' });
    usePlayerStore.setState({ player, load });
    useCasinoStore.setState({ phase: 'playing', activeGame: 'zetronawheel' });
    const endGame = vi.spyOn(sectorumApi.casino, 'endGame').mockResolvedValue(ProtocolCodes.SUCCESS);

    await expect(useCasinoStore.getState().abandonActiveGame()).resolves.toBe(true);

    expect(endGame).toHaveBeenCalledWith(7, 101, 'zetronawheel', 0, 'session-guid');
    expect(load).toHaveBeenCalledWith(7);
    expect(useCasinoStore.getState().phase).toBe('selector');
    expect(useCasinoStore.getState().activeGame).toBeNull();
  });
});
