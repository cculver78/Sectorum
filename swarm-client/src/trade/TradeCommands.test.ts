import { describe, it, expect, beforeEach, vi } from 'vitest';
import { CommandParser } from '../parser/CommandParser';
import { useKnownUniverseStore } from '../state/useKnownUniverseStore';
import { useGameStore } from '../state/useGameStore';
import { useSessionStore } from '../state/useSessionStore';
import { useAutomationStore } from '../state/useAutomationStore';
import { EconomicJobRunner } from './EconomicJobRunner';
import { sectorumApi } from '../api/client';
import { ScriptValidator } from '../scripting/ScriptValidator';
import { Parser } from '../scripting/Parser';

describe('Trade Commands & Safety Integration', () => {
  beforeEach(() => {
    vi.restoreAllMocks();
    useKnownUniverseStore.getState().reset();
    useAutomationStore.getState().clearAutomation();
    EconomicJobRunner.reset();
    useSessionStore.setState({
      activeGalaxyId: 1,
      sessionGuid: 'test-session-guid',
    });

    useGameStore.setState({
      sector: {
        sectorNumber: 10,
        galaxyId: 1,
        warps: [20],
        port: {
          portID: 10,
          portName: 'Alpha Base',
          portClassification: 'SBB',
          fuelPrice: 25,
          fuelOnPort: 1200,
          fuelMaxHolds: 2000,
          organicsPrice: 40,
          organicsOnPort: 800,
          organicsMaxHolds: 1000,
          equipmentPrice: 90,
          equipmentOnPort: 300,
          equipmentMaxHolds: 500,
          robbableCredits: 25000,
        },
        ships: [],
        planets: [],
        sectorItems: [],
      } as any,
      player: {
        currentShipID: 'ship-1',
        currentSectorNumber: 10,
        turnsLeft: 100,
        ships: {
          'ship-1': {
            shipID: 'ship-1',
            shipName: 'Merchant One',
            totalHolds: 50,
            credits: 75000,
          },
        },
      } as any,
    });

    const store = useKnownUniverseStore.getState();
    store.visitedSectors.set(10, {
      sectorNumber: 10,
      portType: 1,
      portClassification: 'SBB',
      dangerInSector: false,
      warps: [20],
    } as any);
    store.visitedSectors.set(20, {
      sectorNumber: 20,
      portType: 1,
      portClassification: 'BSS',
      dangerInSector: false,
      warps: [10],
    } as any);
  });

  it('port report fetches fresh port data at 0 turns and caches it in store', async () => {
    const getSectorSpy = vi.spyOn(sectorumApi, 'getSector').mockResolvedValueOnce({
      sectorNumber: 20,
      galaxyId: 1,
      warps: [10],
      portType: 1,
      port: {
        portID: 20,
        portName: 'Beta Outpost',
        portClassification: 'BSS',
        fuelPrice: 50,
        fuelOnPort: 500,
        fuelMaxHolds: 1000,
        organicsPrice: 15,
        organicsOnPort: 1200,
        organicsMaxHolds: 2000,
        equipmentPrice: 45,
        equipmentOnPort: 900,
        equipmentMaxHolds: 1500,
        robbableCredits: 10000,
      } as any,
      ships: [],
      planets: [],
      sectorItems: [],
    } as any);

    const output = await CommandParser.execute('port report 20');
    expect(output).toContain('PORT REPORT: Sector 20 - Beta Outpost');
    expect(output).toContain('Fuel: 500 / 1000 units @ 50 cr');
    expect(output).toContain('0 turns');

    // Verify it was stored in useKnownUniverseStore
    const cached = useKnownUniverseStore.getState().getPortReport(20);
    expect(cached).toBeDefined();
    expect(cached?.port.portName).toBe('Beta Outpost');
    expect(getSectorSpy).toHaveBeenCalledWith(1, 20, 'test-session-guid');
  });

  it('rejects port reports for sectors outside the visited universe', async () => {
    const getSectorSpy = vi.spyOn(sectorumApi, 'getSector');
    const output = await CommandParser.execute('port report 999');

    expect(output).toContain('unknown or has not been visited');
    expect(getSectorSpy).not.toHaveBeenCalled();
  });

  it('find ports lists known ports matching commodity criteria', async () => {
    const output = await CommandParser.execute('find ports fuel');
    expect(output).toContain('KNOWN PORTS');
    expect(output).toContain('Sector   10');
  });

  it('find routes discovers candidate or estimated routes', async () => {
    const output = await CommandParser.execute('find routes within 5');
    expect(output).toContain('DISCOVERED TRADE ROUTES');
    expect(output).toMatch(/Sector 10 <-> 20/);
  });

  it('find best returns best trade from current sector', async () => {
    const output = await CommandParser.execute('find best');
    expect(output).toContain('BEST TRADE ROUTE FROM CURRENT SECTOR');
    expect(output).toMatch(/Sector 10 <-> 20/);
  });

  it('trade route launches an automated job and stops with trade stop or universal stop', async () => {
    // Hold the first live refresh open so the cancellation path is tested
    // independently of a server response.
    vi.spyOn(sectorumApi, 'getSector').mockImplementation(() => new Promise((resolve) => setTimeout(() => resolve({
      success: true,
      sector: 10,
      galaxyId: 1,
      port: { portClass: 1, name: 'A', resources: { fuel: { units: 10, price: 10 }, organics: { units: 10, price: 10 }, equipment: { units: 10, price: 10 } } },
      ships: [],
      players: [],
      planets: [],
      paths: [],
    } as any), 5)));
    const startOutput = await CommandParser.execute('trade route 10 20 repeat 5 step-delay 5000');
    expect(startOutput).toContain('TRADE JOB #');
    expect(startOutput).toContain('Sector 10 <-> 20');
    expect(EconomicJobRunner.isRunning()).toBe(true);

    // When job is running, mutating commands like warp are blocked
    const warpAttempt = await CommandParser.execute('warp 20');
    expect(warpAttempt).toContain('trade job is currently running. Stop the trade job before issuing another gameplay action');

    // But read-only commands like sector, inventory, jobs are allowed!
    const jobsOutput = await CommandParser.execute('jobs');
    expect(jobsOutput).toContain('ACTIVE TRADE JOB:');
    expect(jobsOutput).toContain('Sector 10 <-> 20');

    // Universal stop cancels the job
    const stopOutput = await CommandParser.execute('stop');
    expect(stopOutput).toContain('[SWARM TRADE] Trade job stopped by user.');
    await new Promise((r) => setTimeout(r, 20));
    expect(EconomicJobRunner.isRunning()).toBe(false);
  });

  it('trade stop cancels an active trade job', async () => {
    await CommandParser.execute('trade route 10 20 repeat 5 step-delay 5000');
    expect(EconomicJobRunner.isRunning()).toBe(true);

    const stopOutput = await CommandParser.execute('trade stop');
    expect(stopOutput).toContain('[SWARM TRADE] Trade job stopped by user.');
    await new Promise((r) => setTimeout(r, 10));
    expect(EconomicJobRunner.isRunning()).toBe(false);
  });

  it('job stop cancels an active trade job', async () => {
    await CommandParser.execute('trade route 10 20 repeat 5 step-delay 5000');
    expect(EconomicJobRunner.isRunning()).toBe(true);

    const stopOutput = await CommandParser.execute('job stop');
    expect(stopOutput).toContain('[SWARM TRADE] Trade job stopped by user.');
    await new Promise((r) => setTimeout(r, 10));
    expect(EconomicJobRunner.isRunning()).toBe(false);
  });

  it('strictly prohibits trade execution from NOTIFICATION_ONLY event handlers', () => {
    const hostileEventScript = `
on hostileDetected {
  trade route 10 20
}
`;
    const program = Parser.parseSource(hostileEventScript);
    const validator = new ScriptValidator();
    const result = validator.validate(program);

    const pvpViolations = result.issues.filter((i) => i.code === 'NOTIFICATION_ONLY_MUTATION_REJECTED');
    expect(pvpViolations.length).toBeGreaterThan(0);
    expect(pvpViolations[0].message).toContain('is notification only');
  });

  it('strictly prohibits direct combat commands (attack/raid) via AST validation', () => {
    const attackScript = `
function hunt() {
  attack 15
}
`;
    const program = Parser.parseSource(attackScript);
    const validator = new ScriptValidator();
    const result = validator.validate(program);

    const pvpIssues = result.issues.filter((i) => i.code === 'PVP_COMMAND_PROHIBITED');
    expect(pvpIssues.length).toBe(1);
    expect(pvpIssues[0].message).toContain('ATTACK is not permitted in scripts');
  });
});
