import { create } from 'zustand';
import { getCommandDefinition, isReservedKeyword, getAliases } from '../parser/commandRegistry';

export const MACRO_STORAGE_KEY = 'sectorum.swarm.macros';
export const MACRO_SETTINGS_KEY = 'sectorum.swarm.macro_settings';
export const MAX_MACRO_NAME_LENGTH = 32;
export const MAX_MACRO_COMMANDS = 50;
export const MIN_COMMAND_DELAY_MS = 500;
export const MAX_COMMAND_DELAY_MS = 5000;
export const DEFAULT_COMMAND_DELAY_MS = 1000;

export interface SwarmMacro {
  id: string;
  name: string;
  description?: string;
  commands: string[];
  createdAt: string;
  updatedAt: string;
}

export interface MacroSettings {
  commandDelayMs: number;
  confirmBeforeRun: boolean;
  stopOnFirstError: boolean;
  showStepNumbers: boolean;
}

export const DEFAULT_MACRO_SETTINGS: MacroSettings = {
  commandDelayMs: DEFAULT_COMMAND_DELAY_MS,
  confirmBeforeRun: false,
  stopOnFirstError: true, // Mandatory in Phase 4
  showStepNumbers: true,
};

export const DEFAULT_MACROS: SwarmMacro[] = [
  {
    id: 'macro-scout-default',
    name: 'SCOUT',
    description: 'Scan sector, ships, and warps',
    commands: ['scan', 'sector', 'ships', 'warps'],
    createdAt: '2026-09-06T00:00:00.000Z',
    updatedAt: '2026-09-06T00:00:00.000Z',
  },
  {
    id: 'macro-refuel-default',
    name: 'REFUEL',
    description: 'Dock at port, fill fuel holds, and undock',
    commands: ['dock', 'buy fuel max', 'undock'],
    createdAt: '2026-09-06T00:00:00.000Z',
    updatedAt: '2026-09-06T00:00:00.000Z',
  },
  {
    id: 'macro-refresh-default',
    name: 'REFRESH',
    description: 'Refresh player status and telemetry',
    commands: ['status', 'sector', 'inventory'],
    createdAt: '2026-09-06T00:00:00.000Z',
    updatedAt: '2026-09-06T00:00:00.000Z',
  },
  {
    id: 'macro-depart-default',
    name: 'DEPART',
    description: 'Undock from port and inspect sector',
    commands: ['undock', 'sector'],
    createdAt: '2026-09-06T00:00:00.000Z',
    updatedAt: '2026-09-06T00:00:00.000Z',
  },
];

export function validateMacroName(name: string, existingMacros: SwarmMacro[], excludeId?: string): string | null {
  const trimmed = name.trim();
  if (!trimmed) {
    return 'Macro name is required.';
  }
  if (trimmed.length > MAX_MACRO_NAME_LENGTH) {
    return `Macro name cannot exceed ${MAX_MACRO_NAME_LENGTH} characters.`;
  }
  if (!/^[a-zA-Z0-9_-]+$/.test(trimmed)) {
    return 'Macro name can only contain letters, numbers, underscores, and hyphens.';
  }
  if (isReservedKeyword(trimmed)) {
    return `Cannot use "${trimmed}" as a macro name because it conflicts with a built-in command or keyword.`;
  }
  const duplicate = existingMacros.find(
    m => m.name.toLowerCase() === trimmed.toLowerCase() && m.id !== excludeId
  );
  if (duplicate) {
    return `A macro named "${trimmed}" already exists.`;
  }
  return null;
}

export function normalizeCommandLine(line: string, aliases?: Record<string, string>): string {
  const currentAliases = aliases ?? getAliases();
  const trimmed = line.trim();
  if (!trimmed) return '';
  const parts = trimmed.split(/\s+/);
  const rawCmd = parts[0].toLowerCase();

  if (currentAliases[rawCmd]) {
    const aliasTarget = currentAliases[rawCmd];
    const rest = parts.slice(1).join(' ');
    return rest ? `${aliasTarget} ${rest}` : aliasTarget;
  }
  return trimmed;
}

export interface ValidationResult {
  valid: boolean;
  normalizedCommands: string[];
  error?: string;
  errorLine?: number;
}

export function validateMacroCommands(
  rawCommands: string[] | string,
  aliases?: Record<string, string>
): ValidationResult {
  const lines: string[] = Array.isArray(rawCommands)
    ? rawCommands
    : rawCommands.split(/\r?\n/);

  const nonBlankLines = lines.map(l => l.trim()).filter(Boolean);

  if (nonBlankLines.length === 0) {
    return {
      valid: false,
      normalizedCommands: [],
      error: 'Macro must contain at least 1 command.',
    };
  }

  if (nonBlankLines.length > MAX_MACRO_COMMANDS) {
    return {
      valid: false,
      normalizedCommands: [],
      error: `Macro cannot exceed ${MAX_MACRO_COMMANDS} commands (found ${nonBlankLines.length}).`,
    };
  }

  const normalizedCommands: string[] = [];
  const activeAliases = aliases ?? getAliases();

  for (let i = 0; i < nonBlankLines.length; i++) {
    const originalLine = nonBlankLines[i];
    const normalized = normalizeCommandLine(originalLine, activeAliases);
    const parts = normalized.split(/\s+/);
    const cmdToken = parts[0].toLowerCase();

    const def = getCommandDefinition(cmdToken);
    if (!def) {
      return {
        valid: false,
        normalizedCommands: [],
        error: `Unknown command "${cmdToken}".`,
        errorLine: i + 1,
      };
    }

    if (!def.allowedSources.includes('MACRO')) {
      return {
        valid: false,
        normalizedCommands: [],
        error: `${cmdToken.toUpperCase()} is not permitted in macros.`,
        errorLine: i + 1,
      };
    }

    if (def.validateArgs) {
      const argError = def.validateArgs(parts);
      if (argError) {
        return {
          valid: false,
          normalizedCommands: [],
          error: argError,
          errorLine: i + 1,
        };
      }
    }

    normalizedCommands.push(normalized);
  }

  return {
    valid: true,
    normalizedCommands,
  };
}

function loadStoredMacros(): SwarmMacro[] {
  try {
    const raw = localStorage.getItem(MACRO_STORAGE_KEY);
    if (!raw) {
      saveStoredMacros(DEFAULT_MACROS);
      return [...DEFAULT_MACROS];
    }
    const parsed = JSON.parse(raw);
    if (Array.isArray(parsed)) {
      return parsed;
    }
    return [...DEFAULT_MACROS];
  } catch {
    return [...DEFAULT_MACROS];
  }
}

function saveStoredMacros(macros: SwarmMacro[]): void {
  try {
    localStorage.setItem(MACRO_STORAGE_KEY, JSON.stringify(macros));
  } catch {
    // ignore
  }
}

function loadStoredSettings(): MacroSettings {
  try {
    const raw = localStorage.getItem(MACRO_SETTINGS_KEY);
    if (!raw) return { ...DEFAULT_MACRO_SETTINGS };
    const parsed = JSON.parse(raw);
    return {
      commandDelayMs: Math.min(
        MAX_COMMAND_DELAY_MS,
        Math.max(MIN_COMMAND_DELAY_MS, Number(parsed.commandDelayMs) || DEFAULT_COMMAND_DELAY_MS)
      ),
      confirmBeforeRun: Boolean(parsed.confirmBeforeRun),
      stopOnFirstError: true, // Always true in Phase 4
      showStepNumbers: parsed.showStepNumbers !== false,
    };
  } catch {
    return { ...DEFAULT_MACRO_SETTINGS };
  }
}

function saveStoredSettings(settings: MacroSettings): void {
  try {
    localStorage.setItem(MACRO_SETTINGS_KEY, JSON.stringify(settings));
  } catch {
    // ignore
  }
}

interface MacroStoreState {
  macros: SwarmMacro[];
  settings: MacroSettings;
  isRunning: boolean;
  activeMacroName: string | null;
  currentStep: number;
  totalSteps: number;

  loadMacros: () => void;
  getMacroByName: (name: string) => SwarmMacro | undefined;
  createMacro: (input: { name: string; description?: string; commands: string[] | string }) => {
    success: boolean;
    macro?: SwarmMacro;
    error?: string;
  };
  updateMacro: (
    id: string,
    updates: { name?: string; description?: string; commands?: string[] | string }
  ) => { success: boolean; macro?: SwarmMacro; error?: string };
  deleteMacro: (idOrName: string) => { success: boolean; error?: string };
  updateSettings: (newSettings: Partial<MacroSettings>) => void;
  exportMacros: (id?: string) => string;
  importMacros: (jsonStr: string) => { imported: number; errors: string[] };
  setExecutionState: (state: {
    isRunning: boolean;
    activeMacroName: string | null;
    currentStep: number;
    totalSteps: number;
  }) => void;
  reset: () => void;
}

export const useMacroStore = create<MacroStoreState>((set, get) => ({
  macros: loadStoredMacros(),
  settings: loadStoredSettings(),
  isRunning: false,
  activeMacroName: null,
  currentStep: 0,
  totalSteps: 0,

  loadMacros: () => {
    const macros = loadStoredMacros();
    const settings = loadStoredSettings();
    set({ macros, settings });
  },

  getMacroByName: (name: string) => {
    const normalized = name.trim().toLowerCase();
    return get().macros.find(m => m.name.toLowerCase() === normalized);
  },

  createMacro: (input) => {
    const existing = get().macros;
    const nameError = validateMacroName(input.name, existing);
    if (nameError) {
      return { success: false, error: nameError };
    }

    const commandResult = validateMacroCommands(input.commands);
    if (!commandResult.valid) {
      const linePrefix = commandResult.errorLine ? `Line ${commandResult.errorLine}: ` : '';
      return { success: false, error: `${linePrefix}${commandResult.error}` };
    }

    const newMacro: SwarmMacro = {
      id: `macro-${Date.now()}-${Math.random().toString(36).slice(2, 7)}`,
      name: input.name.trim().toUpperCase(),
      description: input.description?.trim() || undefined,
      commands: commandResult.normalizedCommands,
      createdAt: new Date().toISOString(),
      updatedAt: new Date().toISOString(),
    };

    const updated = [...existing, newMacro];
    saveStoredMacros(updated);
    set({ macros: updated });
    return { success: true, macro: newMacro };
  },

  updateMacro: (id, updates) => {
    const existing = get().macros;
    const macroIndex = existing.findIndex(m => m.id === id);
    if (macroIndex === -1) {
      return { success: false, error: 'Macro not found.' };
    }

    const current = existing[macroIndex];
    if (get().isRunning && get().activeMacroName?.toLowerCase() === current.name.toLowerCase()) {
      return { success: false, error: 'Cannot edit a macro while it is currently running.' };
    }

    let newName = current.name;
    if (updates.name !== undefined) {
      const nameError = validateMacroName(updates.name, existing, id);
      if (nameError) {
        return { success: false, error: nameError };
      }
      newName = updates.name.trim().toUpperCase();
    }

    let newCommands = current.commands;
    if (updates.commands !== undefined) {
      const commandResult = validateMacroCommands(updates.commands);
      if (!commandResult.valid) {
        const linePrefix = commandResult.errorLine ? `Line ${commandResult.errorLine}: ` : '';
        return { success: false, error: `${linePrefix}${commandResult.error}` };
      }
      newCommands = commandResult.normalizedCommands;
    }

    const updatedMacro: SwarmMacro = {
      ...current,
      name: newName,
      description: updates.description !== undefined ? updates.description.trim() || undefined : current.description,
      commands: newCommands,
      updatedAt: new Date().toISOString(),
    };

    const updatedList = [...existing];
    updatedList[macroIndex] = updatedMacro;
    saveStoredMacros(updatedList);
    set({ macros: updatedList });
    return { success: true, macro: updatedMacro };
  },

  deleteMacro: (idOrName: string) => {
    const existing = get().macros;
    const target = existing.find(
      m => m.id === idOrName || m.name.toLowerCase() === idOrName.trim().toLowerCase()
    );
    if (!target) {
      return { success: false, error: `Macro "${idOrName}" not found.` };
    }

    if (get().isRunning && get().activeMacroName?.toLowerCase() === target.name.toLowerCase()) {
      return { success: false, error: 'Cannot delete a macro while it is currently running.' };
    }

    const updated = existing.filter(m => m.id !== target.id);
    saveStoredMacros(updated);
    set({ macros: updated });
    return { success: true };
  },

  updateSettings: (newSettings) => {
    const current = get().settings;
    const updated: MacroSettings = {
      ...current,
      ...newSettings,
      commandDelayMs: newSettings.commandDelayMs !== undefined
        ? Math.min(MAX_COMMAND_DELAY_MS, Math.max(MIN_COMMAND_DELAY_MS, newSettings.commandDelayMs))
        : current.commandDelayMs,
      stopOnFirstError: true, // Always mandatory in Phase 4
    };
    saveStoredSettings(updated);
    set({ settings: updated });
  },

  exportMacros: (id?: string) => {
    const { macros } = get();
    if (id) {
      const macro = macros.find(m => m.id === id);
      if (!macro) return '{}';
      return JSON.stringify(
        {
          name: macro.name,
          description: macro.description,
          commands: macro.commands,
        },
        null,
        2
      );
    }
    const exportData = macros.map(m => ({
      name: m.name,
      description: m.description,
      commands: m.commands,
    }));
    return JSON.stringify(exportData, null, 2);
  },

  importMacros: (jsonStr: string) => {
    const errors: string[] = [];
    let imported = 0;
    let parsed: unknown;

    try {
      parsed = JSON.parse(jsonStr);
    } catch {
      return { imported: 0, errors: ['Invalid JSON format.'] };
    }

    const items = Array.isArray(parsed) ? parsed : [parsed];
    for (let i = 0; i < items.length; i++) {
      const item = items[i];
      if (!item || typeof item !== 'object') {
        errors.push(`Item ${i + 1}: Invalid macro object format.`);
        continue;
      }
      const rawItem = item as Record<string, unknown>;
      const name = typeof rawItem.name === 'string' ? rawItem.name : '';
      const description = typeof rawItem.description === 'string' ? rawItem.description : undefined;
      const commands = Array.isArray(rawItem.commands) ? (rawItem.commands as string[]) : [];

      if (!name) {
        errors.push(`Item ${i + 1}: Missing name.`);
        continue;
      }

      const res = get().createMacro({ name, description, commands });
      if (res.success) {
        imported++;
      } else {
        errors.push(`Macro "${name}": ${res.error}`);
      }
    }

    return { imported, errors };
  },

  setExecutionState: (state) => set(state),

  reset: () => {
    saveStoredMacros(DEFAULT_MACROS);
    saveStoredSettings(DEFAULT_MACRO_SETTINGS);
    set({
      macros: [...DEFAULT_MACROS],
      settings: { ...DEFAULT_MACRO_SETTINGS },
      isRunning: false,
      activeMacroName: null,
      currentStep: 0,
      totalSteps: 0,
    });
  },
}));
