export type ExecutionSource = 'MANUAL' | 'MACRO' | 'SCRIPT' | 'EVENT' | 'JOB';

export interface ExecutionContext {
  source: ExecutionSource;
  client?: string; // 'SWARM'
}

export type LogSeverity =
  | 'INFO'
  | 'SUCCESS'
  | 'WARNING'
  | 'ERROR'
  | 'SYSTEM'
  | 'MACRO'
  | 'SCRIPT'
  | 'SCRIPT_OUTPUT'
  | 'INPUT';

export interface LogEntry {
  text: string;
  severity: LogSeverity;
  timestamp?: string;
}

export interface CommandResult {
  success: boolean;
  output: string;
  isFatal?: boolean;
}

export interface CommandDefinition {
  name: string;
  aliases: string[];
  description: string;
  usage: string;
  allowedSources: ExecutionSource[];
  changesGameState: boolean;
  requiresActiveGalaxy: boolean;
  validateArgs?: (args: string[]) => string | null;
  execute: (args: string[], context: ExecutionContext, fullCommandText: string) => Promise<string | CommandResult>;
}

