import { create } from 'zustand';
import { InstalledPackage, PackageModuleFile, PackageOrigin, PackageScriptFile, PackageTemplateFile } from '../packages/packageTypes';
import { QuarantinedPackage } from '../packages/PackageParser';
import { MAX_SCRIPT_NAME_LENGTH, SwarmScript, useScriptStore } from './useScriptStore';
import { useModuleStore } from './useModuleStore';
import { useDebuggerStore } from './useDebuggerStore';
import { useEventStore } from './useEventStore';
import { PackageDependencyAnalyzer } from '../packages/PackageDependencyAnalyzer';
import { Parser } from '../scripting/Parser';

export const PACKAGE_STORAGE_KEY = 'sectorum.swarm.packages';

interface PackageCreatorState {
  isOpen: boolean;
  manifestForm: {
    name: string;
    displayName: string;
    version: string;
    author: string;
    description: string;
    minimumSwarmVersion: string;
  };
  selectedScriptIds: string[];
  selectedModuleIds: string[];
}

export type PackageUpdateResolution = 'FORK' | 'OVERWRITE';

export interface PackageUpdateConflict {
  key: string;
  fileType: 'SCRIPT' | 'MODULE';
  currentId: string;
  packageFileId: string;
  name: string;
  currentSource: string;
  incomingSource?: string;
}

const initialPackageCreatorState: PackageCreatorState = {
  isOpen: false,
  manifestForm: {
    name: '',
    displayName: '',
    version: '1.0.0',
    author: '',
    description: '',
    minimumSwarmVersion: '2.1.0',
  },
  selectedScriptIds: [],
  selectedModuleIds: [],
};

interface PackageStoreState {
  packages: Record<string, InstalledPackage>;
  importingPackage: QuarantinedPackage | null;
  packageCreatorState: PackageCreatorState;

  loadPackages: () => void;
  installPackage: (quarantined: QuarantinedPackage, type?: 'LOCAL' | 'PACKAGE' | 'BUILT_IN') => Promise<{ success: boolean; error?: string }>;
  uninstallPackage: (packageName: string) => { success: boolean; error?: string };
  updatePackage: (quarantined: QuarantinedPackage, resolutions?: Record<string, PackageUpdateResolution>) => Promise<{ success: boolean; error?: string }>;
  getPackageUpdateConflicts: (quarantined: QuarantinedPackage) => PackageUpdateConflict[];
  stageImport: (quarantined: QuarantinedPackage) => void;
  cancelImport: () => void;

  openPackageCreator: () => void;
  closePackageCreator: () => void;
  updatePackageCreatorState: (updates: Partial<PackageCreatorState>) => void;
  getPackageTemplates: (packageName: string) => PackageTemplateFile[];
}

function loadStoredPackages(): Record<string, InstalledPackage> {
  try {
    const raw = localStorage.getItem(PACKAGE_STORAGE_KEY);
    if (!raw) return {};
    const parsed = JSON.parse(raw);
    if (typeof parsed !== 'object' || parsed === null || Array.isArray(parsed)) return {};

    const packages: Record<string, InstalledPackage> = {};
    for (const [name, value] of Object.entries(parsed)) {
      if (typeof value !== 'object' || value === null || Array.isArray(value)) continue;
      const candidate = value as Partial<InstalledPackage>;
      packages[name] = {
        ...candidate,
        templates: Array.isArray(candidate.templates)
          ? candidate.templates.filter((template): template is PackageTemplateFile => typeof template === 'object' && template !== null)
          : [],
      } as InstalledPackage;
    }
    return packages;
  } catch {
    return {};
  }
}

function saveStoredPackages(packages: Record<string, InstalledPackage>) {
  try {
    localStorage.setItem(PACKAGE_STORAGE_KEY, JSON.stringify(packages));
  } catch {
    // Ignore
  }
}

function isPackageOrigin(origin: PackageOrigin | undefined): boolean {
  return origin?.type === 'PACKAGE' || origin?.type === 'BUILT_IN';
}

function belongsToPackage(origin: PackageOrigin | undefined, packageName: string): boolean {
  return isPackageOrigin(origin) && origin?.packageName === packageName;
}

function isModifiedPackageFile(file: { source: string; origin?: PackageOrigin }): boolean {
  return Boolean(file.origin?.isModified) ||
    (file.origin?.baselineSource !== undefined && file.source !== file.origin.baselineSource);
}

function canAdoptBuiltinScript(
  file: SwarmScript | undefined,
  incoming: PackageScriptFile,
  type: 'LOCAL' | 'PACKAGE' | 'BUILT_IN',
): boolean {
  return type === 'BUILT_IN' &&
    !!file &&
    !file.origin &&
    file.isExample === true &&
    file.source === incoming.content;
}

function canAdoptBuiltinModule(
  file: { source: string; isExample?: boolean; origin?: PackageOrigin } | undefined,
  incoming: PackageModuleFile,
  type: 'LOCAL' | 'PACKAGE' | 'BUILT_IN',
): boolean {
  return type === 'BUILT_IN' &&
    !!file &&
    !file.origin &&
    file.isExample === true &&
    file.source === incoming.content;
}

function dependencyError(
  quarantined: QuarantinedPackage,
  installedPackages: Record<string, InstalledPackage>,
): string | undefined {
  if (!quarantined.isReady || !quarantined.isCompatible) {
    return 'Package is not ready for installation (contains fatal errors).';
  }

  const analysis = PackageDependencyAnalyzer.analyzeDependencies(quarantined.pkg.manifest, installedPackages);
  for (const [dependency, result] of Object.entries(analysis)) {
    if (result.status === 'MISSING' || result.status === 'INCOMPATIBLE_VERSION') {
      return `Unsatisfied dependency: ${dependency} (${result.requestedVersion})`;
    }
    if (result.status === 'CIRCULAR') {
      return `Circular dependency detected involving: ${result.blockingDependency || dependency}`;
    }
  }
  return undefined;
}

function orderPackageModules(quarantined: QuarantinedPackage): PackageModuleFile[] {
  const modules = quarantined.pkg.modules || [];
  const byName = new Map(modules.map((module) => [module.name.toLowerCase(), module]));
  const visiting = new Set<string>();
  const visited = new Set<string>();
  const ordered: PackageModuleFile[] = [];

  const visit = (module: PackageModuleFile): void => {
    const key = module.name.toLowerCase();
    if (visited.has(key) || visiting.has(key)) return;
    visiting.add(key);

    let program = quarantined.parsedPrograms.get(module.name);
    if (!program) {
      try {
        program = Parser.parseSource(module.content, module.name);
      } catch {
        program = undefined;
      }
    }
    for (const statement of program?.body || []) {
      if (statement.type === 'ImportStatement') {
        const imported = byName.get(statement.moduleName.toLowerCase());
        if (imported) visit(imported);
      }
    }

    visiting.delete(key);
    visited.add(key);
    ordered.push(module);
  };

  modules.forEach(visit);
  return ordered;
}

function uniqueForkName(name: string, fileType: 'SCRIPT' | 'MODULE', existingNames: Set<string>): string {
  const suffix = '_fork';
  const maxLength = fileType === 'SCRIPT' ? MAX_SCRIPT_NAME_LENGTH : Number.MAX_SAFE_INTEGER;
  const base = name.slice(0, Math.max(1, maxLength - suffix.length));
  let candidate = `${base}${suffix}`;
  let index = 2;
  while (existingNames.has(candidate.toLowerCase())) {
    const numberedSuffix = `${suffix}_${index}`;
    candidate = `${name.slice(0, Math.max(1, maxLength - numberedSuffix.length))}${numberedSuffix}`;
    index += 1;
  }
  return candidate;
}

export const usePackageStore = create<PackageStoreState>((set, get) => ({
  packages: loadStoredPackages(),
  importingPackage: null,
  packageCreatorState: { ...initialPackageCreatorState },

  loadPackages: () => {
    set({ packages: loadStoredPackages() });
  },

  installPackage: async (quarantined, type = 'PACKAGE') => {
    const pkg = quarantined.pkg;
    const manifest = pkg.manifest;
    const currentPackages = get().packages;
    const validationError = dependencyError(quarantined, currentPackages);
    if (validationError) return { success: false, error: validationError };
    if (currentPackages[manifest.name]) {
      return { success: false, error: `Package ${manifest.name} is already installed.` };
    }

    const scriptStore = useScriptStore.getState();
    const moduleStore = useModuleStore.getState();
    const packageScripts = pkg.scripts || [];
    const packageModules = pkg.modules || [];

    // Package installation must never claim or replace an existing local or
    // third-party file. The one exception is adopting the untouched example
    // files when the built-in utilities package is first installed.
    for (const script of packageScripts) {
      const existing = scriptStore.getScriptByName(script.name);
      if (existing && !canAdoptBuiltinScript(existing, script, type)) {
        return { success: false, error: `Name collision: Script "${script.name}" already exists.` };
      }
    }
    for (const module of packageModules) {
      const existing = moduleStore.getModuleByName(module.name);
      if (existing && !canAdoptBuiltinModule(existing, module, type)) {
        return { success: false, error: `Name collision: Module "${module.name}" already exists.` };
      }
    }

    const originalScripts = [...scriptStore.scripts];
    const originalModules = [...moduleStore.modules];
    const installedAt = Date.now();
    const installed: InstalledPackage = {
      manifest,
      installedAt,
      scripts: [],
      modules: [],
      templates: (pkg.templates || []).map((template) => ({ ...template })),
      integrity: pkg.integrity,
    };
    const baseOrigin: PackageOrigin = {
      type,
      packageName: manifest.name,
      packageVersion: manifest.version,
      installedAt,
      isModified: false,
      baselineHash: pkg.integrity?.digest,
    };

    const rollback = () => {
      useScriptStore.getState().replaceScripts(originalScripts);
      useModuleStore.getState().replaceModules(originalModules);
    };

    try {
      // Modules must be present before scripts are validated because scripts
      // may import modules from the same package.
      for (const module of orderPackageModules(quarantined)) {
        const existing = useModuleStore.getState().getModuleByName(module.name);
        const origin: PackageOrigin = { ...baseOrigin, fileId: module.id, baselineSource: module.content };
        if (canAdoptBuiltinModule(existing, module, type)) {
          if (!useModuleStore.getState().setModuleOrigin(existing!.id, origin)) {
            throw new Error(`Failed to adopt module ${module.name}.`);
          }
          installed.modules.push(existing!.id);
          continue;
        }

        const result = useModuleStore.getState().saveModule(module.name, module.content, module.description || '');
        if (!result.success || !result.id || !useModuleStore.getState().setModuleOrigin(result.id, origin)) {
          throw new Error(`Failed to install module ${module.name}: ${result.error || 'Unable to set package origin.'}`);
        }
        installed.modules.push(result.id);
      }

      for (const script of packageScripts) {
        const existing = useScriptStore.getState().getScriptByName(script.name);
        const origin: PackageOrigin = { ...baseOrigin, fileId: script.id, baselineSource: script.content };
        if (canAdoptBuiltinScript(existing, script, type)) {
          if (!useScriptStore.getState().setScriptOrigin(existing!.id, origin)) {
            throw new Error(`Failed to adopt script ${script.name}.`);
          }
          installed.scripts.push(existing!.id);
          continue;
        }

        const result = useScriptStore.getState().saveScript(script.name, script.content, script.description || '');
        if (!result.success || !result.id || !useScriptStore.getState().setScriptOrigin(result.id, origin)) {
          throw new Error(`Failed to install script ${script.name}: ${result.error || 'Unable to set package origin.'}`);
        }
        installed.scripts.push(result.id);
      }

      const updated = { ...get().packages, [manifest.name]: installed };
      saveStoredPackages(updated);
      set({ packages: updated, importingPackage: null });
      return { success: true };
    } catch (error) {
      rollback();
      return { success: false, error: error instanceof Error ? error.message : String(error) };
    }
  },

  getPackageUpdateConflicts: (quarantined) => {
    if (!quarantined.isReady || !quarantined.isCompatible || !quarantined.pkg?.manifest) return [];
    const manifest = quarantined.pkg.manifest;
    const current = get().packages[manifest.name];
    if (!current) return [];

    const incomingScripts = quarantined.pkg.scripts || [];
    const incomingModules = quarantined.pkg.modules || [];
    const conflicts: PackageUpdateConflict[] = [];

    for (const id of current.scripts) {
      const script = useScriptStore.getState().scripts.find((candidate) => candidate.id === id);
      if (!script || !belongsToPackage(script.origin, manifest.name) || !isModifiedPackageFile(script)) continue;
      const incoming = incomingScripts.find((candidate) =>
        candidate.id === script.origin?.fileId || candidate.name.toLowerCase() === script.name.toLowerCase());
      conflicts.push({
        key: `SCRIPT:${script.id}`,
        fileType: 'SCRIPT',
        currentId: script.id,
        packageFileId: incoming?.id || script.origin?.fileId || script.id,
        name: script.name,
        currentSource: script.source,
        incomingSource: incoming?.content,
      });
    }

    for (const id of current.modules) {
      const module = useModuleStore.getState().modules.find((candidate) => candidate.id === id);
      if (!module || !belongsToPackage(module.origin, manifest.name) || !isModifiedPackageFile(module)) continue;
      const incoming = incomingModules.find((candidate) =>
        candidate.id === module.origin?.fileId || candidate.name.toLowerCase() === module.name.toLowerCase());
      conflicts.push({
        key: `MODULE:${module.id}`,
        fileType: 'MODULE',
        currentId: module.id,
        packageFileId: incoming?.id || module.origin?.fileId || module.id,
        name: module.name,
        currentSource: module.source,
        incomingSource: incoming?.content,
      });
    }

    return conflicts;
  },

  updatePackage: async (quarantined, resolutions = {}) => {
    if (!quarantined.isReady || !quarantined.isCompatible || !quarantined.pkg?.manifest) {
      return { success: false, error: 'Package is not ready for installation (contains fatal errors).' };
    }
    const manifest = quarantined.pkg.manifest;
    const current = get().packages[manifest.name];
    if (!current) return get().installPackage(quarantined);

    const packagesWithoutCurrent = { ...get().packages };
    delete packagesWithoutCurrent[manifest.name];
    const validationError = dependencyError(quarantined, packagesWithoutCurrent);
    if (validationError) return { success: false, error: validationError };

    const originalScripts = [...useScriptStore.getState().scripts];
    const originalModules = [...useModuleStore.getState().modules];
    const originalPackages = { ...get().packages };
    const originalBreakpoints = { ...useDebuggerStore.getState().breakpoints };
    const originalEventState = useEventStore.getState();
    const conflicts = get().getPackageUpdateConflicts(quarantined);
    const conflictById = new Map(conflicts.map((conflict) => [conflict.currentId, conflict]));
    const originType = [...current.scripts, ...current.modules].map((id) =>
      useScriptStore.getState().scripts.find((script) => script.id === id)?.origin?.type ||
      useModuleStore.getState().modules.find((module) => module.id === id)?.origin?.type
    ).find((type): type is 'PACKAGE' | 'BUILT_IN' => type === 'PACKAGE' || type === 'BUILT_IN') || 'PACKAGE';

    const restore = () => {
      useScriptStore.getState().replaceScripts(originalScripts);
      useModuleStore.getState().replaceModules(originalModules);
      useDebuggerStore.setState({ breakpoints: originalBreakpoints });
      useEventStore.setState({
        armedHandlers: originalEventState.armedHandlers,
        armedScripts: originalEventState.armedScripts,
        eventLogs: originalEventState.eventLogs,
        isAutomationDisarmed: originalEventState.isAutomationDisarmed,
        isPaused: originalEventState.isPaused,
        sessionMutationCount: originalEventState.sessionMutationCount,
      });
      saveStoredPackages(originalPackages);
      set({ packages: originalPackages });
    };

    try {
      useDebuggerStore.getState().clearPackageBreakpoints(manifest.name);

      const scriptNames = new Set(useScriptStore.getState().scripts.map((script) => script.name.toLowerCase()));
      const moduleNames = new Set(useModuleStore.getState().modules.map((module) => module.name.toLowerCase()));

      for (const id of current.scripts) {
        const script = useScriptStore.getState().scripts.find((candidate) => candidate.id === id);
        if (!script || !belongsToPackage(script.origin, manifest.name)) continue;
        const conflict = conflictById.get(script.id);
        const resolution = conflict ? (resolutions[conflict.key] || 'FORK') : 'OVERWRITE';
        if (conflict && resolution === 'FORK' && conflict.incomingSource !== undefined) {
          const forkName = uniqueForkName(script.name, 'SCRIPT', scriptNames);
          const result = useScriptStore.getState().saveAsLocalCopy(script.id, forkName);
          if (!result.success) throw new Error(result.error || `Unable to fork script ${script.name}.`);
          scriptNames.add(result.script!.name.toLowerCase());
        } else if (conflict && resolution === 'FORK') {
          if (!useScriptStore.getState().setScriptOrigin(script.id, { type: 'LOCAL' })) {
            throw new Error(`Unable to preserve script ${script.name} as a local file.`);
          }
          continue;
        }
        useScriptStore.getState().deleteScript(script.id);
      }

      for (const id of current.modules) {
        const module = useModuleStore.getState().modules.find((candidate) => candidate.id === id);
        if (!module || !belongsToPackage(module.origin, manifest.name)) continue;
        const conflict = conflictById.get(module.id);
        const resolution = conflict ? (resolutions[conflict.key] || 'FORK') : 'OVERWRITE';
        if (conflict && resolution === 'FORK' && conflict.incomingSource !== undefined) {
          const forkName = uniqueForkName(module.name, 'MODULE', moduleNames);
          const result = useModuleStore.getState().saveAsLocalCopy(module.id, forkName);
          if (!result.success) throw new Error(result.error || `Unable to fork module ${module.name}.`);
          moduleNames.add(forkName.toLowerCase());
        } else if (conflict && resolution === 'FORK') {
          if (!useModuleStore.getState().setModuleOrigin(module.id, { type: 'LOCAL' })) {
            throw new Error(`Unable to preserve module ${module.name} as a local file.`);
          }
          continue;
        }
        useModuleStore.getState().deleteModule(module.id);
      }

      set({ packages: packagesWithoutCurrent });
      const result = await get().installPackage(quarantined, originType);
      if (!result.success) {
        restore();
        return result;
      }
      return result;
    } catch (error) {
      restore();
      return { success: false, error: error instanceof Error ? error.message : String(error) };
    }
  },

  uninstallPackage: (packageName) => {
    const current = get().packages[packageName];
    if (!current) return { success: false, error: 'Package not found.' };

    const dependents = PackageDependencyAnalyzer.getReverseDependencies(packageName, get().packages);
    if (dependents.length > 0) {
      return { success: false, error: `Cannot uninstall because it is required by: ${dependents.join(', ')}.` };
    }

    const isBuiltin = [...current.scripts, ...current.modules].some((id) => {
      const script = useScriptStore.getState().scripts.find((candidate) => candidate.id === id);
      const module = useModuleStore.getState().modules.find((candidate) => candidate.id === id);
      return script?.origin?.type === 'BUILT_IN' || module?.origin?.type === 'BUILT_IN';
    });
    if (isBuiltin) {
      return { success: false, error: 'Built-in packages cannot be uninstalled.' };
    }

    // Clear any active breakpoints set on package files
    useDebuggerStore.getState().clearPackageBreakpoints(packageName);

    // Delete associated package files
    for (const id of current.scripts) {
      const s = useScriptStore.getState().scripts.find(x => x.id === id);
      if (s && belongsToPackage(s.origin, packageName)) {
        if (!isModifiedPackageFile(s)) {
          useScriptStore.getState().deleteScript(id);
        } else {
          useScriptStore.getState().setScriptOrigin(id, { type: 'LOCAL' });
        }
      }
    }
    for (const id of current.modules) {
      const m = useModuleStore.getState().modules.find(x => x.id === id);
      if (m && belongsToPackage(m.origin, packageName)) {
        if (!isModifiedPackageFile(m)) {
          useModuleStore.getState().deleteModule(id);
        } else {
          useModuleStore.getState().setModuleOrigin(id, { type: 'LOCAL' });
        }
      }
    }

    const updatedPackages = { ...get().packages };
    delete updatedPackages[packageName];
    saveStoredPackages(updatedPackages);
    set({ packages: updatedPackages });

    return { success: true };
  },

  stageImport: (quarantined) => {
    set({ importingPackage: quarantined });
  },

  cancelImport: () => {
    set({ importingPackage: null });
  },

  openPackageCreator: () => {
    set({ packageCreatorState: { ...initialPackageCreatorState, isOpen: true } });
  },

  closePackageCreator: () => {
    set({ packageCreatorState: { ...initialPackageCreatorState } });
  },

  updatePackageCreatorState: (updates) => {
    set({ packageCreatorState: { ...get().packageCreatorState, ...updates } });
  },

  getPackageTemplates: (packageName) => {
    const pkg = get().packages[packageName];
    return pkg ? pkg.templates.map((template) => ({ ...template })) : [];
  }
}));
