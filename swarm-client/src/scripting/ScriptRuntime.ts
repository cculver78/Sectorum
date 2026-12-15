import {
  Program,
  Statement,
  Expression,
  BlockStatement,
  IfStatement,
  ForStatement,
  WhileStatement,
  FunctionDeclaration,
  ScriptValue,
  BinaryOperator,
  UnaryOperator,
} from './Ast';
import { BUILTIN_FUNCTIONS, BuiltinFn } from './Builtins';
import { getCommandDefinition } from '../parser/commandRegistry';
import { ExecutionContext, LogEntry } from '../parser/commandTypes';

export const SCRIPT_LIMITS = {
  MAX_STATEMENTS: 500,
  MAX_LOOP_ITERATIONS: 100,
  MAX_MUTATIONS: 50,
  MAX_CALL_STACK_DEPTH: 15,
  MAX_RUNTIME_MS: 300000, // 5 minutes
  MIN_COMMAND_DELAY_MS: 1000,
  DEFAULT_COMMAND_DELAY_MS: 1000,
  MAX_COMMAND_DELAY_MS: 5000,
  MIN_SLEEP_MS: 500,
  MAX_SLEEP_MS: 30000, // 30 seconds
};

export interface RuntimeLimitsConfig {
  maxStatements: number;
  maxLoopIterations: number;
  maxMutations: number;
  maxCallStackDepth: number;
  maxRuntimeMs: number;
  minCommandDelayMs: number;
  maxSleepMs: number;
  minSleepMs: number;
}

export type CommandExecutorFn = (commandText: string, context: ExecutionContext) => Promise<string>;
export type LogHandlerFn = (entry: LogEntry) => void;
export type NotificationHandlerFn = (severity: 'info' | 'warning' | 'critical', message: string) => void;

export interface CallFrame {
  id: string;
  name: string;
  source: string;
  line: number;
  column: number;
  variables: Record<string, ScriptValue>;
}

export interface SanitizedTraceEntry {
  id: string;
  timestamp: string;
  type: 'STATEMENT' | 'COMMAND' | 'FUNCTION_ENTER' | 'FUNCTION_EXIT' | 'NOTIFY' | 'ERROR';
  source: string;
  line: number;
  column?: number;
  details: string;
}

export interface ScriptRuntimeOptions {
  commandExecutor: CommandExecutorFn;
  logHandler?: LogHandlerFn;
  commandDelayMs?: number;
  executionSource?: 'SCRIPT' | 'EVENT';
  notificationHandler?: NotificationHandlerFn;
  customLimits?: Partial<RuntimeLimitsConfig>;
  moduleResolver?: (moduleName: string) => Program | null;
  programContext?: Program;
  builtinOverrides?: Partial<Record<string, BuiltinFn>>;
  isSimulationMode?: boolean;
  onBeforeStatement?: (stmt: Statement, env: Environment, stack: CallFrame[]) => Promise<void> | void;
  onTrace?: (entry: SanitizedTraceEntry) => void;
}

export class RuntimeError extends Error {
  constructor(
    message: string,
    public readonly line?: number,
    public readonly column?: number
  ) {
    const locStr = line ? `\nLine ${line}:` : '';
    super(`SCRIPT HALTED${locStr}\n${message}`);
    this.name = 'RuntimeError';
  }
}

export class ReturnSignal {
  constructor(public readonly value: ScriptValue) {}
}

export class Environment {
  private values = new Map<string, ScriptValue>();

  constructor(
    public readonly parent?: Environment,
    public readonly isFunctionScope = false
  ) {}

  get(name: string): { found: boolean; value: ScriptValue } {
    if (this.values.has(name)) {
      return { found: true, value: this.values.get(name)! };
    }
    if (this.parent) {
      return this.parent.get(name);
    }
    return { found: false, value: null };
  }

  define(name: string, value: ScriptValue): void {
    this.values.set(name, value);
  }

  set(name: string, value: ScriptValue): void {
    if (this.values.has(name)) {
      this.values.set(name, value);
      return;
    }
    if (this.parent && !this.isFunctionScope) {
      if (this.parent.has(name)) {
        this.parent.set(name, value);
        return;
      }
    }
    this.values.set(name, value);
  }

  has(name: string): boolean {
    if (this.values.has(name)) return true;
    return this.parent ? this.parent.has(name) : false;
  }

  getAll(): Record<string, ScriptValue> {
    const result: Record<string, ScriptValue> = this.parent ? this.parent.getAll() : {};
    for (const [k, v] of this.values.entries()) {
      result[k] = v;
    }
    return result;
  }

  getLocal(): Record<string, ScriptValue> {
    const result: Record<string, ScriptValue> = {};
    for (const [k, v] of this.values.entries()) {
      result[k] = v;
    }
    return result;
  }
}

function sanitizeText(value: string): string {
  // Strip session GUIDs, auth tokens, passwords, or bearer headers
  return value
    .replace(/[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}/g, '[GUID_REDACTED]')
    .replace(/Bearer\s+[A-Za-z0-9-_=.]+/gi, 'Bearer [TOKEN_REDACTED]')
    .replace(/(password|secret|token)\s*=\s*['"][^'"]+['"]/gi, '$1="[REDACTED]"');
}

export class ScriptRuntime {
  private statementCount = 0;
  private loopIterationCount = 0;
  private mutationCount = 0;
  private startTime = 0;
  private deadline = 0;
  private isStopped = false;
  private isCancelled = false;
  private cancelReason: string | null = null;
  private delayRejecter: (() => void) | null = null;
  private readonly limits: RuntimeLimitsConfig;

  private functions = new Map<string, FunctionDeclaration>();
  private loadedModules = new Set<string>();
  private callStack: CallFrame[] = [];
  private globalEnv: Environment = new Environment();

  private readonly options: ScriptRuntimeOptions;

  constructor(
    commandExecutorOrOptions: CommandExecutorFn | ScriptRuntimeOptions,
    logHandler?: LogHandlerFn,
    commandDelayMs = SCRIPT_LIMITS.DEFAULT_COMMAND_DELAY_MS,
    executionSource: 'SCRIPT' | 'EVENT' = 'SCRIPT',
    notificationHandler?: NotificationHandlerFn,
    customLimits?: Partial<RuntimeLimitsConfig>
  ) {
    if (typeof commandExecutorOrOptions === 'function') {
      this.options = {
        commandExecutor: commandExecutorOrOptions,
        logHandler,
        commandDelayMs,
        executionSource,
        notificationHandler,
        customLimits,
      };
    } else {
      this.options = commandExecutorOrOptions;
    }

    this.limits = {
      maxStatements: this.options.customLimits?.maxStatements ?? SCRIPT_LIMITS.MAX_STATEMENTS,
      maxLoopIterations: this.options.customLimits?.maxLoopIterations ?? SCRIPT_LIMITS.MAX_LOOP_ITERATIONS,
      maxMutations: this.options.customLimits?.maxMutations ?? SCRIPT_LIMITS.MAX_MUTATIONS,
      maxCallStackDepth: this.options.customLimits?.maxCallStackDepth ?? SCRIPT_LIMITS.MAX_CALL_STACK_DEPTH,
      maxRuntimeMs: this.options.customLimits?.maxRuntimeMs ?? SCRIPT_LIMITS.MAX_RUNTIME_MS,
      minCommandDelayMs: this.options.customLimits?.minCommandDelayMs ?? SCRIPT_LIMITS.MIN_COMMAND_DELAY_MS,
      maxSleepMs: this.options.customLimits?.maxSleepMs ?? SCRIPT_LIMITS.MAX_SLEEP_MS,
      minSleepMs: this.options.customLimits?.minSleepMs ?? SCRIPT_LIMITS.MIN_SLEEP_MS,
    };
  }

  stop(reason = 'User stopped script.'): void {
    this.isCancelled = true;
    this.cancelReason = reason;
    if (this.delayRejecter) {
      this.delayRejecter();
      this.delayRejecter = null;
    }
  }

  private log(text: string, severity: LogEntry['severity'] = 'SCRIPT'): void {
    if (this.options.logHandler) {
      this.options.logHandler({
        text,
        severity,
        timestamp: new Date().toLocaleTimeString(),
      });
    }
  }

  private emitTrace(
    type: SanitizedTraceEntry['type'],
    source: string,
    line: number,
    column: number | undefined,
    details: string,
  ): void {
    if (this.options.onTrace) {
      this.options.onTrace({
        id: `trace_${Date.now()}_${Math.random().toString(36).slice(2, 6)}`,
        timestamp: new Date().toLocaleTimeString(),
        type,
        source,
        line,
        column,
        details: sanitizeText(details),
      });
    }
  }

  private sleep(ms: number, line?: number): Promise<void> {
    const clampedMs = Math.min(this.limits.maxSleepMs, Math.max(this.limits.minSleepMs, ms));
    this.checkDeadline(line);
    const remainingMs = this.deadline - Date.now();
    if (remainingMs <= 0) {
      this.checkDeadline(line);
    }

    return new Promise((resolve) => {
      let timer: ReturnType<typeof setTimeout> | null = null;
      const onCancel = () => {
        if (timer) clearTimeout(timer);
        this.delayRejecter = null;
        resolve();
      };

      this.delayRejecter = onCancel;
      timer = setTimeout(() => {
        this.delayRejecter = null;
        resolve();
      }, Math.min(clampedMs, remainingMs));
    });
  }

  private checkDeadline(line?: number): void {
    if (this.isCancelled) {
      throw new RuntimeError(this.cancelReason || 'Script was cancelled.', line);
    }

    if (Date.now() >= this.deadline) {
      throw new RuntimeError(
        `Execution limit exceeded: maximum runtime (${this.limits.maxRuntimeMs / 1000}s).`,
        line
      );
    }
  }

  private checkLimits(line?: number): void {
    this.checkDeadline(line);

    this.statementCount++;
    if (this.statementCount > this.limits.maxStatements) {
      throw new RuntimeError(
        `Execution limit exceeded: maximum statements (${this.limits.maxStatements}).`,
        line
      );
    }
  }

  async execute(
    node: Program | Statement | BlockStatement,
    initialVariables?: Record<string, ScriptValue>
  ): Promise<{ success: boolean; mutationCount: number; error?: string }> {
    this.statementCount = 0;
    this.loopIterationCount = 0;
    this.mutationCount = 0;
    this.startTime = Date.now();
    this.deadline = this.startTime + this.limits.maxRuntimeMs;
    this.isStopped = false;
    this.isCancelled = false;
    this.cancelReason = null;
    this.functions.clear();
    this.loadedModules.clear();
    this.callStack = [];

    this.globalEnv = new Environment();
    if (initialVariables) {
      for (const [k, v] of Object.entries(initialVariables)) {
        this.globalEnv.define(k, v);
      }
    }

    try {
      if (node.type === 'Program') {
        // First pass: collect top-level functions and imports.
        await this.prepareProgramContext(node);

        // Second pass: execute top-level statements
        for (const stmt of node.body) {
          if (this.isStopped || this.isCancelled) break;
          if (stmt.type === 'FunctionDeclaration' || stmt.type === 'ImportStatement') continue;
          await this.executeStatement(stmt, this.globalEnv);
        }
      } else if (node.type === 'BlockStatement') {
        if (this.options.programContext) {
          await this.prepareProgramContext(this.options.programContext, true);
        }
        await this.executeBlock(node, this.globalEnv);
      } else {
        if (this.options.programContext) {
          await this.prepareProgramContext(this.options.programContext, true);
        }
        await this.executeStatement(node, this.globalEnv);
      }

      if (!this.isStopped) {
        this.checkDeadline();
      }

      return {
        success: !this.isCancelled,
        mutationCount: this.mutationCount,
      };
    } catch (error) {
      const msg = error instanceof Error ? error.message : String(error);
      this.log(msg, 'ERROR');
      this.emitTrace('ERROR', this.options.programContext?.loc?.source || 'main', 0, 0, msg);
      return {
        success: false,
        mutationCount: this.mutationCount,
        error: msg,
      };
    }
  }

  private async prepareProgramContext(program: Program, evaluateTopLevelLets = false): Promise<void> {
    for (const stmt of program.body) {
      if (stmt.type === 'FunctionDeclaration') {
        this.functions.set(stmt.name, stmt);
      } else if (stmt.type === 'ImportStatement') {
        await this.loadModule(stmt.moduleName);
      }
    }

    if (evaluateTopLevelLets) {
      for (const stmt of program.body) {
        if (stmt.type === 'LetStatement') {
          const val = await this.evaluateExpression(stmt.init, this.globalEnv);
          this.globalEnv.define(stmt.name, val);
        }
      }
    }
  }

  private async loadModule(moduleName: string): Promise<void> {
    if (this.loadedModules.has(moduleName)) return;
    this.loadedModules.add(moduleName);

    if (!this.options.moduleResolver) {
      throw new RuntimeError(`Module resolver not available to load "${moduleName}".`);
    }

    const modProg = this.options.moduleResolver(moduleName);
    if (!modProg) {
      throw new RuntimeError(`Module "${moduleName}" could not be found.`);
    }

    for (const stmt of modProg.body) {
      if (stmt.type === 'FunctionDeclaration') {
        this.functions.set(stmt.name, stmt);
      }
    }
    for (const stmt of modProg.body) {
      if (stmt.type === 'ImportStatement') {
        await this.loadModule(stmt.moduleName);
      }
    }
    for (const stmt of modProg.body) {
      if (stmt.type === 'LetStatement') {
        const val = await this.evaluateExpression(stmt.init, this.globalEnv);
        this.globalEnv.define(stmt.name, val);
      }
    }
  }

  async evaluateExpressionInContext(
    expr: Expression,
    variables?: Record<string, ScriptValue>
  ): Promise<ScriptValue> {
    if (this.options.programContext && this.functions.size === 0) {
      await this.prepareProgramContext(this.options.programContext, true);
    }
    const env = new Environment(this.globalEnv);
    if (variables) {
      for (const [k, v] of Object.entries(variables)) {
        env.define(k, v);
      }
    }
    return this.evaluateExpression(expr, env);
  }

  private async executeStatement(stmt: Statement, env: Environment): Promise<void> {
    if (this.isStopped || this.isCancelled) return;
    this.checkLimits(stmt.loc?.line);

    // Debugger step hook before statement execution
    if (this.options.onBeforeStatement) {
      await this.options.onBeforeStatement(stmt, env, this.callStack);
    }

    this.emitTrace(
      'STATEMENT',
      stmt.loc?.source || 'main',
      stmt.loc?.line || 1,
      stmt.loc?.column,
      `Executing ${stmt.type}`,
    );

    switch (stmt.type) {
      case 'BlockStatement':
        await this.executeBlock(stmt, new Environment(env));
        break;

      case 'EventHandlerStatement':
      case 'FunctionDeclaration':
      case 'ImportStatement':
        break;

      case 'ReturnStatement': {
        const val = stmt.argument ? await this.evaluateExpression(stmt.argument, env) : null;
        throw new ReturnSignal(val);
      }

      case 'NotifyStatement': {
        const msgVal = await this.evaluateExpression(stmt.message, env);
        const msgStr = this.formatValue(msgVal);
        this.log(`[NOTIFY ${stmt.severity.toUpperCase()}] ${msgStr}`, 'SCRIPT_OUTPUT');
        this.emitTrace('NOTIFY', stmt.loc?.source || 'main', stmt.loc?.line || 1, stmt.loc?.column, msgStr);
        if (this.options.notificationHandler) {
          this.options.notificationHandler(stmt.severity, msgStr);
        }
        break;
      }

      case 'LetStatement': {
        const val = await this.evaluateExpression(stmt.init, env);
        env.define(stmt.name, val);
        break;
      }

      case 'AssignmentStatement': {
        const val = await this.evaluateExpression(stmt.value, env);
        env.set(stmt.name, val);
        break;
      }

      case 'IfStatement':
        await this.executeIf(stmt, env);
        break;

      case 'ForStatement':
        await this.executeFor(stmt, env);
        break;

      case 'WhileStatement':
        await this.executeWhile(stmt, env);
        break;

      case 'PrintStatement': {
        const val = await this.evaluateExpression(stmt.expression, env);
        this.log(`[SCRIPT] ${this.formatValue(val)}`, 'SCRIPT_OUTPUT');
        break;
      }

      case 'SleepStatement': {
        const durationVal = await this.evaluateExpression(stmt.durationExpr, env);
        const ms = typeof durationVal === 'number' ? durationVal : Number(durationVal) || 1000;
        await this.sleep(ms, stmt.loc?.line);
        this.checkDeadline(stmt.loc?.line);
        break;
      }

      case 'StopStatement':
        this.isStopped = true;
        break;

      case 'CommandStatement':
        await this.executeCommand(stmt, env);
        break;

      case 'ExpressionStatement':
        await this.evaluateExpression(stmt.expression, env);
        break;
    }
  }

  private async executeBlock(block: BlockStatement, env: Environment): Promise<void> {
    for (const stmt of block.body) {
      if (this.isStopped || this.isCancelled) break;
      await this.executeStatement(stmt, env);
    }
  }

  private async executeIf(stmt: IfStatement, env: Environment): Promise<void> {
    const testVal = await this.evaluateExpression(stmt.test, env);
    if (this.isTruthy(testVal)) {
      await this.executeBlock(stmt.consequent, new Environment(env));
    } else if (stmt.alternate) {
      if (stmt.alternate.type === 'IfStatement') {
        await this.executeIf(stmt.alternate, env);
      } else {
        await this.executeBlock(stmt.alternate, new Environment(env));
      }
    }
  }

  private async executeFor(stmt: ForStatement, env: Environment): Promise<void> {
    const iterableVal = await this.evaluateExpression(stmt.iterable, env);
    if (!Array.isArray(iterableVal)) {
      throw new RuntimeError(
        `For loop expected a list/collection, received ${typeof iterableVal}.`,
        stmt.loc?.line
      );
    }

    for (const item of iterableVal) {
      if (this.isStopped || this.isCancelled) break;
      this.checkDeadline(stmt.loc?.line);

      this.loopIterationCount++;
      if (this.loopIterationCount > this.limits.maxLoopIterations) {
        throw new RuntimeError(
          `Execution limit exceeded: maximum loop iterations (${this.limits.maxLoopIterations}).`,
          stmt.loc?.line
        );
      }

      const loopEnv = new Environment(env);
      loopEnv.define(stmt.variable, item);
      await this.executeBlock(stmt.body, loopEnv);
    }
  }

  private async executeWhile(stmt: WhileStatement, env: Environment): Promise<void> {
    while (true) {
      this.checkDeadline(stmt.loc?.line);
      if (!this.isTruthy(await this.evaluateExpression(stmt.test, env))) break;
      if (this.isStopped || this.isCancelled) break;

      this.loopIterationCount++;
      if (this.loopIterationCount > this.limits.maxLoopIterations) {
        throw new RuntimeError(
          `Execution limit exceeded: maximum loop iterations (${this.limits.maxLoopIterations}).`,
          stmt.loc?.line
        );
      }

      await this.executeBlock(stmt.body, new Environment(env));
    }
  }

  private async executeCommand(stmt: Statement & { type: 'CommandStatement' }, env: Environment): Promise<void> {
    const cmdName = stmt.command;
    const evaluatedArgs: string[] = [];

    for (const argExpr of stmt.args) {
      if (argExpr.type === 'Identifier') {
        const lookup = env.get(argExpr.name);
        if (lookup.found) {
          evaluatedArgs.push(this.formatValue(lookup.value));
        } else {
          evaluatedArgs.push(argExpr.name);
        }
      } else {
        const val = await this.evaluateExpression(argExpr, env);
        evaluatedArgs.push(this.formatValue(val));
      }
    }

    const commandText = evaluatedArgs.length > 0 ? `${cmdName} ${evaluatedArgs.join(' ')}` : cmdName;
    const def = getCommandDefinition(cmdName);

    if (def?.changesGameState) {
      this.mutationCount++;
      if (this.mutationCount > this.limits.maxMutations) {
        throw new RuntimeError(
          `Execution limit exceeded: maximum gameplay mutations (${this.limits.maxMutations}).`,
          stmt.loc?.line
        );
      }
    }

    this.emitTrace('COMMAND', stmt.loc?.source || 'main', stmt.loc?.line || 1, stmt.loc?.column, commandText);

    // Simulation Mode: do not dispatch live API mutations, return stub result
    if (this.options.isSimulationMode) {
      this.log(`[SIMULATED COMMAND] ${commandText}`, 'SCRIPT');
      this.log(`[SIMULATION] Executed command: ${commandText}`, 'INFO');
      this.log('SUCCESS', 'SUCCESS');
      if (def?.changesGameState) {
        const delay = Math.max(this.limits.minCommandDelayMs, this.options.commandDelayMs ?? SCRIPT_LIMITS.DEFAULT_COMMAND_DELAY_MS);
        await this.sleep(delay, stmt.loc?.line);
      }
      return;
    }

    this.log(`[COMMAND] ${commandText}`, 'SCRIPT');

    const resultText = await this.options.commandExecutor(commandText, {
      source: this.options.executionSource ?? 'SCRIPT',
      client: 'SWARM',
    });
    this.checkDeadline(stmt.loc?.line);

    const trimmed = resultText.trim();
    const isError =
      trimmed.startsWith('ERROR:') ||
      trimmed.startsWith('COMMAND FAILED:') ||
      trimmed.includes(' failed:') ||
      trimmed.startsWith('UNKNOWN COMMAND:') ||
      trimmed.startsWith('MACRO HALTED') ||
      trimmed.startsWith('SCRIPT HALTED') ||
      trimmed.startsWith('Unable to');

    if (trimmed) {
      this.log(trimmed, isError ? 'ERROR' : 'INFO');
    }

    if (isError) {
      throw new RuntimeError(`Command "${commandText}" failed: ${trimmed}`, stmt.loc?.line);
    }

    this.log('SUCCESS', 'SUCCESS');

    if (def?.changesGameState) {
      const delay = Math.max(this.limits.minCommandDelayMs, this.options.commandDelayMs ?? SCRIPT_LIMITS.DEFAULT_COMMAND_DELAY_MS);
      await this.sleep(delay, stmt.loc?.line);
    }
  }

  private async callUserFunction(fn: FunctionDeclaration, args: ScriptValue[], callSiteLine?: number): Promise<ScriptValue> {
    if (this.callStack.length >= this.limits.maxCallStackDepth) {
      throw new RuntimeError(
        `Execution limit exceeded: maximum call stack depth (${this.limits.maxCallStackDepth}).`,
        callSiteLine
      );
    }

    const fnEnv = new Environment(this.globalEnv, true);
    for (let i = 0; i < fn.params.length; i++) {
      fnEnv.define(fn.params[i], i < args.length ? args[i] : null);
    }

    const frame: CallFrame = {
      id: `frame_${this.callStack.length + 1}_${fn.name}`,
      name: fn.name,
      source: fn.loc?.source || 'main',
      line: callSiteLine || fn.loc?.line || 1,
      column: fn.loc?.column || 1,
      variables: fnEnv.getLocal(),
    };

    this.callStack.push(frame);
    this.emitTrace('FUNCTION_ENTER', fn.loc?.source || 'main', fn.loc?.line || 1, fn.loc?.column, `Enter ${fn.name}()`);

    try {
      await this.executeBlock(fn.body, fnEnv);
      return null;
    } catch (e) {
      if (e instanceof ReturnSignal) {
        return e.value;
      }
      throw e;
    } finally {
      this.emitTrace('FUNCTION_EXIT', fn.loc?.source || 'main', fn.loc?.line || 1, fn.loc?.column, `Exit ${fn.name}()`);
      this.callStack.pop();
    }
  }

  private async evaluateExpression(expr: Expression, env: Environment): Promise<ScriptValue> {
    switch (expr.type) {
      case 'NumberLiteral':
      case 'StringLiteral':
      case 'BooleanLiteral':
      case 'NullLiteral':
        return expr.value;

      case 'ListLiteral': {
        const elements: ScriptValue[] = [];
        for (const el of expr.elements) {
          elements.push(await this.evaluateExpression(el, env));
        }
        return elements;
      }

      case 'Identifier': {
        const lookup = env.get(expr.name);
        if (lookup.found) return lookup.value;
        throw new RuntimeError(`Undefined variable "${expr.name}".`, expr.loc?.line);
      }

      case 'CallExpression': {
        const evaluatedArgs: ScriptValue[] = [];
        for (const arg of expr.args) {
          evaluatedArgs.push(await this.evaluateExpression(arg, env));
        }

        // Check user-defined or imported functions
        if (this.functions.has(expr.callee)) {
          const fnDecl = this.functions.get(expr.callee)!;
          return this.callUserFunction(fnDecl, evaluatedArgs, expr.loc?.line);
        }

        // Check built-in telemetry functions
        const builtin = this.options.builtinOverrides?.[expr.callee] || BUILTIN_FUNCTIONS[expr.callee];
        if (builtin) {
          try {
            return await builtin(...evaluatedArgs);
          } catch (error) {
            throw new RuntimeError(
              `Built-in function "${expr.callee}" failed: ${error instanceof Error ? error.message : String(error)}`,
              expr.loc?.line
            );
          }
        }

        throw new RuntimeError(`Function "${expr.callee}" is not defined.`, expr.loc?.line);
      }

      case 'PropertyAccessExpression': {
        const obj = await this.evaluateExpression(expr.object, env);
        if (obj !== null && typeof obj === 'object' && !Array.isArray(obj)) {
          const val = (obj as Record<string, ScriptValue>)[expr.property];
          return val !== undefined ? val : null;
        }
        return null;
      }

      case 'IndexAccessExpression': {
        const obj = await this.evaluateExpression(expr.object, env);
        const idx = await this.evaluateExpression(expr.index, env);
        if (Array.isArray(obj)) {
          const numIdx = typeof idx === 'number' ? idx : parseInt(String(idx), 10);
          if (isNaN(numIdx) || numIdx < 0 || numIdx >= obj.length) return null;
          return obj[numIdx];
        }
        if (obj !== null && typeof obj === 'object') {
          const key = String(idx);
          const val = (obj as Record<string, ScriptValue>)[key];
          return val !== undefined ? val : null;
        }
        return null;
      }

      case 'UnaryExpression': {
        const arg = await this.evaluateExpression(expr.argument, env);
        return this.evaluateUnary(expr.operator, arg, expr.loc?.line);
      }

      case 'BinaryExpression': {
        if (expr.operator === 'and') {
          const left = await this.evaluateExpression(expr.left, env);
          if (!this.isTruthy(left)) return false;
          const right = await this.evaluateExpression(expr.right, env);
          return this.isTruthy(right);
        }
        if (expr.operator === 'or') {
          const left = await this.evaluateExpression(expr.left, env);
          if (this.isTruthy(left)) return true;
          const right = await this.evaluateExpression(expr.right, env);
          return this.isTruthy(right);
        }

        const left = await this.evaluateExpression(expr.left, env);
        const right = await this.evaluateExpression(expr.right, env);
        return this.evaluateBinary(expr.operator, left, right, expr.loc?.line);
      }
    }
  }

  private evaluateUnary(op: UnaryOperator, arg: ScriptValue, line?: number): ScriptValue {
    if (op === '-') {
      if (typeof arg !== 'number') {
        throw new RuntimeError(`Unary '-' expects a number, received ${typeof arg}.`, line);
      }
      return -arg;
    }
    if (op === 'not') {
      return !this.isTruthy(arg);
    }
    throw new RuntimeError(`Unknown unary operator "${op}".`, line);
  }

  private evaluateBinary(op: BinaryOperator, left: ScriptValue, right: ScriptValue, line?: number): ScriptValue {
    switch (op) {
      case '+':
        if (typeof left === 'number' && typeof right === 'number') return left + right;
        if (typeof left === 'string' || typeof right === 'string') {
          return `${this.formatValue(left)}${this.formatValue(right)}`;
        }
        throw new RuntimeError(`Cannot add ${typeof left} and ${typeof right}.`, line);

      case '-':
        this.assertNumbers(op, left, right, line);
        return (left as number) - (right as number);

      case '*':
        this.assertNumbers(op, left, right, line);
        return (left as number) * (right as number);

      case '/': {
        this.assertNumbers(op, left, right, line);
        const divisor = right as number;
        if (divisor === 0) {
          throw new RuntimeError('Division by zero.', line);
        }
        return (left as number) / divisor;
      }

      case '%': {
        this.assertNumbers(op, left, right, line);
        const divisor = right as number;
        if (divisor === 0) {
          throw new RuntimeError('Modulo by zero.', line);
        }
        return (left as number) % divisor;
      }

      case '==':
        return left === right;

      case '!=':
        return left !== right;

      case '<':
        this.assertComparable(op, left, right, line);
        return (left as number | string) < (right as number | string);

      case '<=':
        this.assertComparable(op, left, right, line);
        return (left as number | string) <= (right as number | string);

      case '>':
        this.assertComparable(op, left, right, line);
        return (left as number | string) > (right as number | string);

      case '>=':
        this.assertComparable(op, left, right, line);
        return (left as number | string) >= (right as number | string);

      default:
        throw new RuntimeError(`Unknown binary operator "${op}".`, line);
    }
  }

  private assertNumbers(op: BinaryOperator, left: ScriptValue, right: ScriptValue, line?: number): void {
    if (typeof left !== 'number' || typeof right !== 'number') {
      throw new RuntimeError(`Operator '${op}' expects numbers, received ${typeof left} and ${typeof right}.`, line);
    }
  }

  private assertComparable(op: BinaryOperator, left: ScriptValue, right: ScriptValue, line?: number): void {
    if (
      (typeof left === 'number' && typeof right === 'number') ||
      (typeof left === 'string' && typeof right === 'string')
    ) {
      return;
    }
    throw new RuntimeError(`Operator '${op}' requires matching comparable types, received ${typeof left} and ${typeof right}.`, line);
  }

  private isTruthy(val: ScriptValue): boolean {
    if (val === null || val === undefined) return false;
    if (typeof val === 'boolean') return val;
    if (typeof val === 'number') return val !== 0;
    if (typeof val === 'string') return val.length > 0;
    if (Array.isArray(val)) return val.length > 0;
    return true;
  }

  private formatValue(val: ScriptValue): string {
    if (val === null || val === undefined) return 'null';
    if (typeof val === 'object') {
      if (Array.isArray(val)) {
        return `[${val.map((item) => this.formatValue(item)).join(', ')}]`;
      }
      return JSON.stringify(val);
    }
    return String(val);
  }
}
