import { describe, it, expect, beforeEach, vi, afterEach } from 'vitest';
import { MacroExecutor } from './MacroExecutor';
import { useMacroStore } from '../state/useMacroStore';
import { useSessionStore } from '../state/useSessionStore';
import { ExecutionContext } from '../parser/commandTypes';

// Mock session store
vi.mock('../state/useSessionStore', () => {
  let state = {
    status: 'authenticated-in-galaxy',
    activeGalaxyId: 42,
    sessionGuid: 'valid-guid',
  };
  const listeners = new Set<(s: typeof state) => void>();

  return {
    useSessionStore: {
      getState: vi.fn(() => state),
      setState: vi.fn((newState: Partial<typeof state>) => {
        state = { ...state, ...newState };
        listeners.forEach((l) => l(state));
      }),
      subscribe: vi.fn((fn: (s: typeof state) => void) => {
        listeners.add(fn);
        return () => listeners.delete(fn);
      }),
    },
  };
});

describe('MacroExecutor', () => {
  beforeEach(() => {
    vi.useFakeTimers();
    localStorage.clear();
    useMacroStore.getState().reset();
    useMacroStore.getState().updateSettings({ commandDelayMs: 500 });
    vi.mocked(useSessionStore.getState).mockReturnValue({
      status: 'authenticated-in-galaxy',
      activeGalaxyId: 42,
      sessionGuid: 'valid-guid',
    } as any);
  });

  afterEach(() => {
    vi.useRealTimers();
    MacroExecutor.stop();
  });

  it('executes commands sequentially and waits for completion', async () => {
    const executed: string[] = [];
    const contexts: ExecutionContext[] = [];

    const mockExecutor = vi.fn(async (cmd: string, ctx: ExecutionContext) => {
      executed.push(cmd);
      contexts.push(ctx);
      return `Executed ${cmd}`;
    });

    const execPromise = MacroExecutor.executeMacro(
      {
        id: 'test-1',
        name: 'TEST_SEQ',
        commands: ['scan', 'sector', 'ships'],
        createdAt: '',
        updatedAt: '',
      },
      mockExecutor
    );

    // Initial step
    await vi.advanceTimersByTimeAsync(0);
    expect(executed).toEqual(['scan']);

    // Delay between command 1 and 2
    await vi.advanceTimersByTimeAsync(500);
    expect(executed).toEqual(['scan', 'sector']);

    // Delay between command 2 and 3
    await vi.advanceTimersByTimeAsync(500);
    expect(executed).toEqual(['scan', 'sector', 'ships']);

    const res = await execPromise;
    expect(res.success).toBe(true);
    expect(res.transcript).toContain('[SWARM MACRO] TEST_SEQ COMPLETE');

    // Verify ExecutionSource = 'MACRO'
    expect(contexts.every((c) => c.source === 'MACRO')).toBe(true);
  });

  it('second command waits for first to complete even if first takes long', async () => {
    const callOrder: string[] = [];

    useMacroStore.getState().createMacro({
      name: 'SLOW_TEST',
      commands: ['status', 'sector'], // Use registered commands so validation passes
    });

    const macro = useMacroStore.getState().getMacroByName('SLOW_TEST')!;

    // Override the executor to simulate first command duration
    let firstFinished = false;
    const asyncExecutor = vi.fn(async (cmd: string) => {
      if (cmd === 'status') {
        callOrder.push('status start');
        await new Promise((r) => setTimeout(r, 300));
        firstFinished = true;
        callOrder.push('status end');
        return 'STATUS: Commander';
      }
      expect(firstFinished).toBe(true);
      callOrder.push('sector start');
      return 'SECTOR: 1';
    });

    const promise = MacroExecutor.executeMacro(macro, asyncExecutor);

    await vi.advanceTimersByTimeAsync(100);
    expect(callOrder).toEqual(['status start']);

    await vi.advanceTimersByTimeAsync(200); // 300ms total -> status finishes
    expect(callOrder).toEqual(['status start', 'status end']);

    // advance delay (500ms)
    await vi.advanceTimersByTimeAsync(500);
    expect(callOrder).toEqual(['status start', 'status end', 'sector start']);

    const res = await promise;
    expect(res.success).toBe(true);
  });

  it('stops execution immediately on command failure (stop on error)', async () => {
    const executed: string[] = [];

    const mockExecutor = vi.fn(async (cmd: string) => {
      executed.push(cmd);
      if (cmd === 'sector') {
        return 'ERROR: Sector data not available.';
      }
      return `SUCCESS: ${cmd}`;
    });

    const promise = MacroExecutor.executeMacro(
      {
        id: 'test-fail',
        name: 'FAIL_TEST',
        commands: ['status', 'sector', 'ships'],
        createdAt: '',
        updatedAt: '',
      },
      mockExecutor
    );

    await vi.advanceTimersByTimeAsync(0); // status
    await vi.advanceTimersByTimeAsync(500); // sector fails
    await vi.advanceTimersByTimeAsync(1000); // would be ships if not halted

    const res = await promise;
    expect(res.success).toBe(false);
    expect(executed).toEqual(['status', 'sector']);
    expect(res.transcript).toContain('MACRO HALTED.');
  });

  it('allows user cancellation and halts remaining steps', async () => {
    const executed: string[] = [];

    const mockExecutor = vi.fn(async (cmd: string) => {
      executed.push(cmd);
      return `Executed ${cmd}`;
    });

    const promise = MacroExecutor.executeMacro(
      {
        id: 'test-cancel',
        name: 'CANCEL_TEST',
        commands: ['scan', 'sector', 'ships'],
        createdAt: '',
        updatedAt: '',
      },
      mockExecutor
    );

    await vi.advanceTimersByTimeAsync(0); // scan runs
    expect(executed).toEqual(['scan']);

    // Cancel during delay
    MacroExecutor.stop('User stopped');
    await vi.advanceTimersByTimeAsync(500);

    const res = await promise;
    expect(res.success).toBe(false);
    expect(executed).toEqual(['scan']);
    expect(res.transcript).toContain('[SWARM MACRO] CANCEL_TEST STOPPED');
  });

  it('cancels macro when logout or leaving galaxy occurs', async () => {
    const executed: string[] = [];

    const mockExecutor = vi.fn(async (cmd: string) => {
      executed.push(cmd);
      return `Executed ${cmd}`;
    });

    const promise = MacroExecutor.executeMacro(
      {
        id: 'test-logout',
        name: 'LOGOUT_TEST',
        commands: ['scan', 'sector', 'ships'],
        createdAt: '',
        updatedAt: '',
      },
      mockExecutor
    );

    await vi.advanceTimersByTimeAsync(0);
    expect(executed).toEqual(['scan']);

    // Trigger logout / galaxy exit
    (useSessionStore as any).setState({ status: 'anonymous', activeGalaxyId: null });

    await vi.advanceTimersByTimeAsync(500);

    const res = await promise;
    expect(res.success).toBe(false);
    expect(executed).toEqual(['scan']);
  });

  it('cancels macro when session expires', async () => {
    const executed: string[] = [];

    const mockExecutor = vi.fn(async (cmd: string) => {
      executed.push(cmd);
      return `Executed ${cmd}`;
    });

    const promise = MacroExecutor.executeMacro(
      {
        id: 'test-expire',
        name: 'EXPIRE_TEST',
        commands: ['scan', 'sector', 'ships'],
        createdAt: '',
        updatedAt: '',
      },
      mockExecutor
    );

    await vi.advanceTimersByTimeAsync(0);
    expect(executed).toEqual(['scan']);

    // Session expired
    (useSessionStore as any).setState({ status: 'anonymous', sessionGuid: '' });

    await vi.advanceTimersByTimeAsync(500);

    const res = await promise;
    expect(res.success).toBe(false);
    expect(executed).toEqual(['scan']);
  });

  it('rejects starting a second macro while one is currently running', async () => {
    const mockExecutor = vi.fn(async () => 'OK');

    const promise1 = MacroExecutor.executeMacro(
      {
        id: 'test-lock-1',
        name: 'MACRO_1',
        commands: ['scan', 'sector'],
        createdAt: '',
        updatedAt: '',
      },
      mockExecutor
    );

    // Attempt to run second macro immediately
    const res2 = await MacroExecutor.executeMacro(
      {
        id: 'test-lock-2',
        name: 'MACRO_2',
        commands: ['ships'],
        createdAt: '',
        updatedAt: '',
      },
      mockExecutor
    );

    expect(res2.success).toBe(false);
    expect(res2.error).toContain('A macro is already running');

    // Complete first macro
    await vi.advanceTimersByTimeAsync(500);
    await promise1;
  });

  it('executes the default REFUEL macro sequentially', async () => {
    const executed: string[] = [];
    const mockExecutor = vi.fn(async (cmd: string) => {
      executed.push(cmd);
      if (cmd === 'dock') return 'DOCK: Docked ship.';
      if (cmd === 'buy fuel max') return 'BUY: Purchased 50 Fuel Ore for 1,000 credits.';
      if (cmd === 'undock') return 'UNDOCK: Disembarked from port.';
      return 'OK';
    });

    const refuelMacro = useMacroStore.getState().getMacroByName('REFUEL');
    expect(refuelMacro).toBeDefined();

    const promise = MacroExecutor.executeMacro(refuelMacro!, mockExecutor);

    await vi.advanceTimersByTimeAsync(0); // dock
    expect(executed).toEqual(['dock']);

    await vi.advanceTimersByTimeAsync(500); // buy fuel max
    expect(executed).toEqual(['dock', 'buy fuel max']);

    await vi.advanceTimersByTimeAsync(500); // undock
    expect(executed).toEqual(['dock', 'buy fuel max', 'undock']);

    const res = await promise;
    expect(res.success).toBe(true);
    expect(res.transcript).toContain('[SWARM MACRO] REFUEL COMPLETE');
  });
});
