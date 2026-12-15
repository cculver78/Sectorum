import { describe, it, expect, beforeEach } from 'vitest';
import { useScriptStore, SCRIPT_STORAGE_KEY } from './useScriptStore';
import { useEventStore } from './useEventStore';

describe('useScriptStore', () => {
  beforeEach(() => {
    localStorage.clear();
    useScriptStore.getState().reset();
    useEventStore.getState().reset();
  });

  it('initializes with default sample scripts on first load', () => {
    const scripts = useScriptStore.getState().scripts;
    expect(scripts.length).toBeGreaterThanOrEqual(4);
    expect(scripts.some((s) => s.name === 'AUTO_REFUEL')).toBe(true);
  });

  it('creates, reads, updates, and deletes custom scripts', () => {
    const store = useScriptStore.getState();

    // Create
    const createRes = store.createScript({
      name: 'CUSTOM_TEST',
      description: 'Test script',
      source: 'print "Hello test"',
    });
    expect(createRes.success).toBe(true);
    expect(createRes.script?.name).toBe('CUSTOM_TEST');

    // Update
    const updatedRes = store.updateScript(createRes.script!.id, {
      description: 'Updated description',
      source: 'print "Updated hello"',
    });
    expect(updatedRes.success).toBe(true);
    expect(updatedRes.script?.description).toBe('Updated description');

    // Delete
    const deleteRes = store.deleteScript(createRes.script!.id);
    expect(deleteRes.success).toBe(true);
    expect(store.getScriptByName('CUSTOM_TEST')).toBeUndefined();
  });

  it('persists deletions and does not re-inject deleted scripts on reload', () => {
    const store = useScriptStore.getState();
    const initialCount = store.scripts.length;

    // Delete AUTO_REFUEL
    store.deleteScript('AUTO_REFUEL');
    expect(useScriptStore.getState().getScriptByName('AUTO_REFUEL')).toBeUndefined();

    // Reload from storage
    useScriptStore.getState().loadScripts();
    expect(useScriptStore.getState().getScriptByName('AUTO_REFUEL')).toBeUndefined();
    expect(useScriptStore.getState().scripts.length).toBe(initialCount - 1);
  });

  it('restores default sample scripts when installExamples is invoked', () => {
    const store = useScriptStore.getState();
    store.deleteScript('AUTO_REFUEL');
    expect(store.getScriptByName('AUTO_REFUEL')).toBeUndefined();

    const res = store.installExamples();
    expect(res.installedCount).toBe(1);
    expect(useScriptStore.getState().getScriptByName('AUTO_REFUEL')).toBeDefined();
  });

  it('exports and imports scripts as JSON payload', () => {
    const store = useScriptStore.getState();
    const exportJson = store.exportScripts();
    expect(typeof exportJson).toBe('string');

    // Clear and import
    localStorage.setItem(SCRIPT_STORAGE_KEY, JSON.stringify([]));
    useScriptStore.getState().loadScripts();
    expect(useScriptStore.getState().scripts).toHaveLength(0);

    const importRes = useScriptStore.getState().importScripts(exportJson);
    expect(importRes.imported).toBeGreaterThanOrEqual(4);
    expect(importRes.errors).toHaveLength(0);
  });

  it('rejects invalid syntax when creating or updating scripts', () => {
    const store = useScriptStore.getState();
    const res = store.createScript({
      name: 'INVALID_SYNTAX',
      source: 'if true { unclosed',
    });
    expect(res.success).toBe(false);
    expect(res.error).toBeDefined();
  });

  it('disarms parsed handlers when an armed script is edited or deleted', () => {
    const store = useScriptStore.getState();
    const createRes = store.createScript({
      name: 'ARMED_EDIT',
      source: 'on sectorEntered { notify info "entered" }',
    });
    expect(createRes.success).toBe(true);

    useEventStore.getState().armScript('ARMED_EDIT', [{
      handlerId: 'ARMED_EDIT:sectorEntered',
      scriptName: 'ARMED_EDIT',
      eventName: 'sectorEntered',
      capability: 'AUTOMATION',
      cooldownMs: 1000,
      bodyAst: {},
    }]);
    expect(useEventStore.getState().armedScripts).toContain('ARMED_EDIT');

    store.updateScript(createRes.script!.id, { source: 'on sectorEntered { notify info "updated" }' });
    expect(useEventStore.getState().armedScripts).not.toContain('ARMED_EDIT');

    useEventStore.getState().armScript('ARMED_EDIT', [{
      handlerId: 'ARMED_EDIT:sectorEntered',
      scriptName: 'ARMED_EDIT',
      eventName: 'sectorEntered',
      capability: 'AUTOMATION',
      cooldownMs: 1000,
      bodyAst: {},
    }]);
    store.deleteScript(createRes.script!.id);
    expect(useEventStore.getState().armedScripts).not.toContain('ARMED_EDIT');
  });
});
