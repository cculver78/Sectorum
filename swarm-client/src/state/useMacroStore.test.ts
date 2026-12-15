import { describe, it, expect, beforeEach } from 'vitest';
import {
  useMacroStore,
  validateMacroName,
  validateMacroCommands,
  normalizeCommandLine,
  MACRO_STORAGE_KEY,
  MAX_MACRO_COMMANDS,
} from './useMacroStore';

describe('useMacroStore', () => {
  beforeEach(() => {
    localStorage.clear();
    useMacroStore.getState().reset();
  });

  describe('Macro Storage & CRUD', () => {
    it('creates a new macro and persists to localStorage', () => {
      const res = useMacroStore.getState().createMacro({
        name: 'PATROL',
        description: 'Patrol sector borders',
        commands: ['scan', 'sector'],
      });

      expect(res.success).toBe(true);
      expect(res.macro?.name).toBe('PATROL');
      expect(res.macro?.commands).toEqual(['scan', 'sector']);

      // Check in-store
      const macro = useMacroStore.getState().getMacroByName('patrol');
      expect(macro).toBeDefined();
      expect(macro?.name).toBe('PATROL');

      // Check localStorage persistence
      const stored = JSON.parse(localStorage.getItem(MACRO_STORAGE_KEY) || '[]');
      const foundInStorage = stored.find((m: { name: string }) => m.name === 'PATROL');
      expect(foundInStorage).toBeDefined();
      expect(foundInStorage.commands).toEqual(['scan', 'sector']);
    });

    it('edits an existing macro', () => {
      const createRes = useMacroStore.getState().createMacro({
        name: 'EXPLORE',
        commands: ['scan'],
      });
      expect(createRes.success).toBe(true);
      const id = createRes.macro!.id;

      const editRes = useMacroStore.getState().updateMacro(id, {
        name: 'EXPLORE_DEEP',
        description: 'Deep exploration',
        commands: ['scan', 'ships'],
      });

      expect(editRes.success).toBe(true);
      expect(editRes.macro?.name).toBe('EXPLORE_DEEP');
      expect(editRes.macro?.description).toBe('Deep exploration');
      expect(editRes.macro?.commands).toEqual(['scan', 'ships']);

      const updated = useMacroStore.getState().getMacroByName('explore_deep');
      expect(updated).toBeDefined();
      expect(useMacroStore.getState().getMacroByName('explore')).toBeUndefined();
    });

    it('deletes a macro by id or name', () => {
      useMacroStore.getState().createMacro({
        name: 'TO_DELETE',
        commands: ['status'],
      });
      expect(useMacroStore.getState().getMacroByName('TO_DELETE')).toBeDefined();

      const delRes = useMacroStore.getState().deleteMacro('TO_DELETE');
      expect(delRes.success).toBe(true);
      expect(useMacroStore.getState().getMacroByName('TO_DELETE')).toBeUndefined();
    });

    it('rejects duplicate macro names (case-insensitive)', () => {
      const first = useMacroStore.getState().createMacro({
        name: 'trade_run',
        commands: ['dock', 'undock'],
      });
      expect(first.success).toBe(true);

      const duplicate = useMacroStore.getState().createMacro({
        name: 'TRADE_RUN',
        commands: ['dock'],
      });
      expect(duplicate.success).toBe(false);
      expect(duplicate.error).toContain('already exists');
    });

    it('rejects macro names conflicting with built-in commands or reserved keywords', () => {
      const resWarp = useMacroStore.getState().createMacro({
        name: 'warp',
        commands: ['sector'],
      });
      expect(resWarp.success).toBe(false);
      expect(resWarp.error).toContain('conflicts with a built-in command or keyword');

      const resIf = useMacroStore.getState().createMacro({
        name: 'if',
        commands: ['sector'],
      });
      expect(resIf.success).toBe(false);
      expect(resIf.error).toContain('conflicts with a built-in command or keyword');

      const resStop = useMacroStore.getState().createMacro({
        name: 'stop',
        commands: ['sector'],
      });
      expect(resStop.success).toBe(false);
    });

    it('rejects invalid macro names', () => {
      const resEmpty = validateMacroName('', []);
      expect(resEmpty).toBe('Macro name is required.');

      const resLong = validateMacroName('a'.repeat(33), []);
      expect(resLong).toContain('cannot exceed 32 characters');

      const resSpecial = validateMacroName('bad name!', []);
      expect(resSpecial).toContain('can only contain letters, numbers, underscores, and hyphens');
    });

    it('exports and imports macros via JSON', () => {
      const jsonStr = useMacroStore.getState().exportMacros();
      expect(jsonStr).toContain('SCOUT');

      const singleJson = JSON.stringify({
        name: 'CUSTOM_IMPORT',
        description: 'Imported test macro',
        commands: ['status', 'inventory'],
      });

      const importRes = useMacroStore.getState().importMacros(singleJson);
      expect(importRes.imported).toBe(1);
      expect(importRes.errors).toHaveLength(0);

      const imported = useMacroStore.getState().getMacroByName('CUSTOM_IMPORT');
      expect(imported).toBeDefined();
      expect(imported?.commands).toEqual(['status', 'inventory']);
    });
    it('guards against editing or deleting a currently running macro', () => {
      useMacroStore.getState().createMacro({
        name: 'RUNNING_MACRO',
        commands: ['scan'],
      });
      const macro = useMacroStore.getState().getMacroByName('RUNNING_MACRO')!;

      useMacroStore.getState().setExecutionState({
        isRunning: true,
        activeMacroName: 'RUNNING_MACRO',
        currentStep: 1,
        totalSteps: 1,
      });

      const editRes = useMacroStore.getState().updateMacro(macro.id, { description: 'New description' });
      expect(editRes.success).toBe(false);
      expect(editRes.error).toContain('Cannot edit a macro while it is currently running');

      const delRes = useMacroStore.getState().deleteMacro('RUNNING_MACRO');
      expect(delRes.success).toBe(false);
      expect(delRes.error).toContain('Cannot delete a macro while it is currently running');
    });
  });

  describe('Macro Validation', () => {
    it('accepts valid commands including trading', () => {
      const res = validateMacroCommands(['dock', 'buy fuel max', 'sell organics 10', 'undock', 'status']);
      expect(res.valid).toBe(true);
      expect(res.normalizedCommands).toEqual(['dock', 'buy fuel max', 'sell organics 10', 'undock', 'status']);
    });

    it('rejects unknown commands with line number', () => {
      const res = validateMacroCommands(['dock', 'teleport 99', 'undock']);
      expect(res.valid).toBe(false);
      expect(res.errorLine).toBe(2);
      expect(res.error).toContain('Unknown command "teleport"');
    });

    it('rejects macro-disallowed commands such as PvP combat and console management', () => {
      const resAttack = validateMacroCommands(['dock', 'attack 55']);
      expect(resAttack.valid).toBe(false);
      expect(resAttack.errorLine).toBe(2);
      expect(resAttack.error).toContain('ATTACK is not permitted in macros');

      const resRaid = validateMacroCommands(['raid 55']);
      expect(resRaid.valid).toBe(false);
      expect(resRaid.error).toContain('RAID is not permitted in macros');

      const resRun = validateMacroCommands(['run refuel']);
      expect(resRun.valid).toBe(false);
      expect(resRun.error).toContain('RUN is not permitted in macros');

      const resAlias = validateMacroCommands(['alias w warp']);
      expect(resAlias.valid).toBe(false);
      expect(resAlias.error).toContain('ALIAS is not permitted in macros');

      const resHelp = validateMacroCommands(['help']);
      expect(resHelp.valid).toBe(false);
      expect(resHelp.error).toContain('HELP is not permitted in macros');
    });

    it('enforces command count limit (1 to 50)', () => {
      const emptyRes = validateMacroCommands([]);
      expect(emptyRes.valid).toBe(false);
      expect(emptyRes.error).toContain('at least 1 command');

      const whitespaceOnly = validateMacroCommands(['   ', '']);
      expect(whitespaceOnly.valid).toBe(false);

      const commandsOverLimit = Array.from({ length: MAX_MACRO_COMMANDS + 1 }, () => 'status');
      const overRes = validateMacroCommands(commandsOverLimit);
      expect(overRes.valid).toBe(false);
      expect(overRes.error).toContain('cannot exceed 50 commands');
    });

    it('rejects invalid command arguments', () => {
      const resWarpMissing = validateMacroCommands(['warp']);
      expect(resWarpMissing.valid).toBe(false);
      expect(resWarpMissing.error).toContain('Usage: warp <sectorId>');

      const resWarpAlpha = validateMacroCommands(['warp abc']);
      expect(resWarpAlpha.valid).toBe(false);
      expect(resWarpAlpha.error).toContain('Invalid sector number');

      const resBuyMissing = validateMacroCommands(['buy fuel']);
      expect(resBuyMissing.valid).toBe(false);
      expect(resBuyMissing.error).toContain('Usage: buy <fuel|organics|equipment> <quantity|max>');

      const resBuyBadCommodity = validateMacroCommands(['buy missiles 10']);
      expect(resBuyBadCommodity.valid).toBe(false);
      expect(resBuyBadCommodity.error).toContain('Invalid commodity "missiles"');
    });
  });

  describe('Alias Normalization', () => {
    it('normalizes aliases at creation time', () => {
      const customAliases = { w: 'warp', d: 'dock', b: 'buy' };
      const normalized = normalizeCommandLine('w 42', customAliases);
      expect(normalized).toBe('warp 42');

      const validation = validateMacroCommands(['w 42', 'd', 'b fuel max'], customAliases);
      expect(validation.valid).toBe(true);
      expect(validation.normalizedCommands).toEqual(['warp 42', 'dock', 'buy fuel max']);
    });

    it('preserves normalized commands even if alias definition changes later', () => {
      localStorage.setItem('swarm_cmd_aliases', JSON.stringify({ w: 'warp' }));

      const res = useMacroStore.getState().createMacro({
        name: 'WARP_RUN',
        commands: ['w 55'],
      });
      expect(res.success).toBe(true);
      expect(res.macro?.commands).toEqual(['warp 55']);

      // Change alias later
      localStorage.setItem('swarm_cmd_aliases', JSON.stringify({ w: 'warpto' }));

      // The saved macro still has the canonical command 'warp 55'
      const saved = useMacroStore.getState().getMacroByName('WARP_RUN');
      expect(saved?.commands).toEqual(['warp 55']);
    });
  });
});

