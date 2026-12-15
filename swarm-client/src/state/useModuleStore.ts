import { create } from 'zustand';
import { Parser, ParserError } from '../scripting/Parser';
import { ScriptValidator } from '../scripting/ScriptValidator';
import { PackageOrigin } from '../packages/packageTypes';

export interface SwarmModule {
  id: string;
  name: string;
  description: string;
  source: string;
  createdAt: number;
  updatedAt: number;
  isExample?: boolean;
  origin?: PackageOrigin;
}

const MODULES_STORAGE_KEY = 'sectorum.swarm.modules';

export const DEFAULT_MODULES: SwarmModule[] = [
  {
    id: 'mod_trade_utils',
    name: 'trade-utils',
    description: 'Trading helpers for margin calculations and profit estimates.',
    isExample: true,
    createdAt: 1700000000000,
    updatedAt: 1700000000000,
    source: `# trade-utils module
# Common routines for profit and margin evaluation

function calculateMargin(cost, price) {
  return price - cost
}

function estimateProfit(cost, price, quantity) {
  let margin = price - cost
  return margin * quantity
}

function isProfitable(cost, price) {
  return price > cost
}
`,
  },
  {
    id: 'mod_nav_utils',
    name: 'nav-utils',
    description: 'Navigation and routing utility functions.',
    isExample: true,
    createdAt: 1700000000000,
    updatedAt: 1700000000000,
    source: `# nav-utils module
# Navigation helpers and turn calculations

function turnsNeeded(distance) {
  return distance
}

function canReach(distance, currentTurns) {
  return currentTurns >= distance
}

function isDirectWarp(targetSector) {
  for neighbor in warps() {
    if neighbor == targetSector {
      return true
    }
  }
  return false
}
`,
  },
  {
    id: 'mod_cargo_utils',
    name: 'cargo-utils',
    description: 'Cargo hold, fuel thresholds, and resource allocation.',
    isExample: true,
    createdAt: 1700000000000,
    updatedAt: 1700000000000,
    source: `# cargo-utils module
# Commodity inventory and capacity checks

function hasFreeHolds(required) {
  let free = freeHolds()
  return free >= required
}

function isFuelLow(minThreshold) {
  let currentFuel = cargo("fuel")
  return currentFuel < minThreshold
}
`,
  },
];

function loadStoredModules(): SwarmModule[] {
  if (typeof window === 'undefined' || !window.localStorage) {
    return [...DEFAULT_MODULES];
  }
  try {
    const raw = localStorage.getItem(MODULES_STORAGE_KEY);
    if (!raw) {
      localStorage.setItem(MODULES_STORAGE_KEY, JSON.stringify(DEFAULT_MODULES));
      return [...DEFAULT_MODULES];
    }
    const parsed = JSON.parse(raw);
    if (Array.isArray(parsed) && parsed.length > 0) {
      return parsed;
    }
    return [...DEFAULT_MODULES];
  } catch {
    return [...DEFAULT_MODULES];
  }
}

function persistModules(modules: SwarmModule[]): void {
  if (typeof window === 'undefined' || !window.localStorage) return;
  try {
    localStorage.setItem(MODULES_STORAGE_KEY, JSON.stringify(modules));
  } catch {
    // Ignore localStorage write failures
  }
}

function validateModuleSource(source: string, name: string, modules: SwarmModule[]): string | null {
  try {
    const program = Parser.parseSource(source, name);
    const result = ScriptValidator.validate(program, {
      isModule: true,
      moduleResolver: (moduleName) => {
        const module = modules.find((candidate) => candidate.name.toLowerCase() === moduleName.toLowerCase());
        return module ? Parser.parseSource(module.source, module.name) : null;
      },
    });
    return result.valid ? null : result.error || 'Module validation failed.';
  } catch (error) {
    return error instanceof ParserError || error instanceof Error ? error.message : String(error);
  }
}

interface ModuleStoreState {
  modules: SwarmModule[];
  saveModule: (name: string, source: string, description?: string, existingId?: string) => { success: boolean; id?: string; error?: string };
  deleteModule: (id: string) => void;
  getModuleByName: (name: string) => SwarmModule | undefined;
  getModuleById: (id: string) => SwarmModule | undefined;
  getModulesByPackage: (packageName: string) => SwarmModule[];
  setModuleOrigin: (id: string, origin: PackageOrigin) => boolean;
  replaceModules: (modules: SwarmModule[]) => void;
  detachModuleOrigin: (id: string) => void;
  saveAsLocalCopy: (id: string, newName: string) => { success: boolean; id?: string; error?: string };
  exportModulesJson: () => string;
  importModulesJson: (json: string) => { success: boolean; importedCount: number; error?: string };
  resetToDefaults: () => void;
}

export const useModuleStore = create<ModuleStoreState>((set, get) => ({
  modules: loadStoredModules(),

  saveModule: (name: string, source: string, description = '', existingId?: string) => {
    const cleanName = name.trim();
    if (!cleanName) {
      return { success: false, error: 'Module name cannot be empty.' };
    }
    if (!/^[a-zA-Z0-9_-]+$/.test(cleanName)) {
      return { success: false, error: 'Module name may only contain alphanumeric characters, hyphens, and underscores.' };
    }

    const currentModules = get().modules;
    const sourceError = validateModuleSource(source, cleanName, currentModules);
    if (sourceError) {
      return { success: false, error: sourceError };
    }
    const existingIndex = existingId
      ? currentModules.findIndex((m) => m.id === existingId)
      : currentModules.findIndex((m) => m.name.toLowerCase() === cleanName.toLowerCase());

    const now = Date.now();
    let updatedModules: SwarmModule[];
    let moduleId = existingId;

    if (existingIndex >= 0) {
      const existing = currentModules[existingIndex];
      // Check duplicate name collision with another module
      const duplicate = currentModules.find(
        (m, idx) => idx !== existingIndex && m.name.toLowerCase() === cleanName.toLowerCase(),
      );
      if (duplicate) {
        return { success: false, error: `A module named "${cleanName}" already exists.` };
      }

      moduleId = existing.id;
      const updated: SwarmModule = {
        ...existing,
        name: cleanName,
        source,
        description: description || existing.description,
        updatedAt: now,
      };
      if (existing.origin && existing.origin.type !== 'LOCAL') {
        const matchesBaseline = existing.origin.baselineSource !== undefined &&
          updated.name === existing.name &&
          updated.source === existing.origin.baselineSource &&
          updated.description === existing.description;
        updated.origin = {
          ...existing.origin,
          isModified: matchesBaseline ? false : (
            updated.name !== existing.name || updated.source !== existing.source || updated.description !== existing.description
              ? true
              : existing.origin.isModified
          ),
        };
      }
      updatedModules = [...currentModules];
      updatedModules[existingIndex] = updated;
    } else {
      const duplicate = currentModules.find((m) => m.name.toLowerCase() === cleanName.toLowerCase());
      if (duplicate) {
        return { success: false, error: `A module named "${cleanName}" already exists.` };
      }

      moduleId = `mod_${cleanName}_${now}`;
      const created: SwarmModule = {
        id: moduleId,
        name: cleanName,
        description,
        source,
        createdAt: now,
        updatedAt: now,
      };
      updatedModules = [...currentModules, created];
    }

    persistModules(updatedModules);
    set({ modules: updatedModules });
    return { success: true, id: moduleId };
  },

  deleteModule: (id: string) => {
    const current = get().modules;
    const filtered = current.filter((m) => m.id !== id);
    persistModules(filtered);
    set({ modules: filtered });
  },

  getModuleByName: (name: string) => {
    const clean = name.trim().toLowerCase();
    return get().modules.find((m) => m.name.toLowerCase() === clean);
  },

  getModuleById: (id: string) => {
    return get().modules.find((m) => m.id === id);
  },

  getModulesByPackage: (packageName: string) => {
    return get().modules.filter((m) => m.origin?.packageName === packageName);
  },

  setModuleOrigin: (id: string, origin: PackageOrigin) => {
    const current = get().modules;
    const index = current.findIndex((module) => module.id === id);
    if (index === -1) return false;
    const updated = [...current];
    updated[index] = { ...updated[index], origin };
    persistModules(updated);
    set({ modules: updated });
    return true;
  },

  replaceModules: (modules: SwarmModule[]) => {
    persistModules(modules);
    set({ modules });
  },

  detachModuleOrigin: (id: string) => {
    get().setModuleOrigin(id, { type: 'LOCAL' });
  },

  saveAsLocalCopy: (id: string, newName: string) => {
    const module = get().modules.find((m) => m.id === id);
    if (!module) return { success: false, error: 'Module not found' };
    return get().saveModule(
      newName,
      module.source,
      module.description ? `${module.description} (Local Fork)` : '(Local Fork)'
    );
  },

  exportModulesJson: () => {
    return JSON.stringify(get().modules, null, 2);
  },

  importModulesJson: (rawJson: string) => {
    try {
      const parsed = JSON.parse(rawJson);
      if (!Array.isArray(parsed)) {
        return { success: false, importedCount: 0, error: 'Module import must be a JSON array.' };
      }

      const validList: SwarmModule[] = [];
      for (const item of parsed) {
        if (typeof item === 'object' && item !== null && item.name && typeof item.source === 'string') {
          validList.push({
            id: item.id || `mod_${item.name}_${Date.now()}`,
            name: String(item.name).trim(),
            description: item.description || '',
            source: item.source,
            createdAt: item.createdAt || Date.now(),
            updatedAt: Date.now(),
            isExample: Boolean(item.isExample),
          });
        }
      }

      if (validList.length === 0) {
        return { success: false, importedCount: 0, error: 'No valid module records found in JSON.' };
      }

      const current = get().modules;
      const candidates = [...current, ...validList];
      for (const module of validList) {
        const sourceError = validateModuleSource(module.source, module.name, candidates);
        if (sourceError) {
          return { success: false, importedCount: 0, error: `Module "${module.name}" is invalid: ${sourceError}` };
        }
      }
      const mergedMap = new Map<string, SwarmModule>();
      for (const m of current) mergedMap.set(m.name.toLowerCase(), m);
      for (const m of validList) mergedMap.set(m.name.toLowerCase(), m);

      const merged = Array.from(mergedMap.values());
      persistModules(merged);
      set({ modules: merged });
      return { success: true, importedCount: validList.length };
    } catch (e) {
      return { success: false, importedCount: 0, error: `Invalid JSON format: ${e instanceof Error ? e.message : String(e)}` };
    }
  },

  resetToDefaults: () => {
    persistModules(DEFAULT_MODULES);
    set({ modules: [...DEFAULT_MODULES] });
  },
}));
