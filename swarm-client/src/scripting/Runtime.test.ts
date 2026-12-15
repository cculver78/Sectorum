import { describe, it, expect, vi } from 'vitest';
import { Parser } from './Parser';
import { SCRIPT_LIMITS, ScriptRuntime } from './ScriptRuntime';
import { LogEntry } from '../parser/commandTypes';

describe('ScriptRuntime', () => {
  it('executes variable arithmetic and prints results', async () => {
    const logs: LogEntry[] = [];
    const commandRunner = vi.fn().mockResolvedValue('OK');
    const runtime = new ScriptRuntime(commandRunner, (entry) => logs.push(entry));

    const source = `
      let a = 10
      let b = 20
      let c = a + b * 2
      print "Result: " + c
    `;
    const program = Parser.parseSource(source);
    const result = await runtime.execute(program);

    expect(result.success).toBe(true);
    expect(logs.some((l) => l.text === '[SCRIPT] Result: 50')).toBe(true);
  });

  it('evaluates boolean logic and conditional branching', async () => {
    const logs: LogEntry[] = [];
    const commandRunner = vi.fn().mockResolvedValue('OK');
    const runtime = new ScriptRuntime(commandRunner, (entry) => logs.push(entry));

    const source = `
      let x = 15
      if x > 10 and x < 20 {
        print "Branch A"
      } else {
        print "Branch B"
      }
    `;
    const program = Parser.parseSource(source);
    const result = await runtime.execute(program);

    expect(result.success).toBe(true);
    expect(logs.some((l) => l.text === '[SCRIPT] Branch A')).toBe(true);
    expect(logs.some((l) => l.text === '[SCRIPT] Branch B')).toBe(false);
  });

  it('executes for loops over list literals', async () => {
    const logs: LogEntry[] = [];
    const commandRunner = vi.fn().mockResolvedValue('OK');
    const runtime = new ScriptRuntime(commandRunner, (entry) => logs.push(entry));

    const source = `
      let destinations = [10, 20, 30]
      for dest in destinations {
        print "Warp: " + dest
      }
    `;
    const program = Parser.parseSource(source);
    const result = await runtime.execute(program);

    expect(result.success).toBe(true);
    expect(logs.filter((l) => l.text.startsWith('[SCRIPT] Warp:'))).toHaveLength(3);
  });

  it('executes while loops bounded by condition', async () => {
    const logs: LogEntry[] = [];
    const commandRunner = vi.fn().mockResolvedValue('OK');
    const runtime = new ScriptRuntime(commandRunner, (entry) => logs.push(entry));

    const source = `
      let count = 0
      while count < 3 {
        count = count + 1
        print "Count: " + count
      }
    `;
    const program = Parser.parseSource(source);
    const result = await runtime.execute(program);

    expect(result.success).toBe(true);
    expect(logs.filter((l) => l.text.startsWith('[SCRIPT] Count:'))).toHaveLength(3);
  });

  it('halts infinite while loops at maximum loop iteration limit', async () => {
    const logs: LogEntry[] = [];
    const commandRunner = vi.fn().mockResolvedValue('OK');
    const runtime = new ScriptRuntime(commandRunner, (entry) => logs.push(entry));

    const source = `
      while true {
        let x = 1
      }
    `;
    const program = Parser.parseSource(source);
    const result = await runtime.execute(program);

    expect(result.success).toBe(false);
    expect(result.error).toContain('maximum loop iterations');
  });

  it('halts when statement budget is exceeded (500 statements)', async () => {
    const lines = Array.from({ length: 505 }, (_, i) => `let v${i} = ${i}`);
    const source = lines.join('\n');
    const commandRunner = vi.fn().mockResolvedValue('OK');
    const runtime = new ScriptRuntime(commandRunner);

    const program = Parser.parseSource(source);
    const result = await runtime.execute(program);

    expect(result.success).toBe(false);
    expect(result.error).toContain('maximum statements');
  });

  it('does not allow a final sleep to extend the five-minute runtime deadline', async () => {
    vi.useFakeTimers();
    const now = vi.spyOn(Date, 'now').mockReturnValue(0);

    try {
      const runtime = new ScriptRuntime(vi.fn().mockResolvedValue('OK'));
      const resultPromise = runtime.execute(Parser.parseSource('sleep 500ms'));

      await vi.advanceTimersByTimeAsync(0);
      now.mockReturnValue(SCRIPT_LIMITS.MAX_RUNTIME_MS);
      await vi.advanceTimersByTimeAsync(500);

      const result = await resultPromise;
      expect(result.success).toBe(false);
      expect(result.error).toContain('maximum runtime');
    } finally {
      now.mockRestore();
      vi.useRealTimers();
    }
  });

  it('dispatches commands and tracks gameplay mutations', async () => {
    const logs: LogEntry[] = [];
    const commandRunner = vi.fn().mockResolvedValue('WARP: Arrived in sector 42.');
    const runtime = new ScriptRuntime(commandRunner, (entry) => logs.push(entry), 500);

    const source = `
      let dest = 42
      warp dest
    `;
    const program = Parser.parseSource(source);
    const result = await runtime.execute(program);

    expect(result.success).toBe(true);
    expect(result.mutationCount).toBe(1);
    expect(commandRunner).toHaveBeenCalledWith('warp 42', { source: 'SCRIPT', client: 'SWARM' });
  });

  it('stops immediately upon executing stop statement', async () => {
    const logs: LogEntry[] = [];
    const commandRunner = vi.fn().mockResolvedValue('OK');
    const runtime = new ScriptRuntime(commandRunner, (entry) => logs.push(entry));

    const source = `
      print "Start"
      stop
      print "Unreachable"
    `;
    const program = Parser.parseSource(source);
    const result = await runtime.execute(program);

    expect(result.success).toBe(true);
    expect(logs.some((l) => l.text === '[SCRIPT] Start')).toBe(true);
    expect(logs.some((l) => l.text === '[SCRIPT] Unreachable')).toBe(false);
  });

  it('treats browser globals (window, document, fetch) as undefined variables', async () => {
    const commandRunner = vi.fn().mockResolvedValue('OK');
    const runtime = new ScriptRuntime(commandRunner);

    const source = `let w = window`;
    const program = Parser.parseSource(source);
    const result = await runtime.execute(program);

    expect(result.success).toBe(false);
    expect(result.error).toContain('Undefined variable "window"');
  });

  it('executes user-defined functions with parameters, return values, and local scope', async () => {
    const logs: LogEntry[] = [];
    const commandRunner = vi.fn().mockResolvedValue('OK');
    const runtime = new ScriptRuntime(commandRunner, (entry) => logs.push(entry));

    const source = `
      let globalVal = 100

      function computeTax(amount, rate) {
        let localVal = amount * rate
        let globalVal = 999
        return localVal
      }

      let tax = computeTax(200, 0.15)
      print "Tax: " + tax
      print "Global: " + globalVal
    `;
    const program = Parser.parseSource(source);
    const result = await runtime.execute(program);

    expect(result.success).toBe(true);
    expect(logs.some((l) => l.text === '[SCRIPT] Tax: 30')).toBe(true);
    expect(logs.some((l) => l.text === '[SCRIPT] Global: 100')).toBe(true);
  });

  it('imports and executes functions from resolved modules', async () => {
    const logs: LogEntry[] = [];
    const commandRunner = vi.fn().mockResolvedValue('OK');

    const moduleProg = Parser.parseSource(`
      function calculateProfit(cost, price) {
        return price - cost
      }
    `);

    const runtime = new ScriptRuntime({
      commandExecutor: commandRunner,
      logHandler: (entry) => logs.push(entry),
      moduleResolver: (name) => (name === 'trade-utils' ? moduleProg : null),
    });

    const scriptSource = `
      import "trade-utils"

      let profit = calculateProfit(50, 120)
      print "Net Profit: " + profit
    `;
    const program = Parser.parseSource(scriptSource);
    const result = await runtime.execute(program);

    expect(result.success).toBe(true);
    expect(logs.some((l) => l.text === '[SCRIPT] Net Profit: 70')).toBe(true);
  });

  it('executes event handler bodies with top-level functions and fixture built-ins', async () => {
    const logs: LogEntry[] = [];
    const program = Parser.parseSource(`
      function reportTurns() {
        return turns()
      }
      on hostileDetected {
        print "Turns: " + reportTurns()
      }
    `, 'WATCH_SCRIPT');
    const handler = program.body[1] as any;
    const runtime = new ScriptRuntime({
      commandExecutor: vi.fn().mockResolvedValue('OK'),
      logHandler: (entry) => logs.push(entry),
      programContext: program,
      builtinOverrides: { turns: () => 321 },
    });

    const result = await runtime.execute(handler.body, { event: { type: 'hostileDetected' } });

    expect(result.success).toBe(true);
    expect(logs.some((l) => l.text === '[SCRIPT] Turns: 321')).toBe(true);
  });

  it('supports simulation mode without dispatching live API mutations', async () => {
    const logs: LogEntry[] = [];
    const commandRunner = vi.fn().mockResolvedValue('LIVE RESULT');

    const runtime = new ScriptRuntime({
      commandExecutor: commandRunner,
      logHandler: (entry) => logs.push(entry),
      isSimulationMode: true,
      commandDelayMs: 10,
      customLimits: { minCommandDelayMs: 10 },
    });

    const source = `
      dock
      buy fuel max
      undock
    `;
    const program = Parser.parseSource(source);
    const result = await runtime.execute(program);

    expect(result.success).toBe(true);
    expect(result.mutationCount).toBe(3);
    // Command runner should NOT have been called in simulation mode
    expect(commandRunner).not.toHaveBeenCalled();
    expect(logs.some((l) => l.text.includes('[SIMULATED COMMAND] buy fuel max'))).toBe(true);
  });

  it('invokes onBeforeStatement debugger hook and sanitizes trace output', async () => {
    const traces: any[] = [];
    const visitedStatements: string[] = [];
    const commandRunner = vi.fn().mockResolvedValue('OK');

    const runtime = new ScriptRuntime({
      commandExecutor: commandRunner,
      onBeforeStatement: (stmt) => {
        visitedStatements.push(stmt.type);
      },
      onTrace: (entry) => {
        traces.push(entry);
      },
    });

    const source = `
      let token = "Bearer secret_abc_12345"
      let userGuid = "12345678-1234-1234-1234-1234567890ab"
      print "Hello"
    `;
    const program = Parser.parseSource(source);
    const result = await runtime.execute(program);

    expect(result.success).toBe(true);
    expect(visitedStatements).toContain('LetStatement');
    expect(visitedStatements).toContain('PrintStatement');
    expect(traces.length).toBeGreaterThan(0);
    // Ensure no raw tokens in trace
    expect(traces.every((t) => !t.details.includes('secret_abc_12345'))).toBe(true);
  });
});
