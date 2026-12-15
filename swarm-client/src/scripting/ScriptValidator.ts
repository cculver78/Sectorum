import {
  Program,
  Statement,
  Expression,
  EventHandlerStatement,
  FunctionDeclaration,
  CallExpression,
} from './Ast';
import { getCommandDefinition } from '../parser/commandRegistry';
import { isBuiltinFunction, BUILTIN_NAMES } from './Builtins';
import { getEventDefinition, EVENT_RUNTIME_LIMITS, EVENT_NAMES } from '../events/EventPolicy';
import { isEventPropertyValid } from '../events/EventContext';
import { didYouMean, ScriptDiagnostic } from './Diagnostics';

export const MAX_NESTED_BLOCK_DEPTH = EVENT_RUNTIME_LIMITS.maxNestingDepth;
export const MAX_FUNCTIONS_PER_SCRIPT = 50;
export const MAX_FUNCTION_PARAMS = 10;

export interface ValidationIssue {
  line: number;
  column?: number;
  message: string;
  code?: string;
  hint?: string;
}

export interface ScriptValidationResult {
  valid: boolean;
  error?: string;
  errorLine?: number;
  issues: ValidationIssue[];
  diagnostics: ScriptDiagnostic[];
  isEventScript?: boolean;
  handlerCount?: number;
  functions?: string[];
  imports?: string[];
}

export interface ScriptValidatorOptions {
  sourceName?: string;
  isModule?: boolean;
  moduleResolver?: (moduleName: string) => Program | null;
  skipImportedModuleValidation?: boolean;
}

export class ScriptValidator {
  static validate(program: Program, options?: ScriptValidatorOptions): ScriptValidationResult {
    return new ScriptValidator(options).validate(program);
  }

  private issues: ValidationIssue[] = [];
  private diagnostics: ScriptDiagnostic[] = [];
  private currentEventHandler: EventHandlerStatement | null = null;
  private currentFunction: FunctionDeclaration | null = null;
  private isEventScript = false;
  private handlerCount = 0;
  private declaredFunctions = new Map<string, FunctionDeclaration>();
  private importedModules = new Set<string>();
  private modulePrograms = new Map<string, Program>();
  private functionCallGraph = new Map<string, Set<string>>();
  private functionMutations = new Map<string, boolean>();

  constructor(private readonly options: ScriptValidatorOptions = {}) {}

  validate(program: Program): ScriptValidationResult {
    this.issues = [];
    this.diagnostics = [];
    this.currentEventHandler = null;
    this.currentFunction = null;
    this.declaredFunctions.clear();
    this.importedModules.clear();
    this.modulePrograms.clear();
    this.functionCallGraph.clear();
    this.functionMutations.clear();

    this.isEventScript = program.body.some((s) => s.type === 'EventHandlerStatement');
    this.handlerCount = program.body.filter((s) => s.type === 'EventHandlerStatement').length;

    // 1. Module constraints (if validating a module file)
    if (this.options.isModule) {
      if (this.isEventScript) {
        this.addIssue(
          program.loc?.line || 1,
          'Modules cannot declare or arm "on <event>" handlers.',
          'MODULE_EVENT_NOT_ALLOWED',
          program.loc?.column,
        );
      }
      for (const stmt of program.body) {
        if (
          stmt.type !== 'FunctionDeclaration' &&
          stmt.type !== 'LetStatement' &&
          stmt.type !== 'ImportStatement'
        ) {
          this.addIssue(
            stmt.loc?.line || 1,
            'Modules may only contain function declarations, top-level let constants, and top-level imports.',
            'MODULE_TOP_LEVEL_COMMAND_NOT_ALLOWED',
            stmt.loc?.column,
          );
        }
      }
    }

    // 2. Check top-level rules for event scripts
    if (this.isEventScript && !this.options.isModule) {
      for (const stmt of program.body) {
        if (
          stmt.type !== 'LetStatement' &&
          stmt.type !== 'EventHandlerStatement' &&
          stmt.type !== 'FunctionDeclaration' &&
          stmt.type !== 'ImportStatement'
        ) {
          this.addIssue(
            stmt.loc?.line || 1,
            'Top-level commands and flow control are not permitted in event scripts.',
            'TOP_LEVEL_COMMAND_NOT_ALLOWED',
            stmt.loc?.column,
          );
        }
      }
    }

    // 3. Collect top-level imports and functions
    for (const stmt of program.body) {
      if (stmt.type === 'ImportStatement') {
        this.importedModules.add(stmt.moduleName);
        if (this.options.moduleResolver) {
          const modProg = this.options.moduleResolver(stmt.moduleName);
          if (modProg) {
            this.modulePrograms.set(stmt.moduleName, modProg);
          } else {
            this.addIssue(
              stmt.loc?.line || 1,
              `Module "${stmt.moduleName}" could not be found or resolved.`,
              'MODULE_NOT_FOUND',
              stmt.loc?.column,
            );
          }
        }
      } else if (stmt.type === 'FunctionDeclaration') {
        const line = stmt.loc?.line || 1;
        if (this.declaredFunctions.has(stmt.name)) {
          this.addIssue(
            line,
            `Duplicate function declaration "${stmt.name}".`,
            'DUPLICATE_FUNCTION',
            stmt.loc?.column,
          );
        } else {
          this.declaredFunctions.set(stmt.name, stmt);
        }

        if (stmt.params.length > MAX_FUNCTION_PARAMS) {
          this.addIssue(
            line,
            `Function "${stmt.name}" has ${stmt.params.length} parameters (maximum ${MAX_FUNCTION_PARAMS}).`,
            'TOO_MANY_PARAMS',
            stmt.loc?.column,
          );
        }

        // Check for duplicate parameter names
        const paramSet = new Set<string>();
        for (const p of stmt.params) {
          if (paramSet.has(p)) {
            this.addIssue(
              line,
              `Duplicate parameter "${p}" in function "${stmt.name}".`,
              'DUPLICATE_PARAM',
              stmt.loc?.column,
            );
          }
          paramSet.add(p);
        }
      }
    }

    if (this.declaredFunctions.size > MAX_FUNCTIONS_PER_SCRIPT) {
      this.addIssue(
        1,
        `Too many function declarations (${this.declaredFunctions.size}). Maximum allowed is ${MAX_FUNCTIONS_PER_SCRIPT}.`,
        'TOO_MANY_FUNCTIONS',
      );
    }

    // 4. Resolve functions across imported modules and build call graph
    this.collectModuleFunctions();
    if (!this.options.skipImportedModuleValidation) {
      this.validateImportedModuleBodies();
    }
    this.analyzeFunctionGraph();

    // 5. AST Traversal and validation
    this.checkBlock(program.body, 1, true);

    // 6. Recursion cycle detection (direct & indirect)
    this.detectRecursionCycles();

    // 7. Format result
    if (this.issues.length > 0) {
      const first = this.issues[0];
      return {
        valid: false,
        error: `SCRIPT REJECTED\n\nLine ${first.line}:\n${first.message}`,
        errorLine: first.line,
        issues: this.issues,
        diagnostics: this.diagnostics,
        isEventScript: this.isEventScript,
        handlerCount: this.handlerCount,
        functions: Array.from(this.declaredFunctions.keys()),
        imports: Array.from(this.importedModules),
      };
    }

    return {
      valid: true,
      issues: [],
      diagnostics: this.diagnostics,
      isEventScript: this.isEventScript,
      handlerCount: this.handlerCount,
      functions: Array.from(this.declaredFunctions.keys()),
      imports: Array.from(this.importedModules),
    };
  }

  private addIssue(line: number, message: string, code = 'ERROR', column?: number, hint?: string): void {
    this.issues.push({ line, column, message, code, hint });
    this.diagnostics.push({
      severity: 'error',
      code,
      message,
      line,
      column: column || 1,
      hint,
    });
  }

  private collectModuleFunctions(): void {
    const visited = new Set<string>();
    const collect = (moduleName: string, modProg: Program): void => {
      const normalizedName = moduleName.toLowerCase();
      if (visited.has(normalizedName)) return;
      visited.add(normalizedName);
      for (const stmt of modProg.body) {
        if (stmt.type === 'FunctionDeclaration') {
          if (!this.declaredFunctions.has(stmt.name)) {
            this.declaredFunctions.set(stmt.name, stmt);
          }
        } else if (stmt.type === 'ImportStatement' && this.options.moduleResolver) {
          const importedProgram = this.options.moduleResolver(stmt.moduleName);
          if (importedProgram) collect(stmt.moduleName, importedProgram);
        }
      }
    };

    for (const [moduleName, modProg] of this.modulePrograms.entries()) {
      collect(moduleName, modProg);
    }
  }

  private validateImportedModuleBodies(): void {
    for (const [moduleName, moduleProgram] of this.modulePrograms.entries()) {
      const result = ScriptValidator.validate(moduleProgram, {
        isModule: true,
        moduleResolver: this.options.moduleResolver,
        skipImportedModuleValidation: true,
      });
      for (const issue of result.issues) {
        this.addIssue(
          issue.line,
          `Module "${moduleName}": ${issue.message}`,
          `MODULE_${issue.code || 'INVALID'}`,
          issue.column,
          issue.hint,
        );
      }
    }
  }

  private analyzeFunctionGraph(): void {
    const previousFunction = this.currentFunction;
    for (const fn of this.declaredFunctions.values()) {
      this.currentFunction = fn;
      this.collectStatementsForAnalysis(fn.body.body);
    }
    this.currentFunction = previousFunction;
  }

  private collectStatementsForAnalysis(statements: Statement[]): void {
    for (const stmt of statements) {
      switch (stmt.type) {
        case 'CommandStatement':
          if (this.currentFunction && getCommandDefinition(stmt.command.toLowerCase())?.changesGameState) {
            this.functionMutations.set(this.currentFunction.name, true);
          }
          stmt.args.forEach((arg) => this.collectExpressionForAnalysis(arg));
          break;
        case 'LetStatement':
          this.collectExpressionForAnalysis(stmt.init);
          break;
        case 'AssignmentStatement':
          this.collectExpressionForAnalysis(stmt.value);
          break;
        case 'ExpressionStatement':
          this.collectExpressionForAnalysis(stmt.expression);
          break;
        case 'PrintStatement':
          this.collectExpressionForAnalysis(stmt.expression);
          break;
        case 'NotifyStatement':
          this.collectExpressionForAnalysis(stmt.message);
          break;
        case 'ReturnStatement':
          if (stmt.argument) this.collectExpressionForAnalysis(stmt.argument);
          break;
        case 'IfStatement':
          this.collectExpressionForAnalysis(stmt.test);
          this.collectStatementsForAnalysis(stmt.consequent.body);
          if (stmt.alternate) {
            this.collectStatementsForAnalysis(
              stmt.alternate.type === 'IfStatement' ? [stmt.alternate] : stmt.alternate.body,
            );
          }
          break;
        case 'ForStatement':
          this.collectExpressionForAnalysis(stmt.iterable);
          this.collectStatementsForAnalysis(stmt.body.body);
          break;
        case 'WhileStatement':
          this.collectExpressionForAnalysis(stmt.test);
          this.collectStatementsForAnalysis(stmt.body.body);
          break;
        case 'BlockStatement':
          this.collectStatementsForAnalysis(stmt.body);
          break;
        case 'SleepStatement':
          this.collectExpressionForAnalysis(stmt.durationExpr);
          break;
        case 'StopStatement':
        case 'ImportStatement':
        case 'FunctionDeclaration':
        case 'EventHandlerStatement':
          break;
      }
    }
  }

  private collectExpressionForAnalysis(expr: Expression): void {
    switch (expr.type) {
      case 'CallExpression':
        if (this.currentFunction && this.declaredFunctions.has(expr.callee)) {
          if (!this.functionCallGraph.has(this.currentFunction.name)) {
            this.functionCallGraph.set(this.currentFunction.name, new Set());
          }
          this.functionCallGraph.get(this.currentFunction.name)!.add(expr.callee);
        }
        expr.args.forEach((arg) => this.collectExpressionForAnalysis(arg));
        break;
      case 'BinaryExpression':
        this.collectExpressionForAnalysis(expr.left);
        this.collectExpressionForAnalysis(expr.right);
        break;
      case 'UnaryExpression':
        this.collectExpressionForAnalysis(expr.argument);
        break;
      case 'PropertyAccessExpression':
        this.collectExpressionForAnalysis(expr.object);
        break;
      case 'IndexAccessExpression':
        this.collectExpressionForAnalysis(expr.object);
        this.collectExpressionForAnalysis(expr.index);
        break;
      case 'ListLiteral':
        expr.elements.forEach((element) => this.collectExpressionForAnalysis(element));
        break;
      case 'NumberLiteral':
      case 'StringLiteral':
      case 'BooleanLiteral':
      case 'NullLiteral':
      case 'Identifier':
        break;
    }
  }

  private checkBlock(statements: Statement[], depth: number, isTopLevel = false): void {
    if (depth > MAX_NESTED_BLOCK_DEPTH) {
      this.addIssue(
        statements[0]?.loc?.line || 1,
        `Execution limit exceeded: maximum nested block depth (${MAX_NESTED_BLOCK_DEPTH}).`,
        'MAX_DEPTH_EXCEEDED',
        statements[0]?.loc?.column,
      );
      return;
    }

    for (const stmt of statements) {
      this.checkStatement(stmt, depth, isTopLevel);
    }
  }

  private checkStatement(stmt: Statement, depth: number, isTopLevel = false): void {
    switch (stmt.type) {
      case 'BlockStatement':
        this.checkBlock(stmt.body, depth + 1);
        break;

      case 'ImportStatement':
        if (!isTopLevel) {
          this.addIssue(
            stmt.loc?.line || 1,
            'Import statements must be placed at the top level of a script or module.',
            'NESTED_IMPORT_NOT_ALLOWED',
            stmt.loc?.column,
          );
        }
        break;

      case 'FunctionDeclaration': {
        if (!isTopLevel) {
          this.addIssue(
            stmt.loc?.line || 1,
            'Nested functions are not supported; declare functions at top level.',
            'NESTED_FUNCTION_NOT_ALLOWED',
            stmt.loc?.column,
          );
        }
        const prevFn = this.currentFunction;
        this.currentFunction = stmt;
        this.checkBlock(stmt.body.body, depth + 1);
        this.currentFunction = prevFn;
        break;
      }

      case 'ReturnStatement':
        if (!this.currentFunction) {
          this.addIssue(
            stmt.loc?.line || 1,
            'The "return" statement can only be used inside a function body.',
            'RETURN_OUTSIDE_FUNCTION',
            stmt.loc?.column,
          );
        }
        if (stmt.argument) {
          this.checkExpression(stmt.argument);
        }
        break;

      case 'EventHandlerStatement': {
        const prevHandler = this.currentEventHandler;
        this.currentEventHandler = stmt;

        const eventDef = getEventDefinition(stmt.eventName);
        const line = stmt.loc?.line || 1;

        if (!eventDef) {
          const suggestion = didYouMean(stmt.eventName, EVENT_NAMES);
          this.addIssue(
            line,
            `Unknown event "${stmt.eventName}".`,
            'UNKNOWN_EVENT',
            stmt.loc?.column,
            suggestion ? `Did you mean "${suggestion}"?` : undefined,
          );
        } else {
          if (stmt.cooldownMs !== undefined && stmt.cooldownMs < eventDef.minimumCooldownMs) {
            this.addIssue(
              line,
              `Cooldown ${stmt.cooldownMs}ms is below minimum (${eventDef.minimumCooldownMs}ms) for event "${stmt.eventName}".`,
              'COOLDOWN_TOO_LOW',
              stmt.loc?.column,
            );
          }
        }

        if (stmt.condition) {
          this.checkExpression(stmt.condition);
        }

        this.checkBlock(stmt.body.body, depth + 1);
        this.currentEventHandler = prevHandler;
        break;
      }

      case 'NotifyStatement':
        this.checkExpression(stmt.message);
        break;

      case 'LetStatement':
        this.checkExpression(stmt.init);
        break;

      case 'AssignmentStatement':
        this.checkExpression(stmt.value);
        break;

      case 'IfStatement':
        this.checkExpression(stmt.test);
        this.checkBlock(stmt.consequent.body, depth + 1);
        if (stmt.alternate) {
          if (stmt.alternate.type === 'IfStatement') {
            this.checkStatement(stmt.alternate, depth);
          } else {
            this.checkBlock(stmt.alternate.body, depth + 1);
          }
        }
        break;

      case 'ForStatement':
        this.checkExpression(stmt.iterable);
        this.checkBlock(stmt.body.body, depth + 1);
        break;

      case 'WhileStatement':
        this.checkExpression(stmt.test);
        this.checkBlock(stmt.body.body, depth + 1);
        break;

      case 'PrintStatement':
        this.checkExpression(stmt.expression);
        break;

      case 'SleepStatement':
        this.checkExpression(stmt.durationExpr);
        break;

      case 'StopStatement':
        break;

      case 'CommandStatement': {
        const cmdName = stmt.command.toLowerCase();
        const line = stmt.loc?.line || 1;

        if (cmdName === 'attack' || cmdName === 'raid') {
          this.addIssue(
            line,
            `${cmdName.toUpperCase()} is not permitted in scripts.`,
            'PVP_COMMAND_PROHIBITED',
            stmt.loc?.column,
          );
          break;
        }

        const def = getCommandDefinition(cmdName);
        if (!def) {
          this.addIssue(
            line,
            `Unknown command "${cmdName}".`,
            'UNKNOWN_COMMAND',
            stmt.loc?.column,
          );
          break;
        }

        // Track mutation status if inside a function
        if (this.currentFunction && def.changesGameState) {
          this.functionMutations.set(this.currentFunction.name, true);
        }

        if (this.currentEventHandler) {
          const eventDef = getEventDefinition(this.currentEventHandler.eventName);
          if (eventDef && eventDef.capability === 'NOTIFICATION_ONLY') {
            if (def.changesGameState || !def.allowedSources.includes('EVENT')) {
              this.addIssue(
                line,
                `Event "${this.currentEventHandler.eventName}" is notification only.\nCommand "${stmt.command}" cannot be executed from this handler.`,
                'NOTIFICATION_ONLY_MUTATION_REJECTED',
                stmt.loc?.column,
              );
              break;
            }
          }

          if (!def.allowedSources.includes('EVENT')) {
            this.addIssue(
              line,
              `Command "${def.name}" cannot be executed from an event handler.`,
              'COMMAND_NOT_ALLOWED_IN_EVENT',
              stmt.loc?.column,
            );
            break;
          }
        } else {
          if (!def.allowedSources.includes('SCRIPT')) {
            this.addIssue(
              line,
              `Command "${def.name}" cannot be executed from a script.`,
              'COMMAND_NOT_ALLOWED_IN_SCRIPT',
              stmt.loc?.column,
            );
            break;
          }
        }

        for (const arg of stmt.args) {
          this.checkExpression(arg);
        }
        break;
      }

      case 'ExpressionStatement':
        this.checkExpression(stmt.expression);
        break;
    }
  }

  private checkExpression(expr: Expression): void {
    switch (expr.type) {
      case 'BinaryExpression':
        this.checkExpression(expr.left);
        this.checkExpression(expr.right);
        break;

      case 'UnaryExpression':
        this.checkExpression(expr.argument);
        break;

      case 'CallExpression': {
        this.checkFunctionCall(expr);
        for (const arg of expr.args) {
          this.checkExpression(arg);
        }
        break;
      }

      case 'PropertyAccessExpression':
        if (expr.object.type === 'Identifier' && expr.object.name === 'event') {
          if (!this.currentEventHandler) {
            this.addIssue(
              expr.loc?.line || 1,
              'The "event" object is only available inside event handlers.',
              'EVENT_CONTEXT_OUTSIDE_HANDLER',
              expr.loc?.column,
            );
          } else {
            const valid = isEventPropertyValid(this.currentEventHandler.eventName, expr.property);
            if (!valid) {
              this.addIssue(
                expr.loc?.line || 1,
                `Property "${expr.property}" is not available on event ${this.currentEventHandler.eventName}.`,
                'UNKNOWN_EVENT_PROPERTY',
                expr.loc?.column,
              );
            }
          }
        } else {
          this.checkExpression(expr.object);
        }
        break;

      case 'IndexAccessExpression':
        this.checkExpression(expr.object);
        this.checkExpression(expr.index);
        break;

      case 'ListLiteral':
        for (const el of expr.elements) {
          this.checkExpression(el);
        }
        break;

      case 'NumberLiteral':
      case 'StringLiteral':
      case 'BooleanLiteral':
      case 'NullLiteral':
      case 'Identifier':
        break;
    }
  }

  private checkFunctionCall(expr: CallExpression): void {
    const fnName = expr.callee;
    const isBuiltin = isBuiltinFunction(fnName);
    const isLocalOrModule = this.declaredFunctions.has(fnName);

    if (!isBuiltin && !isLocalOrModule) {
      const candidates = [...BUILTIN_NAMES, ...Array.from(this.declaredFunctions.keys())];
      const suggestion = didYouMean(fnName, candidates);
      this.addIssue(
        expr.loc?.line || 1,
        `Unknown function "${fnName}".`,
        'UNKNOWN_FUNCTION',
        expr.loc?.column,
        suggestion ? `Did you mean "${suggestion}"?` : undefined,
      );
      return;
    }

    // Build call graph edge if caller is inside a function
    if (this.currentFunction && isLocalOrModule) {
      if (!this.functionCallGraph.has(this.currentFunction.name)) {
        this.functionCallGraph.set(this.currentFunction.name, new Set());
      }
      this.functionCallGraph.get(this.currentFunction.name)!.add(fnName);
    }

    // Indirect mutation check: if caller is NOTIFICATION_ONLY event handler, check if callee transitively mutates
    if (this.currentEventHandler) {
      const eventDef = getEventDefinition(this.currentEventHandler.eventName);
      if (eventDef && eventDef.capability === 'NOTIFICATION_ONLY' && isLocalOrModule) {
        if (this.doesFunctionTransitivelyMutate(fnName, new Set())) {
          this.addIssue(
            expr.loc?.line || 1,
            `Event "${this.currentEventHandler.eventName}" is notification only.\nFunction "${fnName}" performs gameplay mutations and cannot be called here.`,
            'INDIRECT_MUTATION_IN_NOTIFICATION_ONLY',
            expr.loc?.column,
          );
        }
      }
    }
  }

  private doesFunctionTransitivelyMutate(fnName: string, visited: Set<string>): boolean {
    if (visited.has(fnName)) return false;
    visited.add(fnName);

    if (this.functionMutations.get(fnName)) return true;

    // Check statements in the function definition directly
    const fnDecl = this.declaredFunctions.get(fnName);
    if (fnDecl) {
      if (this.checkStatementsForMutations(fnDecl.body.body)) {
        this.functionMutations.set(fnName, true);
        return true;
      }
    }

    const callees = this.functionCallGraph.get(fnName);
    if (callees) {
      for (const callee of callees) {
        if (this.doesFunctionTransitivelyMutate(callee, visited)) {
          return true;
        }
      }
    }

    return false;
  }

  private checkStatementsForMutations(statements: Statement[]): boolean {
    for (const stmt of statements) {
      if (stmt.type === 'CommandStatement') {
        const def = getCommandDefinition(stmt.command.toLowerCase());
        if (def && (def.changesGameState || !def.allowedSources.includes('EVENT'))) {
          return true;
        }
      } else if (stmt.type === 'IfStatement') {
        if (this.checkStatementsForMutations(stmt.consequent.body)) return true;
        if (stmt.alternate) {
          if (stmt.alternate.type === 'IfStatement') {
            if (this.checkStatementsForMutations([stmt.alternate])) return true;
          } else if (this.checkStatementsForMutations(stmt.alternate.body)) {
            return true;
          }
        }
      } else if (stmt.type === 'ForStatement' || stmt.type === 'WhileStatement') {
        if (this.checkStatementsForMutations(stmt.body.body)) return true;
      } else if (stmt.type === 'BlockStatement') {
        if (this.checkStatementsForMutations(stmt.body)) return true;
      }
    }
    return false;
  }

  private detectRecursionCycles(): void {
    const visited = new Set<string>();
    const recStack = new Set<string>();

    const checkCycle = (fn: string, path: string[]): boolean => {
      visited.add(fn);
      recStack.add(fn);
      path.push(fn);

      const neighbors = this.functionCallGraph.get(fn);
      if (neighbors) {
        for (const neighbor of neighbors) {
          if (!visited.has(neighbor)) {
            if (checkCycle(neighbor, [...path])) return true;
          } else if (recStack.has(neighbor)) {
            const cyclePath = [...path, neighbor].join(' -> ');
            const fnDecl = this.declaredFunctions.get(fn);
            this.addIssue(
              fnDecl?.loc?.line || 1,
              `Recursion detected in call chain (${cyclePath}). Recursion is prohibited for safety.`,
              'RECURSION_PROHIBITED',
              fnDecl?.loc?.column,
            );
            return true;
          }
        }
      }

      recStack.delete(fn);
      return false;
    };

    for (const fn of this.declaredFunctions.keys()) {
      if (!visited.has(fn)) {
        checkCycle(fn, []);
      }
    }
  }
}
