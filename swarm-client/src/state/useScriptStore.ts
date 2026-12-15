import { create } from 'zustand';
import { Parser, ParserError } from '../scripting/Parser';
import { ScriptValidator, ScriptValidationResult } from '../scripting/ScriptValidator';
import { isReservedKeyword } from '../parser/commandRegistry';
import { SCRIPT_LIMITS } from '../scripting/ScriptRuntime';
import { ArmedHandler } from '../events/EventTypes';
import { getEventDefinition } from '../events/EventPolicy';
import { useEventStore } from './useEventStore';
import { useModuleStore } from './useModuleStore';
import { PackageOrigin } from '../packages/packageTypes';

export const SCRIPT_STORAGE_KEY = 'sectorum.swarm.scripts';
export const SCRIPT_SETTINGS_KEY = 'sectorum.swarm.script_settings';
export const MAX_SCRIPT_NAME_LENGTH = 32;

export interface SwarmScript {
  id: string;
  name: string;
  description?: string;
  source: string;
  createdAt: string;
  updatedAt: string;
  isExample?: boolean;
  origin?: PackageOrigin;
}

export interface ScriptSettings {
  commandDelayMs: number;
  confirmBeforeRun: boolean;
}

export const DEFAULT_SCRIPT_SETTINGS: ScriptSettings = {
  commandDelayMs: 1000,
  confirmBeforeRun: false,
};

export const DEFAULT_SAMPLE_SCRIPTS: SwarmScript[] = [
  {
    id: 'script-refuel-default',
    name: 'AUTO_REFUEL',
    description: 'Checks fuel and refuels at port if below threshold',
    source: `# AUTO_REFUEL - Checks fuel and refuels at port if low
let currentFuel = cargo("fuel")
print "Current Fuel: " + currentFuel

if currentFuel < 20 {
    print "Fuel is low. Docking to refuel..."
    dock
    buy fuel max
    undock
    print "Refueling complete."
} else {
    print "Fuel level is adequate."
}
`,
    createdAt: '2026-09-06T00:00:00.000Z',
    updatedAt: '2026-09-06T00:00:00.000Z',
    isExample: true,
  },
  {
    id: 'script-sector-report-default',
    name: 'SECTOR_REPORT',
    description: 'Scans sector, warps, port, and visible contacts',
    source: `# SECTOR_REPORT - Scans and reports current sector telemetry
print "=== SECTOR TELEMETRY ==="
print "Sector: " + sectorNumber()
print "Turns remaining: " + turns()
print "Credits in bank: " + credits()

print "Outbound Warps:"
for dest in warps() {
    print "  -> Warp to Sector " + dest
}

let portData = port()
if portData != null {
    print "Port: " + portData.name + " (Class " + portData.classification + ")"
    print "  Fuel: " + portData.fuel + " | Organics: " + portData.organics + " | Equip: " + portData.equipment
} else {
    print "Port: None in this sector."
}

print "Visible Contacts:"
for contact in contacts() {
    print "  Ship: " + contact.name + " (Owner: " + contact.owner + ")"
}
`,
    createdAt: '2026-09-06T00:00:00.000Z',
    updatedAt: '2026-09-06T00:00:00.000Z',
    isExample: true,
  },
  {
    id: 'script-trade-routine-default',
    name: 'TRADE_ROUTINE',
    description: 'Sells cargo equipment if present and purchases fuel at port',
    source: `# TRADE_ROUTINE - Automated commodity trading routine
if not docked() {
    print "Ship must be docked at a port before running trade routine."
    stop
}

let equipCargo = cargo("equipment")
if equipCargo > 0 {
    print "Selling " + equipCargo + " equipment to port..."
    sell equipment max
}

print "Purchasing fuel..."
buy fuel max

print "Trade routine completed successfully."
`,
    createdAt: '2026-09-06T00:00:00.000Z',
    updatedAt: '2026-09-06T00:00:00.000Z',
    isExample: true,
  },
  {
    id: 'script-route-inspect-default',
    name: 'ROUTE_INSPECT',
    description: 'Calculates and inspects shortest path to destination',
    source: `# ROUTE_INSPECT - Computes and displays route to target sector
let destination = 10
print "Calculating shortest path to sector " + destination + "..."

let route = shortestPath(destination)
if route == null {
    print "No known route found to sector " + destination
    stop
}

print "Route plotted:"
for step in route {
    print "  Waypoint: Sector " + step
}
`,
    createdAt: '2026-09-06T00:00:00.000Z',
    updatedAt: '2026-09-06T00:00:00.000Z',
    isExample: true,
  },
  {
    id: 'script-sector-watch-default',
    name: 'SECTOR_WATCH',
    description: 'Event script: monitors sector entry, visible ships, and subspace mail',
    source: `# SECTOR_WATCH - Event driven telemetry and security warnings
let minimumFuel = 20

on sectorEntered {
    print "Entered sector " + sectorNumber()
    if cargo("fuel") < minimumFuel {
        notify warning "Fuel reserves below minimum."
    }
}

on shipEnteredSector {
    print "Contact detected: " + event.ship.name
    if event.ship.isHostile {
        notify critical "Hostile ship entered sector: " + event.ship.name
    } else {
        notify info "Ship entered sector: " + event.ship.name
    }
}

on mailReceived {
    notify info "New subspace message from " + event.message.sender
}
`,
    createdAt: '2026-09-07T00:00:00.000Z',
    updatedAt: '2026-09-07T00:00:00.000Z',
    isExample: true,
  },
  {
    id: 'script-dockside-trade-default',
    name: 'DOCKSIDE_TRADE',
    description: 'Event script: auto trades and refuels upon docking',
    source: `# DOCKSIDE_TRADE - Automated maintenance when docked at a port
on docked cooldown 5s {
    let fuel = cargo("fuel")
    if fuel < 25 {
        print "Fuel low. Refueling..."
        buy fuel max
    }
    let equip = cargo("equipment")
    if equip > 0 {
        print "Selling equipment cargo..."
        sell equipment max
    }
}
`,
    createdAt: '2026-09-07T00:00:00.000Z',
    updatedAt: '2026-09-07T00:00:00.000Z',
    isExample: true,
  },
];

export function validateScriptName(name: string, existingScripts: SwarmScript[], excludeId?: string): string | null {
  const trimmed = name.trim();
  if (!trimmed) {
    return 'Script name is required.';
  }
  if (trimmed.length > MAX_SCRIPT_NAME_LENGTH) {
    return `Script name cannot exceed ${MAX_SCRIPT_NAME_LENGTH} characters.`;
  }
  if (!/^[a-zA-Z0-9_-]+$/.test(trimmed)) {
    return 'Script name can only contain letters, numbers, underscores, and hyphens.';
  }
  if (isReservedKeyword(trimmed)) {
    return `Cannot use "${trimmed}" as a script name because it conflicts with a built-in command or keyword.`;
  }
  const duplicate = existingScripts.find(
    (s) => s.name.toLowerCase() === trimmed.toLowerCase() && s.id !== excludeId
  );
  if (duplicate) {
    return `A script named "${trimmed}" already exists.`;
  }
  return null;
}

export function validateScriptSource(source: string, sourceName = 'main'): ScriptValidationResult {
  const trimmed = source.trim();
  if (!trimmed) {
    return {
      valid: false,
      error: 'Script cannot be empty.',
      issues: [{ line: 1, message: 'Script source cannot be empty.' }],
      diagnostics: [
        {
          severity: 'error',
          code: 'EMPTY_SCRIPT',
          message: 'Script cannot be empty.',
          line: 1,
          column: 1,
        },
      ],
    };
  }

  try {
    const program = Parser.parseSource(source, sourceName);
    const validator = new ScriptValidator({
      moduleResolver: (moduleName) => {
        const mod = useModuleStore.getState().getModuleByName(moduleName);
        return mod ? Parser.parseSource(mod.source, mod.name) : null;
      },
    });
    return validator.validate(program);
  } catch (err) {
    if (err instanceof ParserError) {
      return {
        valid: false,
        error: err.message,
        errorLine: err.line,
        issues: [{ line: err.line, column: err.column, message: err.message }],
        diagnostics: [
          {
            severity: 'error',
            code: 'PARSE_ERROR',
            message: err.message,
            line: err.line,
            column: err.column,
          },
        ],
      };
    }
    const msg = err instanceof Error ? err.message : String(err);
    return {
      valid: false,
      error: msg,
      issues: [{ line: 1, message: msg }],
      diagnostics: [
        {
          severity: 'error',
          code: 'RUNTIME_PARSE_ERROR',
          message: msg,
          line: 1,
          column: 1,
        },
      ],
    };
  }
}

export function extractScriptHandlers(
  scriptName: string,
  source: string
): { handlers: ArmedHandler[]; error?: string } {
  try {
    const program = Parser.parseSource(source, scriptName);
    const validator = new ScriptValidator({
      moduleResolver: (moduleName) => {
        const mod = useModuleStore.getState().getModuleByName(moduleName);
        return mod ? Parser.parseSource(mod.source, mod.name) : null;
      },
    });
    const valResult = validator.validate(program);
    if (!valResult.valid) {
      return { handlers: [], error: valResult.error };
    }

    const topLevelVars: Record<string, any> = {};
    const handlers: ArmedHandler[] = [];

    for (const stmt of program.body) {
      if (stmt.type === 'LetStatement') {
        if (
          stmt.init.type === 'NumberLiteral' ||
          stmt.init.type === 'StringLiteral' ||
          stmt.init.type === 'BooleanLiteral' ||
          stmt.init.type === 'NullLiteral'
        ) {
          topLevelVars[stmt.name] = stmt.init.value;
        }
      } else if (stmt.type === 'EventHandlerStatement') {
        const def = getEventDefinition(stmt.eventName);
        const capability = def?.capability || 'NOTIFICATION_ONLY';
        const cooldown = stmt.cooldownMs ?? def?.defaultCooldownMs ?? 2000;

        handlers.push({
          scriptName,
          eventName: stmt.eventName,
          handlerId: `${scriptName}:${stmt.eventName}`,
          capability,
          conditionAst: stmt.condition,
          cooldownMs: cooldown,
          bodyAst: stmt.body,
          topLevelVariables: { ...topLevelVars },
          programAst: program,
        });
      }
    }

    return { handlers };
  } catch (err) {
    return { handlers: [], error: err instanceof Error ? err.message : String(err) };
  }
}

function loadStoredScripts(): SwarmScript[] {
  try {
    const raw = localStorage.getItem(SCRIPT_STORAGE_KEY);
    if (raw === null) {
      // First-ever initialization: install sample scripts
      saveStoredScripts(DEFAULT_SAMPLE_SCRIPTS);
      return [...DEFAULT_SAMPLE_SCRIPTS];
    }
    const parsed = JSON.parse(raw);
    if (Array.isArray(parsed)) {
      return parsed;
    }
    return [];
  } catch {
    return [];
  }
}

function saveStoredScripts(scripts: SwarmScript[]): void {
  try {
    localStorage.setItem(SCRIPT_STORAGE_KEY, JSON.stringify(scripts));
  } catch {
    // ignore localStorage errors
  }
}

function loadStoredSettings(): ScriptSettings {
  try {
    const raw = localStorage.getItem(SCRIPT_SETTINGS_KEY);
    if (!raw) return { ...DEFAULT_SCRIPT_SETTINGS };
    const parsed = JSON.parse(raw);
    return {
      commandDelayMs: Math.min(
        SCRIPT_LIMITS.MAX_COMMAND_DELAY_MS,
        Math.max(SCRIPT_LIMITS.MIN_COMMAND_DELAY_MS, Number(parsed.commandDelayMs) || SCRIPT_LIMITS.DEFAULT_COMMAND_DELAY_MS)
      ),
      confirmBeforeRun: Boolean(parsed.confirmBeforeRun),
    };
  } catch {
    return { ...DEFAULT_SCRIPT_SETTINGS };
  }
}

function saveStoredSettings(settings: ScriptSettings): void {
  try {
    localStorage.setItem(SCRIPT_SETTINGS_KEY, JSON.stringify(settings));
  } catch {
    // ignore
  }
}

interface ScriptStoreState {
  scripts: SwarmScript[];
  settings: ScriptSettings;

  loadScripts: () => void;
  getScriptByName: (name: string) => SwarmScript | undefined;
  createScript: (input: { name: string; description?: string; source: string }) => {
    success: boolean;
    script?: SwarmScript;
    error?: string;
  };
  saveScript: (
    name: string,
    source: string,
    description?: string,
    existingId?: string
  ) => { success: boolean; id?: string; error?: string };
  updateScript: (
    id: string,
    updates: { name?: string; description?: string; source?: string }
  ) => { success: boolean; script?: SwarmScript; error?: string };
  deleteScript: (idOrName: string) => { success: boolean; error?: string };
  validateScript: (source: string) => ScriptValidationResult;
  installExamples: () => { installedCount: number };
  updateSettings: (newSettings: Partial<ScriptSettings>) => void;
  exportScripts: (id?: string) => string;
  importScripts: (jsonStr: string) => { imported: number; errors: string[] };
  getScriptsByPackage: (packageName: string) => SwarmScript[];
  setScriptOrigin: (id: string, origin: PackageOrigin) => boolean;
  replaceScripts: (scripts: SwarmScript[]) => void;
  detachScriptOrigin: (id: string) => void;
  saveAsLocalCopy: (id: string, newName: string) => { success: boolean; script?: SwarmScript; error?: string };
  reset: () => void;
}

export const useScriptStore = create<ScriptStoreState>((set, get) => ({
  scripts: loadStoredScripts(),
  settings: loadStoredSettings(),

  loadScripts: () => {
    set({
      scripts: loadStoredScripts(),
      settings: loadStoredSettings(),
    });
  },

  getScriptByName: (name: string) => {
    const normalized = name.trim().toLowerCase();
    return get().scripts.find((s) => s.name.toLowerCase() === normalized);
  },

  createScript: (input) => {
    const existing = get().scripts;
    const nameError = validateScriptName(input.name, existing);
    if (nameError) {
      return { success: false, error: nameError };
    }

    const validation = validateScriptSource(input.source);
    if (!validation.valid) {
      return { success: false, error: validation.error || 'Syntax validation failed.' };
    }

    const newScript: SwarmScript = {
      id: `script-${Date.now()}-${Math.random().toString(36).slice(2, 7)}`,
      name: input.name.trim().toUpperCase(),
      description: input.description?.trim() || undefined,
      source: input.source,
      createdAt: new Date().toISOString(),
      updatedAt: new Date().toISOString(),
      isExample: false,
    };

    const updated = [...existing, newScript];
    saveStoredScripts(updated);
    set({ scripts: updated });
    return { success: true, script: newScript };
  },

  saveScript: (name: string, source: string, description = '', existingId?: string) => {
    const existing = get().scripts;
    const target = existingId ? existing.find((s) => s.id === existingId) : existing.find((s) => s.name.toUpperCase() === name.trim().toUpperCase());
    if (target) {
      const res = get().updateScript(target.id, { name, source, description });
      return { success: res.success, id: res.script?.id || target.id, error: res.error };
    } else {
      const res = get().createScript({ name, source, description });
      return { success: res.success, id: res.script?.id, error: res.error };
    }
  },

  updateScript: (id, updates) => {
    const existing = get().scripts;
    const scriptIndex = existing.findIndex((s) => s.id === id);
    if (scriptIndex === -1) {
      return { success: false, error: 'Script not found.' };
    }

    const current = existing[scriptIndex];
    let newName = current.name;
    if (updates.name !== undefined) {
      const nameError = validateScriptName(updates.name, existing, id);
      if (nameError) {
        return { success: false, error: nameError };
      }
      newName = updates.name.trim().toUpperCase();
    }

    let newSource = current.source;
    if (updates.source !== undefined) {
      const validation = validateScriptSource(updates.source);
      if (!validation.valid) {
        return { success: false, error: validation.error || 'Syntax validation failed.' };
      }
      newSource = updates.source;
    }

    const updatedScript: SwarmScript = {
      ...current,
      name: newName,
      description: updates.description !== undefined ? updates.description.trim() || undefined : current.description,
      source: newSource,
      updatedAt: new Date().toISOString(),
    };

    if (current.origin && current.origin.type !== 'LOCAL') {
      const matchesBaseline = current.origin.baselineSource !== undefined &&
        newName === current.name &&
        newSource === current.origin.baselineSource &&
        updatedScript.description === current.description;
      updatedScript.origin = {
        ...current.origin,
        isModified: matchesBaseline ? false : (
          newName !== current.name || newSource !== current.source || updatedScript.description !== current.description
            ? true
            : current.origin.isModified
        ),
      };
    }

    if (newName !== current.name || newSource !== current.source) {
      // Armed handlers contain parsed ASTs, so edited scripts must be explicitly re-armed.
      useEventStore.getState().disarmScript(current.name);
    }

    const updatedList = [...existing];
    updatedList[scriptIndex] = updatedScript;
    saveStoredScripts(updatedList);
    set({ scripts: updatedList });
    return { success: true, script: updatedScript };
  },

  deleteScript: (idOrName: string) => {
    const existing = get().scripts;
    const target = existing.find(
      (s) => s.id === idOrName || s.name.toLowerCase() === idOrName.trim().toLowerCase()
    );
    if (!target) {
      return { success: false, error: `Script "${idOrName}" not found.` };
    }

    useEventStore.getState().disarmScript(target.name);
    const updated = existing.filter((s) => s.id !== target.id);
    saveStoredScripts(updated);
    set({ scripts: updated });
    return { success: true };
  },

  validateScript: (source: string) => {
    return validateScriptSource(source);
  },

  installExamples: () => {
    const existing = get().scripts;
    let installedCount = 0;
    const updated = [...existing];

    for (const example of DEFAULT_SAMPLE_SCRIPTS) {
      const exists = updated.some((s) => s.name.toLowerCase() === example.name.toLowerCase());
      if (!exists) {
        updated.push({
          ...example,
          id: `script-${Date.now()}-${Math.random().toString(36).slice(2, 7)}`,
          updatedAt: new Date().toISOString(),
        });
        installedCount++;
      }
    }

    if (installedCount > 0) {
      saveStoredScripts(updated);
      set({ scripts: updated });
    }
    return { installedCount };
  },

  updateSettings: (newSettings) => {
    const current = get().settings;
    const updated: ScriptSettings = {
      ...current,
      ...newSettings,
      commandDelayMs:
        newSettings.commandDelayMs !== undefined
          ? Math.min(
              SCRIPT_LIMITS.MAX_COMMAND_DELAY_MS,
              Math.max(SCRIPT_LIMITS.MIN_COMMAND_DELAY_MS, newSettings.commandDelayMs)
            )
          : current.commandDelayMs,
    };
    saveStoredSettings(updated);
    set({ settings: updated });
  },

  exportScripts: (id?: string) => {
    const { scripts } = get();
    if (id) {
      const script = scripts.find((s) => s.id === id);
      if (!script) return '{}';
      return JSON.stringify(
        {
          name: script.name,
          description: script.description,
          source: script.source,
        },
        null,
        2
      );
    }
    const exportData = scripts.map((s) => ({
      name: s.name,
      description: s.description,
      source: s.source,
    }));
    return JSON.stringify(exportData, null, 2);
  },

  importScripts: (jsonStr: string) => {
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
        errors.push(`Item ${i + 1}: Invalid script object format.`);
        continue;
      }
      const rawItem = item as Record<string, unknown>;
      const name = typeof rawItem.name === 'string' ? rawItem.name : '';
      const description = typeof rawItem.description === 'string' ? rawItem.description : undefined;
      const source = typeof rawItem.source === 'string' ? rawItem.source : '';

      if (!name) {
        errors.push(`Item ${i + 1}: Missing name.`);
        continue;
      }
      if (!source) {
        errors.push(`Item ${i + 1} ("${name}"): Missing source code.`);
        continue;
      }

      const res = get().createScript({ name, description, source });
      if (res.success) {
        imported++;
      } else {
        errors.push(`Script "${name}": ${res.error}`);
      }
    }

    return { imported, errors };
  },

  getScriptsByPackage: (packageName: string) => {
    return get().scripts.filter((s) => s.origin?.packageName === packageName);
  },

  setScriptOrigin: (id: string, origin: PackageOrigin) => {
    const current = get().scripts;
    const index = current.findIndex((script) => script.id === id);
    if (index === -1) return false;
    const updated = [...current];
    updated[index] = { ...updated[index], origin };
    saveStoredScripts(updated);
    set({ scripts: updated });
    return true;
  },

  replaceScripts: (scripts: SwarmScript[]) => {
    saveStoredScripts(scripts);
    set({ scripts });
  },

  detachScriptOrigin: (id: string) => {
    get().setScriptOrigin(id, { type: 'LOCAL' });
  },

  saveAsLocalCopy: (id: string, newName: string) => {
    const script = get().scripts.find((s) => s.id === id);
    if (!script) return { success: false, error: 'Script not found' };
    return get().createScript({
      name: newName,
      description: script.description ? `${script.description} (Local Fork)` : '(Local Fork)',
      source: script.source,
    });
  },

  reset: () => {
    saveStoredScripts(DEFAULT_SAMPLE_SCRIPTS);
    saveStoredSettings(DEFAULT_SCRIPT_SETTINGS);
    set({
      scripts: [...DEFAULT_SAMPLE_SCRIPTS],
      settings: { ...DEFAULT_SCRIPT_SETTINGS },
    });
  },
}));
