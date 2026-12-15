import { describe, it, expect, vi, beforeEach } from 'vitest';
import { BUILTIN_FUNCTIONS } from './Builtins';
import { useGameStore } from '../state/useGameStore';
import { useSessionStore } from '../state/useSessionStore';
import { SectorumApiError, sectorumApi } from '../api/client';
import { ProtocolCodes } from '../api/protocolCodes';

vi.mock('../api/client', () => ({
  SectorumApiError: class MockSectorumApiError extends Error {
    code?: string;

    constructor(message: string, code?: string) {
      super(message);
      this.name = 'SectorumApiError';
      this.code = code;
    }
  },
  sectorumApi: {
    map: {
      getShortestPath: vi.fn(),
    },
  },
}));

vi.mock('../state/useGameStore', () => ({
  useGameStore: {
    getState: vi.fn(),
  },
}));

vi.mock('../state/useSessionStore', () => ({
  useSessionStore: {
    getState: vi.fn(),
  },
}));

describe('Builtins', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    vi.mocked(useSessionStore.getState).mockReturnValue({
      activeGalaxyId: 42,
      sessionGuid: 'session-123',
    } as any);

    vi.mocked(useGameStore.getState).mockReturnValue({
      player: {
        playerName: 'Commander Test',
        turnsLeft: 1500,
        bankCredits: 250000,
        currentSectorNumber: 1,
        currentShipID: 100,
        alignment: 50,
        experience: 1200,
        ships: {
          100: {
            shipID: 100,
            shipName: 'Explorer Alpha',
            shipClassKey: 'Scout',
            totalHolds: 50,
            fuelHolds: 15,
            organicsHolds: 10,
            equipmentHolds: 5,
            colonistHolds: 0,
            fighters: 20,
            shields: 100,
            credits: 5000,
            disabled: 0,
            towing: 0,
            inventory: [],
          },
        },
      },
      sector: {
        sectorNumber: 1,
        sectorName: 'Sol',
        ringLevel: 1,
        territoryID: null,
        navHaz: 0,
        warps: [{ sectorNumberTo: 2 }, { sectorNumberTo: 3 }],
        port: {
          portName: 'Sol Station',
          portClassification: 'BBS',
          fuelOnPort: 1000,
          organicsOnPort: 500,
          equipmentOnPort: 200,
          fuelDirection: 'B',
          organicsDirection: 'B',
          equipmentDirection: 'S',
        },
        planets: [
          {
            planetID: 10,
            planetName: 'Earth',
            planetClassKey: 'M',
            owningCorporationName: 'FedCorp',
            fighters: 500,
            citadelLevel: 3,
          },
        ],
        ships: [
          {
            shipID: 100,
            shipName: 'Explorer Alpha',
            currentPortID: 1,
            currentPlanetID: 0,
          },
          {
            shipID: 200,
            shipName: 'Merchant Beta',
            owningPlayerName: 'Trader Bob',
            owningCorporationName: null,
            disabled: false,
            currentPortID: 0,
            currentPlanetID: 0,
          },
        ],
      },
    } as any);
  });

  it('returns player turns, credits, cash, and sector number', () => {
    expect(BUILTIN_FUNCTIONS.turns()).toBe(1500);
    expect(BUILTIN_FUNCTIONS.credits()).toBe(250000);
    expect(BUILTIN_FUNCTIONS.bankCredits()).toBe(250000);
    expect(BUILTIN_FUNCTIONS.cash()).toBe(5000);
    expect(BUILTIN_FUNCTIONS.shipCash()).toBe(5000);
    expect(BUILTIN_FUNCTIONS.sectorNumber()).toBe(1);
  });

  it('returns safe sector record without hidden server data', () => {
    const sector = BUILTIN_FUNCTIONS.sector() as any;
    expect(sector).toBeDefined();
    expect(sector.number).toBe(1);
    expect(sector.name).toBe('Sol');
    expect(sector.warps).toEqual([2, 3]);
    expect(sector.port.name).toBe('Sol Station');
    expect(sector.planets).toHaveLength(1);
    expect(sector.contacts).toHaveLength(1);
    expect(sector.contacts[0].name).toBe('Merchant Beta');
  });

  it('returns safe active ship record', () => {
    const ship = BUILTIN_FUNCTIONS.ship() as any;
    expect(ship).toBeDefined();
    expect(ship.name).toBe('Explorer Alpha');
    expect(ship.fuel).toBe(15);
    expect(ship.fighters).toBe(20);
    expect(ship.cash).toBe(5000);
    expect(ship.bankCredits).toBe(250000);
  });

  it('returns specific cargo quantities', () => {
    expect(BUILTIN_FUNCTIONS.cargo('fuel')).toBe(15);
    expect(BUILTIN_FUNCTIONS.cargo('organics')).toBe(10);
    expect(BUILTIN_FUNCTIONS.cargo('equipment')).toBe(5);
    expect(BUILTIN_FUNCTIONS.cargo('colonists')).toBe(0);
  });

  it('returns total and free cargo holds', () => {
    expect(BUILTIN_FUNCTIONS.totalHolds()).toBe(50);
    expect(BUILTIN_FUNCTIONS.freeHolds()).toBe(20);
  });

  it('returns docked and landed statuses', () => {
    expect(BUILTIN_FUNCTIONS.docked()).toBe(true);
    expect(BUILTIN_FUNCTIONS.landed()).toBe(false);
  });

  it('calls server-authoritative getShortestPath API for routing', async () => {
    vi.mocked(sectorumApi.map.getShortestPath).mockResolvedValue('1_2_10');

    const path = await BUILTIN_FUNCTIONS.shortestPath(10);
    expect(sectorumApi.map.getShortestPath).toHaveBeenCalledWith(42, 1, 10, false, 'session-123');
    expect(path).toEqual([1, 2, 10]);
  });

  it('passes the active ship quantum tunneler capability to routing', async () => {
    const gameState = useGameStore.getState() as any;
    gameState.player.ships[100].inventory = [{ itemKey: 'itemQuantumTunneler', count: 1 }];
    vi.mocked(sectorumApi.map.getShortestPath).mockResolvedValue('1_10');

    await BUILTIN_FUNCTIONS.shortestPath(10);

    expect(sectorumApi.map.getShortestPath).toHaveBeenCalledWith(42, 1, 10, true, 'session-123');
  });

  it('propagates route failures instead of treating them as no route', async () => {
    vi.mocked(sectorumApi.map.getShortestPath).mockResolvedValue(ProtocolCodes.FAILURE);

    await expect(BUILTIN_FUNCTIONS.shortestPath(10)).rejects.toThrow('could not calculate a route');
  });

  it('handles session expiry and rethrows the routing error', async () => {
    const handleExpired = vi.fn();
    vi.mocked(useSessionStore.getState).mockReturnValue({
      activeGalaxyId: 42,
      sessionGuid: 'session-123',
      handleExpired,
      handleUnauthorized: vi.fn(),
    } as any);
    const error = new SectorumApiError('expired', ProtocolCodes.SESSION_EXPIRED);
    vi.mocked(sectorumApi.map.getShortestPath).mockRejectedValue(error);

    await expect(BUILTIN_FUNCTIONS.shortestPath(10)).rejects.toBe(error);
    expect(handleExpired).toHaveBeenCalledOnce();
  });
});
