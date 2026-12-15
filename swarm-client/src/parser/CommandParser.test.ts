import { describe, it, expect, beforeEach, vi } from 'vitest';
import { CommandParser } from './CommandParser';
import { sectorumApi } from '../api/client';
import { useMacroStore } from '../state/useMacroStore';
import { useGameStore } from '../state/useGameStore';
import { MacroExecutor } from '../automation/MacroExecutor';

vi.mock('../api/client', () => ({
  SectorumApiError: class SectorumApiError extends Error {
    code?: string;
    constructor(message: string, code?: string) {
      super(message);
      this.code = code;
    }
  },
  sectorumApi: {
    movement: {
      moveShip: vi.fn(),
    },
    port: {
      dockShip: vi.fn(),
      disembarkShip: vi.fn(),
      getPortTradeQuote: vi.fn(),
      makeBuyFromPortOffer: vi.fn(),
      makeSellToPortOffer: vi.fn(),
    },
    combat: {
      attackShip: vi.fn(),
      raidShip: vi.fn(),
    },
  },
}));

const mockReloadPlayer = vi.fn();
const mockReloadSector = vi.fn();

vi.mock('../state/useGameStore', () => ({
  useGameStore: {
    getState: vi.fn(() => ({
      player: {
        currentShipID: 100,
        playerName: 'Test',
        currentSectorNumber: 1,
        ships: {
          100: {
            shipID: 100,
            fighters: 10,
            totalHolds: 50,
            fuelHolds: 0,
            organicsHolds: 0,
            equipmentHolds: 0,
            colonistHolds: 0,
            currentPortID: 999,
            currentPlanetID: 0,
          },
        },
      },
      sector: { port: { portID: 999 }, warps: [{ sectorNumberTo: 55 }] },
      reloadPlayer: mockReloadPlayer,
      reloadSector: mockReloadSector,
    })),
  },
}));

vi.mock('../state/useSessionStore', () => ({
  useSessionStore: {
    getState: vi.fn(() => ({
      status: 'authenticated-in-galaxy',
      activeGalaxyId: 42,
      sessionGuid: 'fake-guid',
    })),
    subscribe: vi.fn(() => () => {}),
  },
}));

describe('CommandParser', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    localStorage.clear();
    useMacroStore.getState().reset();
    MacroExecutor.stop();
    vi.mocked(useGameStore.getState).mockReturnValue({
      player: {
        currentShipID: 100,
        playerName: 'Test',
        currentSectorNumber: 1,
        ships: {
          100: {
            shipID: 100,
            fighters: 10,
            totalHolds: 50,
            fuelHolds: 0,
            organicsHolds: 0,
            equipmentHolds: 0,
            colonistHolds: 0,
            currentPortID: 999,
            currentPlanetID: 0,
          },
        },
      },
      sector: { port: { portID: 999 }, warps: [{ sectorNumberTo: 55 }] },
      reloadPlayer: mockReloadPlayer,
      reloadSector: mockReloadSector,
    } as any);
    vi.mocked(sectorumApi.movement.moveShip).mockResolvedValue('NOENTRYREPORT');
    vi.mocked(sectorumApi.port.dockShip).mockResolvedValue('DOCKSUCCESSFUL|20|40|80');
    vi.mocked(sectorumApi.port.disembarkShip).mockResolvedValue('DISEMBARKSUCCESSFUL');
    vi.mocked(sectorumApi.combat.attackShip).mockResolvedValue('COMBATREPORT|VICTORY');
    vi.mocked(sectorumApi.port.getPortTradeQuote).mockResolvedValue(
      'FULL_QUOTE|50|50|1000|20|BUY|2026-09-06|v1'
    );
    vi.mocked(sectorumApi.port.makeBuyFromPortOffer).mockResolvedValue('BUYSUCCESSFUL');
    vi.mocked(sectorumApi.port.makeSellToPortOffer).mockResolvedValue('SELLSUCCESSFUL');
  });

  it('handles empty command', async () => {
    const res = await CommandParser.execute('   ');
    expect(res).toBe('');
  });

  it('executes status', async () => {
    const res = await CommandParser.execute('status');
    expect(res).toContain('STATUS: Commander');
    expect(mockReloadPlayer).toHaveBeenCalled();
    expect(mockReloadSector).toHaveBeenCalled();
  });

  it('executes warp', async () => {
    const res = await CommandParser.execute('warp 55');
    expect(res).toContain('WARP: Arrived in sector 55');
    expect(sectorumApi.movement.moveShip).toHaveBeenCalledWith(
      42,
      100,
      55,
      false,
      false,
      'NONE',
      'NONE',
      false,
      'fake-guid'
    );
  });

  it('reports a rejected warp instead of claiming arrival', async () => {
    vi.mocked(sectorumApi.movement.moveShip).mockResolvedValue('NOTENOUGHFUEL');

    const res = await CommandParser.execute('warp 55');
    expect(res).toContain('WARP failed: Not enough fuel remains.');
    expect(mockReloadPlayer).not.toHaveBeenCalled();
  });

  it('handles warp missing arguments', async () => {
    const res = await CommandParser.execute('warp');
    expect(res).toContain('ERROR: Usage: warp <sectorId>');
  });

  it('handles invalid warp destination', async () => {
    const res = await CommandParser.execute('warp abc');
    expect(res).toContain('ERROR: Invalid sector number.');
  });

  it('rejects non-adjacent warp before calling the server', async () => {
    const res = await CommandParser.execute('warp 1');
    expect(res).toBe('ERROR: Sector 1 is not adjacent. Available warps: 55.');
    expect(sectorumApi.movement.moveShip).not.toHaveBeenCalled();
  });

  it('rejects non-adjacent warp when no warps are available', async () => {
    vi.mocked(useGameStore.getState).mockReturnValue({
      player: {
        currentShipID: 100,
        playerName: 'Test',
        currentSectorNumber: 1,
        ships: {
          100: {
            shipID: 100,
            fighters: 10,
            totalHolds: 50,
            fuelHolds: 0,
            organicsHolds: 0,
            equipmentHolds: 0,
            colonistHolds: 0,
          },
        },
      },
      sector: { port: { portID: 999 }, warps: [] },
      reloadPlayer: mockReloadPlayer,
      reloadSector: mockReloadSector,
    } as any);

    const res = await CommandParser.execute('warp 55');
    expect(res).toBe('ERROR: Sector 55 is not adjacent. Available warps: None.');
    expect(sectorumApi.movement.moveShip).not.toHaveBeenCalled();
  });

  it('executes dock', async () => {
    const res = await CommandParser.execute('dock');
    expect(res).toContain('DOCK: Docked ship.');
    expect(sectorumApi.port.dockShip).toHaveBeenCalledWith(42, 100, 1, 999, 'fake-guid');
  });

  it('executes undock', async () => {
    const res = await CommandParser.execute('undock');
    expect(res).toContain('UNDOCK: Disembarked from port.');
    expect(sectorumApi.port.disembarkShip).toHaveBeenCalledWith(42, 100, 1, 999, 'fake-guid');
  });

  it('rejects undock when not docked before calling the server', async () => {
    vi.mocked(useGameStore.getState).mockReturnValue({
      player: {
        currentShipID: 100,
        playerName: 'Test',
        currentSectorNumber: 1,
        ships: {
          100: {
            shipID: 100,
            fighters: 10,
            totalHolds: 50,
            fuelHolds: 0,
            organicsHolds: 0,
            equipmentHolds: 0,
            colonistHolds: 0,
            currentPortID: 0,
            currentPlanetID: 0,
          },
        },
      },
      sector: { port: { portID: 999 }, warps: [{ sectorNumberTo: 55 }] },
      reloadPlayer: mockReloadPlayer,
      reloadSector: mockReloadSector,
    } as any);

    const res = await CommandParser.execute('undock');
    expect(res).toBe('ERROR: Not currently docked at a port.');
    expect(sectorumApi.port.disembarkShip).not.toHaveBeenCalled();
  });

  it('rejects undock when landed on a planet before calling the server', async () => {
    vi.mocked(useGameStore.getState).mockReturnValue({
      player: {
        currentShipID: 100,
        playerName: 'Test',
        currentSectorNumber: 1,
        ships: {
          100: {
            shipID: 100,
            fighters: 10,
            totalHolds: 50,
            fuelHolds: 0,
            organicsHolds: 0,
            equipmentHolds: 0,
            colonistHolds: 0,
            currentPortID: 0,
            currentPlanetID: 42,
          },
        },
      },
      sector: { port: { portID: 999 }, warps: [{ sectorNumberTo: 55 }] },
      reloadPlayer: mockReloadPlayer,
      reloadSector: mockReloadSector,
    } as any);

    const res = await CommandParser.execute('undock');
    expect(res).toBe('ERROR: Ship is landed on a planet. Use launch first.');
    expect(sectorumApi.port.disembarkShip).not.toHaveBeenCalled();
  });

  describe('Port Commodity Trading (buy / sell)', () => {
    it('executes buy fuel max', async () => {
      const res = await CommandParser.execute('buy fuel max');
      expect(res).toContain('BUY: Purchased 50 Fuel Ore for 1,000 credits.');
      expect(sectorumApi.port.getPortTradeQuote).toHaveBeenCalled();
      expect(sectorumApi.port.makeBuyFromPortOffer).toHaveBeenCalled();
      expect(mockReloadPlayer).toHaveBeenCalled();
      expect(mockReloadSector).toHaveBeenCalled();
    });

    it('executes sell organics 10', async () => {
      // Mock player with organics
      const playerWithCargo = {
        currentShipID: 100,
        playerName: 'Test',
        currentSectorNumber: 1,
        ships: { 100: { shipID: 100, totalHolds: 50, fuelHolds: 0, organicsHolds: 20, equipmentHolds: 0, colonistHolds: 0 } },
      };
      (useGameStore.getState as any).mockReturnValue({
        player: playerWithCargo,
        sector: { port: { portID: 999 } },
        reloadPlayer: mockReloadPlayer,
        reloadSector: mockReloadSector,
      });

      vi.mocked(sectorumApi.port.getPortTradeQuote).mockResolvedValue(
        'FULL_QUOTE|10|10|500|50|SELL|2026-09-06|v1'
      );

      const res = await CommandParser.execute('sell organics 10');
      expect(res).toContain('SELL: Sold 10 Organics for 500 credits.');
      expect(sectorumApi.port.makeSellToPortOffer).toHaveBeenCalled();
    });

    it('rejects buy with invalid arguments', async () => {
      const res1 = await CommandParser.execute('buy');
      expect(res1).toContain('ERROR: Usage: buy <fuel|organics|equipment> <quantity|max>');

      const res2 = await CommandParser.execute('buy lasers 10');
      expect(res2).toContain('ERROR: Invalid commodity "lasers"');

      const res3 = await CommandParser.execute('buy fuel abc');
      expect(res3).toContain('ERROR: Invalid quantity "abc"');
    });

    it('allows buy and sell from MACRO source', async () => {
      const resBuy = await CommandParser.execute('buy fuel max', { source: 'MACRO', client: 'SWARM' });
      expect(resBuy).toContain('BUY: Purchased 50 Fuel Ore for 1,000 credits.');
    });
  });

  describe('Macro Management Commands', () => {
    it('executes macro list', async () => {
      const res = await CommandParser.execute('macro list');
      expect(res).toContain('SCOUT');
      expect(res).toContain('REFRESH');
      expect(res).toContain('DEPART');
    });

    it('executes macro show', async () => {
      const res = await CommandParser.execute('macro show scout');
      expect(res).toContain('SCOUT');
      expect(res).toContain('1. scan');
      expect(res).toContain('2. sector');
    });

    it('executes macro create and delete', async () => {
      const createRes = await CommandParser.execute('macro create test_patrol status; sector');
      expect(createRes).toContain('Macro "TEST_PATROL" created with 2 commands.');

      const deleteRes = await CommandParser.execute('macro delete test_patrol');
      expect(deleteRes).toContain('Macro "test_patrol" deleted.');
    });

    it('handles stop when no macro is running', async () => {
      const res = await CommandParser.execute('stop');
      expect(res).toBe('No automation is currently running.');
    });
  });

  describe('Execution Source and Restricted Commands', () => {
    it('allows attack command when executed manually', async () => {
      const res = await CommandParser.execute('attack 200', { source: 'MANUAL', client: 'SWARM' });
      expect(res).toContain('ATTACK: Combat initiated against ship 200.');
      expect(sectorumApi.combat.attackShip).toHaveBeenCalled();
    });

    it('blocks attack command when executed from MACRO', async () => {
      const res = await CommandParser.execute('attack 200', { source: 'MACRO', client: 'SWARM' });
      expect(res).toContain('MACRO HALTED');
      expect(res).toContain('Command "attack" cannot be executed from a macro.');
      expect(sectorumApi.combat.attackShip).not.toHaveBeenCalled();
    });

    it('blocks raid command when executed from MACRO', async () => {
      const res = await CommandParser.execute('raid 200', { source: 'MACRO', client: 'SWARM' });
      expect(res).toContain('MACRO HALTED');
      expect(res).toContain('Command "raid" cannot be executed from a macro.');
    });

    it('blocks alias and console management commands from MACRO', async () => {
      const resAlias = await CommandParser.execute('alias w warp', { source: 'MACRO', client: 'SWARM' });
      expect(resAlias).toContain('MACRO HALTED');
      expect(resAlias).toContain('Command "alias" cannot be executed from a macro.');

      const resHelp = await CommandParser.execute('help', { source: 'MACRO', client: 'SWARM' });
      expect(resHelp).toContain('MACRO HALTED');
      expect(resHelp).toContain('Command "help" cannot be executed from a macro.');

      const resHistory = await CommandParser.execute('history', { source: 'MACRO', client: 'SWARM' });
      expect(resHistory).toContain('MACRO HALTED');
      expect(resHistory).toContain('Command "history" cannot be executed from a macro.');
    });

    it('blocks nested macro or run commands when executed from MACRO', async () => {
      const resRun = await CommandParser.execute('run scout', { source: 'MACRO', client: 'SWARM' });
      expect(resRun).toContain('MACRO HALTED');
      expect(resRun).toContain('Command "run" cannot be executed from a macro.');

      const resMacro = await CommandParser.execute('macro list', { source: 'MACRO', client: 'SWARM' });
      expect(resMacro).toContain('MACRO HALTED');
      expect(resMacro).toContain('Command "macro" cannot be executed from a macro.');
    });
  });

  describe('Concurrent Execution Policy', () => {
    it('allows manual read-only commands while a macro is running', async () => {
      // Simulate macro running
      vi.spyOn(MacroExecutor, 'isRunning').mockReturnValue(true);

      const resStatus = await CommandParser.execute('status', { source: 'MANUAL', client: 'SWARM' });
      expect(resStatus).toContain('STATUS: Commander');

      const resSector = await CommandParser.execute('sector', { source: 'MANUAL', client: 'SWARM' });
      expect(resSector).toContain('SECTOR:');
    });

    it('blocks manual mutation commands while a macro is running', async () => {
      vi.spyOn(MacroExecutor, 'isRunning').mockReturnValue(true);

      const resWarp = await CommandParser.execute('warp 55', { source: 'MANUAL', client: 'SWARM' });
      expect(resWarp).toBe('A macro is currently running. Stop the macro before issuing another gameplay action.');
      expect(sectorumApi.movement.moveShip).not.toHaveBeenCalled();

      const resDock = await CommandParser.execute('dock', { source: 'MANUAL', client: 'SWARM' });
      expect(resDock).toBe('A macro is currently running. Stop the macro before issuing another gameplay action.');

      const resBuy = await CommandParser.execute('buy fuel max', { source: 'MANUAL', client: 'SWARM' });
      expect(resBuy).toBe('A macro is currently running. Stop the macro before issuing another gameplay action.');

      const resAttack = await CommandParser.execute('attack 200', { source: 'MANUAL', client: 'SWARM' });
      expect(resAttack).toBe('A macro is currently running. Stop the macro before issuing another gameplay action.');
    });

    it('blocks running another macro while one is already running', async () => {
      vi.spyOn(MacroExecutor, 'isRunning').mockReturnValue(true);

      const res = await CommandParser.execute('run refresh', { source: 'MANUAL', client: 'SWARM' });
      expect(res).toBe('A macro is already running. Please stop it before starting another.');
    });

    it('allows manual stop command to stop a running macro', async () => {
      vi.spyOn(MacroExecutor, 'isRunning').mockReturnValue(true);
      const stopSpy = vi.spyOn(MacroExecutor, 'stop');

      const res = await CommandParser.execute('stop', { source: 'MANUAL', client: 'SWARM' });
      expect(res).toBe('[SWARM MACRO] Macro stopped by user.');
      expect(stopSpy).toHaveBeenCalled();
    });
  });

  describe('Layout Control Commands', () => {
    it('executes layout status and export commands', async () => {
      const resStatus = await CommandParser.execute('layout', { source: 'MANUAL', client: 'SWARM' });
      expect(resStatus).toContain('WINDOW LAYOUT STATUS:');
      expect(resStatus).toContain('console:');

      const resExport = await CommandParser.execute('layout export', { source: 'MANUAL', client: 'SWARM' });
      expect(resExport).toContain('LAYOUT EXPORT:');
      expect(resExport).toContain('"sector"');

      const resPreset = await CommandParser.execute('layout preset wide', { source: 'MANUAL', client: 'SWARM' });
      expect(resPreset).toBe('[SWARM LAYOUT] Applied WIDE layout preset.');

      const resReset = await CommandParser.execute('layout reset', { source: 'MANUAL', client: 'SWARM' });
      expect(resReset).toBe('[SWARM LAYOUT] Window layout reset to default 3x2 grid.');
    });

    it('rejects layout commands from automation sources', async () => {
      const resScript = await CommandParser.execute('layout reset', { source: 'SCRIPT', client: 'SWARM' });
      expect(resScript).toContain('SCRIPT HALTED');

      const resMacro = await CommandParser.execute('layout reset', { source: 'MACRO', client: 'SWARM' });
      expect(resMacro).toContain('MACRO HALTED');

      const resEvent = await CommandParser.execute('layout reset', { source: 'EVENT', client: 'SWARM' });
      expect(resEvent).toContain('EVENT HALTED');
    });
  });
});
