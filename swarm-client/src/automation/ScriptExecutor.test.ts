import { describe, it, expect, beforeEach, vi } from 'vitest';
import { ScriptExecutor } from './ScriptExecutor';
import { MacroExecutor } from './MacroExecutor';
import { useScriptStore } from '../state/useScriptStore';
import { useSessionStore } from '../state/useSessionStore';
import { useAutomationStore } from '../state/useAutomationStore';

vi.mock('../state/useSessionStore', () => ({
  useSessionStore: {
    getState: vi.fn(() => ({
      status: 'authenticated-in-galaxy',
      activeGalaxyId: 42,
      sessionGuid: 'fake-session',
    })),
    subscribe: vi.fn(() => () => {}),
  },
}));

describe('ScriptExecutor', () => {
  beforeEach(() => {
    localStorage.clear();
    useScriptStore.getState().reset();
    useAutomationStore.getState().clearAutomation();
    ScriptExecutor.stop();
    MacroExecutor.stop();
  });

  it('executes a valid script and streams transcript output', async () => {
    const mockRunner = vi.fn().mockResolvedValue('SUCCESS');
    const result = await ScriptExecutor.executeScript('SECTOR_REPORT', mockRunner);

    expect(result.success).toBe(true);
    expect(result.transcript).toContain('[SWARM SCRIPT] SECTOR_REPORT');
    expect(result.transcript).toContain('[SWARM SCRIPT] COMPLETE');
  });

  it('blocks concurrent script execution if another automation is already running', async () => {
    useAutomationStore.getState().setAutomationState({
      activeType: 'MACRO',
      activeName: 'SCOUT',
    });

    const mockRunner = vi.fn().mockResolvedValue('SUCCESS');
    const result = await ScriptExecutor.executeScript('AUTO_REFUEL', mockRunner);

    expect(result.success).toBe(false);
    expect(result.error).toContain('already running');
  });

  it('cancels script gracefully when stop() is invoked', async () => {
    const mockRunner = vi.fn().mockImplementation(async () => {
      ScriptExecutor.stop('User stopped script.');
      return 'OK';
    });

    const result = await ScriptExecutor.executeScript('AUTO_REFUEL', mockRunner);
    expect(result.success).toBe(false);
    expect(result.transcript).toContain('STOPPED');
  });

  it('rejects execution when not in an active galaxy session', async () => {
    vi.mocked(useSessionStore.getState).mockReturnValue({
      status: 'authenticated-no-galaxy',
      activeGalaxyId: null,
      sessionGuid: 'fake-session',
    } as any);

    const mockRunner = vi.fn().mockResolvedValue('SUCCESS');
    const result = await ScriptExecutor.executeScript('AUTO_REFUEL', mockRunner);

    expect(result.success).toBe(false);
    expect(result.error).toContain('Not in an active galaxy session');
  });
});
