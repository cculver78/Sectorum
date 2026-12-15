import { describe, it, expect, beforeEach, vi } from 'vitest';
import { useGameStore } from './useGameStore';
import { useSessionStore } from './useSessionStore';
import { sectorumApi } from '../api/client';
import { type Player, type Sector } from '../models';

vi.mock('../api/client', () => ({
  sectorumApi: {
    getPlayer: vi.fn(),
    getSector: vi.fn(),
  },
  SectorumApiError: class SectorumApiError extends Error {
    code?: string;
    constructor(message: string, code?: string) {
      super(message);
      this.code = code;
    }
  },
}));

describe('useGameStore', () => {
  beforeEach(() => {
    useSessionStore.setState({
      status: 'authenticated-in-galaxy',
      user: null,
      sessionGuid: 'guid',
      activeGalaxyId: 42,
      error: '',
    });
    useGameStore.getState().reset();
    vi.clearAllMocks();
  });

  it('loads the player before requesting the player current sector', async () => {
    const player = { currentSectorNumber: 55 } as Player;
    const sector = { sectorNumber: 55 } as Sector;
    vi.mocked(sectorumApi.getPlayer).mockResolvedValue(player);
    vi.mocked(sectorumApi.getSector).mockResolvedValue(sector);

    await useGameStore.getState().hydrate();

    expect(sectorumApi.getPlayer).toHaveBeenCalledWith(42, 'guid');
    expect(sectorumApi.getSector).toHaveBeenCalledWith(42, 55, 'guid');
    const playerCallOrder = (sectorumApi.getPlayer as unknown as { mock: { invocationCallOrder: number[] } }).mock.invocationCallOrder[0];
    const sectorCallOrder = (sectorumApi.getSector as unknown as { mock: { invocationCallOrder: number[] } }).mock.invocationCallOrder[0];
    expect(playerCallOrder).toBeLessThan(sectorCallOrder);
    expect(useGameStore.getState().player).toBe(player);
    expect(useGameStore.getState().sector).toBe(sector);
  });
});
