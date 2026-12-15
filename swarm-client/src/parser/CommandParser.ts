import { SectorumApiError } from '../api/client';
import { ProtocolCodes } from '../api/protocolCodes';
import { useSessionStore } from '../state/useSessionStore';
import { useMacroStore } from '../state/useMacroStore';
import { useScriptStore, extractScriptHandlers } from '../state/useScriptStore';
import { useModuleStore } from '../state/useModuleStore';
import { useEventStore } from '../state/useEventStore';
import { useAutomationStore } from '../state/useAutomationStore';
import { usePackageStore } from '../state/usePackageStore';
import { signPackage } from '../packages/PackageIntegrity';
import {
  loadWindowLayouts,
  exportWindowLayoutsJson,
  importWindowLayoutsJson,
  createShareableLayoutUrl,
  createDefaultWindowLayouts,
  createWideConsoleWindowLayouts,
  createCompactWindowLayouts,
  applyLayoutGlobally,
  type WindowLayouts,
} from '../state/useWindowLayout';
import { MacroExecutor } from '../automation/MacroExecutor';
import { ScriptExecutor } from '../automation/ScriptExecutor';
import { EconomicJobRunner } from '../trade/EconomicJobRunner';
import {
  getCommandDefinition,
  getAliases,
} from './commandRegistry';
import { ExecutionContext } from './commandTypes';

export class CommandParser {
  static async execute(
    commandText: string,
    context: ExecutionContext = { source: 'MANUAL', client: 'SWARM' }
  ): Promise<string> {
    const trimmed = commandText.trim();
    if (!trimmed) return '';

    const args = trimmed.split(/\s+/);
    const rawCmd = args[0].toLowerCase();

    // 1. Alias Resolution
    const aliases = getAliases();
    if (aliases[rawCmd]) {
      const aliasTarget = aliases[rawCmd];
      const rest = args.slice(1).join(' ');
      const resolvedString = rest ? `${aliasTarget} ${rest}` : aliasTarget;
      return CommandParser.execute(resolvedString, context);
    }

    const resolvedCmd = rawCmd;
    const { activeGalaxyId } = useSessionStore.getState();

    // 2. Concurrency checks for manual commands while automation is running
    const isMacroRunning = MacroExecutor.isRunning();
    const isScriptRunning = ScriptExecutor.isRunning();
    const isJobRunning = EconomicJobRunner.isRunning();
    const activeAutomationType = useAutomationStore.getState().activeType;
    const isEventRunning = activeAutomationType === 'EVENT';
    const isAutomationRunning = isMacroRunning || isScriptRunning || isJobRunning || activeAutomationType !== 'NONE';

    if (isAutomationRunning && context.source === 'MANUAL') {
      // Allowed while running: stop / trade stop / job stop / macro stop / script stop
      const isStopCmd =
        resolvedCmd === 'stop' ||
        (resolvedCmd === 'trade' && args[1]?.toLowerCase() === 'stop') ||
        (resolvedCmd === 'job' && args[1]?.toLowerCase() === 'stop') ||
        (resolvedCmd === 'macro' && args[1]?.toLowerCase() === 'stop') ||
        (resolvedCmd === 'script' && args[1]?.toLowerCase() === 'stop') ||
        (resolvedCmd === 'events' && args[1]?.toLowerCase() === 'pause') ||
        (resolvedCmd === 'script' && args[1]?.toLowerCase() === 'disarm');

      if (!isStopCmd) {
        if (
          resolvedCmd === 'run' ||
          resolvedCmd === 'trade' ||
          (resolvedCmd === 'macro' && args[1]?.toLowerCase() === 'run') ||
          (resolvedCmd === 'script' && args[1]?.toLowerCase() === 'run')
        ) {
          const typeLabel = isScriptRunning || activeAutomationType === 'SCRIPT' ? 'script' : isMacroRunning ? 'macro' : isJobRunning || activeAutomationType === 'JOB' ? 'trade job' : 'event';
          return `A ${typeLabel} is already running. Please stop it before starting another.`;
        }

        if (
          resolvedCmd === 'macro' &&
          (args[1]?.toLowerCase() === 'delete' ||
            args[1]?.toLowerCase() === 'create' ||
            args[1]?.toLowerCase() === 'define')
        ) {
          const targetName = args[2]?.toLowerCase();
          if (targetName && targetName === MacroExecutor.getActiveMacroName()?.toLowerCase()) {
            return 'Cannot modify or delete a macro while it is currently running.';
          }
        }

        if (
          resolvedCmd === 'script' &&
          (args[1]?.toLowerCase() === 'delete' || args[1]?.toLowerCase() === 'edit')
        ) {
          const targetName = args[2]?.toLowerCase();
          if (targetName && targetName === ScriptExecutor.getActiveScriptName()?.toLowerCase()) {
            return 'Cannot modify or delete a script while it is currently running.';
          }
          if (isEventRunning && targetName && targetName === useAutomationStore.getState().activeName?.toLowerCase()) {
            return 'Cannot modify or delete an event script while its handler is currently running.';
          }
        }

        const cmdDef = getCommandDefinition(resolvedCmd);
        if (cmdDef?.changesGameState) {
          const typeLabel = isScriptRunning || activeAutomationType === 'SCRIPT' ? 'script' : isMacroRunning ? 'macro' : isJobRunning || activeAutomationType === 'JOB' ? 'trade job' : 'event';
          return `A ${typeLabel} is currently running. Stop the ${typeLabel} before issuing another gameplay action.`;
        }
      }
    }

    try {
      // 3. Stop command handling
      if (
        resolvedCmd === 'stop' ||
        (resolvedCmd === 'trade' && args[1]?.toLowerCase() === 'stop') ||
        (resolvedCmd === 'job' && args[1]?.toLowerCase() === 'stop')
      ) {
        const isTradeStop = resolvedCmd === 'trade' || resolvedCmd === 'job';
        if (resolvedCmd === 'job') {
          if (args.length > 3) return 'Usage: job stop [id]';
          if (args[2] !== undefined && !/^\d+$/.test(args[2])) {
            return 'ERROR: Job id must be a positive integer.';
          }
          if (args[2] !== undefined && (!Number.isSafeInteger(Number(args[2])) || Number(args[2]) <= 0)) {
            return 'ERROR: Job id must be a positive integer.';
          }
        }
        if (isJobRunning || useAutomationStore.getState().activeType === 'JOB') {
          if (resolvedCmd === 'job' && args[2] !== undefined) {
            const activeJob = EconomicJobRunner.getActiveJob();
            if (activeJob && activeJob.jobId !== Number(args[2])) {
              return `JOB: Job #${args[2]} is not the active trade job.`;
            }
          }
          EconomicJobRunner.stop('User issued stop command.');
          useAutomationStore.getState().cancelActiveExecution('User issued stop command.');
          return '[SWARM TRADE] Trade job stopped by user.';
        }
        if (isTradeStop) return 'No trade job is currently running.';
        if (isScriptRunning) {
          ScriptExecutor.stop('User issued stop command.');
          return '[SWARM SCRIPT] Script stopped by user.';
        }
        if (useAutomationStore.getState().activeType === 'SCRIPT') {
          useAutomationStore.getState().cancelActiveExecution('User issued stop command.');
          return '[SWARM WORKBENCH] Script stopped by user.';
        }
        if (isMacroRunning) {
          MacroExecutor.stop('User issued stop command.');
          return '[SWARM MACRO] Macro stopped by user.';
        }
        if (isEventRunning) {
          useEventStore.getState().cancelActiveExecution('User issued stop command.');
          return '[SWARM EVENT] Event handler stopped by user.';
        }
        return 'No automation is currently running.';
      }

      // 4. Macro commands: run, macro
      if (resolvedCmd === 'run') {
        if (context.source === 'MACRO') {
          return 'MACRO HALTED\nCommand "run" cannot be executed from a macro.';
        }
        if (context.source === 'SCRIPT' || context.source === 'EVENT') {
          return `${context.source} HALTED\nCommand "run" cannot be executed.`;
        }
        if (!activeGalaxyId) {
          return 'ERROR: No active galaxy.';
        }
        if (args.length < 2) {
          return 'ERROR: Usage: run <macroName>';
        }
        const macroName = args[1];
        const res = await MacroExecutor.executeMacro(macroName, CommandParser.execute);
        return res.transcript || (res.success ? `[SWARM MACRO] ${macroName.toUpperCase()} COMPLETE` : (res.error || 'Macro failed.'));
      }

      if (resolvedCmd === 'macro') {
        if (context.source === 'MACRO') {
          return 'MACRO HALTED\nCommand "macro" cannot be executed from a macro.';
        }
        if (context.source === 'SCRIPT') {
          return 'SCRIPT HALTED\nCommand "macro" cannot be executed from a script.';
        }
        if (context.source === 'EVENT') {
          return 'EVENT HALTED\nCommand "macro" cannot be executed from an event handler.';
        }
        return CommandParser.handleMacroManagement(args);
      }

      // 5. Script management command: script / scripts
      if (resolvedCmd === 'script' || resolvedCmd === 'scripts') {
        if (context.source === 'MACRO') {
          return 'MACRO HALTED\nCommand "script" cannot be executed from a macro.';
        }
        if (context.source === 'SCRIPT') {
          return 'SCRIPT HALTED\nCommand "script" cannot be executed from a script.';
        }
        if (context.source === 'EVENT') {
          return 'EVENT HALTED\nCommand "script" cannot be executed from an event handler.';
        }
        return CommandParser.handleScriptManagement(args);
      }

      // 6. Events management command: events / event
      if (resolvedCmd === 'events' || resolvedCmd === 'event') {
        if (context.source !== 'MANUAL') {
          return `${context.source} HALTED\nCommand "events" cannot be executed.`;
        }
        return CommandParser.handleEventsCommand(args);
      }

      // 7. Layout management command: layout / layouts
      if (resolvedCmd === 'layout' || resolvedCmd === 'layouts') {
        if (context.source !== 'MANUAL') {
          return `${context.source} HALTED\nCommand "layout" cannot be executed.`;
        }
        return CommandParser.handleLayoutCommand(args, commandText);
      }

      // 8. Package management command: package / pkg / packages
      if (resolvedCmd === 'package' || resolvedCmd === 'pkg' || resolvedCmd === 'packages') {
        if (context.source !== 'MANUAL') {
          return `${context.source} HALTED\nCommand "package" cannot be executed.`;
        }
        return CommandParser.handlePackageCommand(args);
      }

      // 9. Registry-based Command Execution
      const def = getCommandDefinition(resolvedCmd);
      if (!def) {
        return `UNKNOWN COMMAND: ${resolvedCmd}`;
      }

      // Check allowed source
      if (!def.allowedSources.includes(context.source)) {
        if (context.source === 'SCRIPT') {
          return `SCRIPT HALTED\nCommand "${def.name}" cannot be executed from a script.`;
        }
        if (context.source === 'EVENT') {
          return `EVENT HALTED\nCommand "${def.name}" cannot be executed from an event handler.`;
        }
        return `MACRO HALTED\nCommand "${def.name}" cannot be executed from a macro.`;
      }

      // Check galaxy requirement
      if (def.requiresActiveGalaxy && !activeGalaxyId) {
        return 'ERROR: No active galaxy.';
      }

      // Validate args
      if (def.validateArgs) {
        const validationError = def.validateArgs(args);
        if (validationError) {
          return validationError;
        }
      }

      const result = await def.execute(args, context, trimmed);
      if (typeof result === 'string') {
        return result;
      }
      return result.output;
    } catch (error) {
      if (error instanceof SectorumApiError && error.code === ProtocolCodes.SESSION_EXPIRED) {
        useSessionStore.getState().handleExpired();
        return 'COMMAND FAILED: Your session expired. Please log in again.';
      }
      if (error instanceof SectorumApiError && error.code === ProtocolCodes.ADVANCED_INTERFACE_UNAUTHORIZED) {
        useSessionStore.getState().handleUnauthorized();
        return 'COMMAND FAILED: This account is not authorized to use the SWARM interface.';
      }
      return `COMMAND FAILED: ${error instanceof Error ? error.message : 'The request could not be completed.'}`;
    }
  }

  private static async handleMacroManagement(args: string[]): Promise<string> {
    const subCmd = args[1]?.toLowerCase();
    const macroStore = useMacroStore.getState();

    switch (subCmd) {
      case 'list': {
        const macros = macroStore.macros;
        if (macros.length === 0) return 'No macros defined.';
        return macros
          .map((m) => `${m.name.padEnd(12)} ${m.commands.length} commands`)
          .join('\n');
      }

      case 'show': {
        if (args.length < 3) return 'ERROR: Usage: macro show <name>';
        const macro = macroStore.getMacroByName(args[2]);
        if (!macro) return `ERROR: Macro "${args[2]}" not found.`;
        const lines = [macro.name.toUpperCase(), ''];
        macro.commands.forEach((cmd, idx) => {
          lines.push(`${idx + 1}. ${cmd}`);
        });
        return lines.join('\n');
      }

      case 'run': {
        if (args.length < 3) return 'ERROR: Usage: macro run <name>';
        const { activeGalaxyId } = useSessionStore.getState();
        if (!activeGalaxyId) return 'ERROR: No active galaxy.';
        const macroName = args[2];
        const res = await MacroExecutor.executeMacro(macroName, CommandParser.execute);
        return res.transcript || (res.success ? `[SWARM MACRO] ${macroName.toUpperCase()} COMPLETE` : (res.error || 'Macro failed.'));
      }

      case 'delete': {
        if (args.length < 3) return 'ERROR: Usage: macro delete <name>';
        if (MacroExecutor.isRunning() && MacroExecutor.getActiveMacroName()?.toLowerCase() === args[2].toLowerCase()) {
          return 'ERROR: Cannot delete a macro while it is currently running.';
        }
        const res = macroStore.deleteMacro(args[2]);
        if (res.success) {
          return `Macro "${args[2]}" deleted.`;
        }
        return `ERROR: ${res.error}`;
      }

      case 'stop': {
        if (MacroExecutor.isRunning()) {
          MacroExecutor.stop('User issued macro stop command.');
          return '[SWARM MACRO] Macro stopped by user.';
        }
        return 'No macro is currently running.';
      }

      case 'create':
      case 'define': {
        if (args.length < 4) return 'ERROR: Usage: macro create <name> <command1; command2...>';
        const name = args[2];
        const commandBody = args.slice(3).join(' ');
        const commands = commandBody.split(';').map((c) => c.trim()).filter(Boolean);
        const res = macroStore.createMacro({ name, commands });
        if (res.success && res.macro) {
          return `Macro "${res.macro.name}" created with ${res.macro.commands.length} commands.`;
        }
        return `ERROR: ${res.error}`;
      }

      default:
        return 'MACRO COMMANDS: macro list, macro show <name>, macro run <name>, macro delete <name>, macro create <name> <cmds>, macro stop';
    }
  }

  private static async handleScriptManagement(args: string[]): Promise<string> {
    const subCmd = args[1]?.toLowerCase();
    const scriptStore = useScriptStore.getState();
    const eventStore = useEventStore.getState();

    switch (subCmd) {
      case 'list': {
        const scripts = scriptStore.scripts;
        if (scripts.length === 0) return 'No scripts defined.';
        return scripts
          .map((s) => {
            const handlers = extractScriptHandlers(s.name, s.source).handlers;
            const isArmed = eventStore.armedScripts.includes(s.name);
            const status = isArmed ? 'ARMED' : 'READY';
            return `${s.name.padEnd(16)} ${String(handlers.length).padStart(2)} handlers  ${status}`;
          })
          .join('\n');
      }

      case 'show': {
        if (args.length < 3) return 'ERROR: Usage: script show <name>';
        const script = scriptStore.getScriptByName(args[2]);
        if (!script) return `ERROR: Script "${args[2]}" not found.`;
        return `[SCRIPT: ${script.name}]\n\n${script.source}`;
      }

      case 'run': {
        if (args.length < 3) return 'ERROR: Usage: script run <name>';
        const { activeGalaxyId } = useSessionStore.getState();
        if (!activeGalaxyId) return 'ERROR: No active galaxy.';
        const scriptName = args[2];
        const res = await ScriptExecutor.executeScript(scriptName, CommandParser.execute);
        return res.transcript || (res.success ? `[SWARM SCRIPT] ${scriptName.toUpperCase()} COMPLETE` : (res.error || 'Script failed.'));
      }

      case 'arm': {
        if (args.length < 3) return 'ERROR: Usage: script arm <name>';
        const script = scriptStore.getScriptByName(args[2]);
        if (!script) return `ERROR: Script "${args[2]}" not found.`;
        const extracted = extractScriptHandlers(script.name, script.source);
        if (extracted.error) {
          return `ARM FAILED\n\n${extracted.error}`;
        }
        if (extracted.handlers.length === 0) {
          return `ARM FAILED\n\nScript "${script.name}" contains no event handlers to arm.`;
        }
        const armResult = eventStore.armScript(script.name, extracted.handlers);
        if (!armResult.success) {
          return armResult.error || 'Arm failed.';
        }
        return `EVENT SCRIPT ARMED\n${script.name.toUpperCase()}\n\nHandlers:\n  ${extracted.handlers.map((h) => h.eventName).join('\n  ')}`;
      }

      case 'disarm': {
        if (args.length < 3) return 'ERROR: Usage: script disarm <name|all>';
        if (args[2]?.toLowerCase() === 'all') {
          eventStore.disarmAll();
          return 'ALL EVENT SCRIPTS DISARMED';
        }
        const script = scriptStore.getScriptByName(args[2]);
        const nameToDisarm = script ? script.name : args[2].toUpperCase();
        eventStore.disarmScript(nameToDisarm);
        return `EVENT SCRIPT DISARMED\n${nameToDisarm}`;
      }

      case 'armed': {
        const armedScripts = eventStore.armedScripts;
        if (armedScripts.length === 0) return 'No event scripts are currently armed.';
        const lines = ['ARMED EVENT SCRIPTS:\n'];
        for (const name of armedScripts) {
          const handlers = Object.values(eventStore.armedHandlers).filter((h) => h.scriptName === name);
          lines.push(`${name.padEnd(16)} Handlers: ${handlers.map((h) => h.eventName).join(', ')}`);
        }
        return lines.join('\n');
      }

      case 'validate': {
        if (args.length < 3) return 'ERROR: Usage: script validate <name>';
        const script = scriptStore.getScriptByName(args[2]);
        if (!script) return `ERROR: Script "${args[2]}" not found.`;
        const val = scriptStore.validateScript(script.source);
        if (val.valid) {
          return `Script "${script.name}" is valid. (${val.handlerCount || 0} event handlers detected)`;
        }
        return `VALIDATION FAILED:\n${val.error}`;
      }

      case 'delete': {
        if (args.length < 3) return 'ERROR: Usage: script delete <name>';
        if (ScriptExecutor.isRunning() && ScriptExecutor.getActiveScriptName()?.toLowerCase() === args[2].toLowerCase()) {
          return 'ERROR: Cannot delete a script while it is currently running.';
        }
        const script = scriptStore.getScriptByName(args[2]);
        const res = scriptStore.deleteScript(args[2]);
        if (res.success) {
          if (script) eventStore.disarmScript(script.name);
          return `Script "${args[2]}" deleted.`;
        }
        return `ERROR: ${res.error}`;
      }

      case 'stop': {
        if (ScriptExecutor.isRunning()) {
          ScriptExecutor.stop('User issued script stop command.');
          return '[SWARM SCRIPT] Script stopped by user.';
        }
        return 'No script is currently running.';
      }

      default:
        return 'SCRIPT COMMANDS: script list, script show <name>, script run <name>, script arm <name>, script disarm <name|all>, script armed, script validate <name>, script delete <name>, script stop';
    }
  }

  private static async handleEventsCommand(args: string[]): Promise<string> {
    const subCmd = args[1]?.toLowerCase();
    const eventStore = useEventStore.getState();

    switch (subCmd) {
      case 'list':
      case 'monitor': {
        const logs = eventStore.eventLogs;
        if (logs.length === 0) return 'EVENT MONITOR: No recent event logs.';
        const lines = ['EVENT MONITOR (Recent Activity):', 'Time      Event              Source       Status     Details'];
        lines.push('-------------------------------------------------------------');
        for (const log of logs.slice(0, 15)) {
          const timeStr = new Date(log.timestamp).toLocaleTimeString();
          const handlerStr = log.handler ? `[${log.handler}]` : '';
          const reason = log.suppressionReason ? `(${log.suppressionReason})` : '';
          lines.push(
            `${timeStr.padEnd(9)} ${log.type.padEnd(18)} ${log.source.padEnd(12)} ${log.status.padEnd(10)} ${handlerStr} ${reason}`.trim()
          );
        }
        return lines.join('\n');
      }

      case 'pause': {
        eventStore.setPaused(true);
        return '[SWARM EVENTS] Event dispatching paused.';
      }

      case 'resume': {
        eventStore.setPaused(false);
        return '[SWARM EVENTS] Event dispatching resumed.';
      }

      case 'clear': {
        eventStore.clearEventLogs();
        return '[SWARM EVENTS] Event logs cleared.';
      }

      case 'disarm': {
        if (args[2]?.toLowerCase() === 'all') {
          eventStore.disarmAll();
          return 'ALL EVENT SCRIPTS DISARMED';
        }
        return 'ERROR: Usage: events disarm all';
      }

      default:
        return 'EVENTS COMMANDS: events list, events monitor, events pause, events resume, events clear, events disarm all';
    }
  }

  private static async handleLayoutCommand(args: string[], fullCommandText: string): Promise<string> {
    const subCmd = args[1]?.toLowerCase();
    const { user } = useSessionStore.getState();
    const userId = user?.userID;

    switch (subCmd) {
      case 'export': {
        const currentLayouts = loadWindowLayouts(userId);
        const json = exportWindowLayoutsJson(currentLayouts);
        try {
          if (typeof navigator !== 'undefined' && navigator.clipboard) {
            await navigator.clipboard.writeText(json);
          }
        } catch {
          // ignore
        }
        return `LAYOUT EXPORT:\n${json}\n\n[Copied to clipboard. Paste on another browser using "layout import <json>"]`;
      }

      case 'import': {
        const payload = fullCommandText.replace(/^\s*layouts?\s+import\s+/i, '').trim();
        if (!payload) {
          return 'ERROR: Usage: layout import <json-or-shareable-url>';
        }
        const res = importWindowLayoutsJson(payload);
        if (!res.success || !res.layouts) {
          return `ERROR: ${res.error || 'Failed to import layout.'}`;
        }
        applyLayoutGlobally(res.layouts, userId);
        return '[SWARM LAYOUT] Layout imported successfully and applied.';
      }

      case 'preset': {
        const presetName = args[2]?.toLowerCase();
        let next: WindowLayouts;
        if (presetName === 'wide') {
          next = createWideConsoleWindowLayouts();
        } else if (presetName === 'compact') {
          next = createCompactWindowLayouts();
        } else if (presetName === 'grid') {
          next = createDefaultWindowLayouts();
        } else {
          return 'ERROR: Usage: layout preset <grid|wide|compact>';
        }
        applyLayoutGlobally(next, userId);
        return `[SWARM LAYOUT] Applied ${presetName.toUpperCase()} layout preset.`;
      }

      case 'reset': {
        const defaults = createDefaultWindowLayouts();
        applyLayoutGlobally(defaults, userId);
        return '[SWARM LAYOUT] Window layout reset to default 3x2 grid.';
      }

      case 'share':
      case 'link': {
        const currentLayouts = loadWindowLayouts(userId);
        const url = createShareableLayoutUrl(currentLayouts);
        try {
          if (typeof navigator !== 'undefined' && navigator.clipboard) {
            await navigator.clipboard.writeText(url);
          }
        } catch {
          // ignore
        }
        return `SHAREABLE LAYOUT URL:\n${url}\n\n[Copied to clipboard. Open this URL on any browser to apply layout.]`;
      }

      default: {
        const currentLayouts = loadWindowLayouts(userId);
        const summary = Object.entries(currentLayouts)
          .map(([id, l]) => `  ${id}: pos(${Math.round(l.x)}, ${Math.round(l.y)}) size(${Math.round(l.width)}x${Math.round(l.height)})`)
          .join('\n');
        return `WINDOW LAYOUT STATUS:\n${summary}\n\nSUBCOMMANDS: layout export, layout import <json>, layout preset <grid|wide|compact>, layout reset, layout link`;
      }
    }
  }

  private static async handlePackageCommand(args: string[]): Promise<string> {
    const subCmd = args[1]?.toLowerCase();
    const packageStore = usePackageStore.getState();

    switch (subCmd) {
      case 'list': {
        const packages = Object.values(packageStore.packages);
        if (packages.length === 0) return 'No packages installed.';
        const lines = ['INSTALLED PACKAGES:\n'];
        packages.forEach(pkg => {
          lines.push(`${pkg.manifest.name.padEnd(25)} v${pkg.manifest.version.padEnd(10)} [${pkg.scripts.length} scripts, ${pkg.modules.length} modules]`);
        });
        return lines.join('\n');
      }

      case 'inspect':
      case 'info': {
        if (args.length < 3) return 'ERROR: Usage: package inspect <name>';
        const pkgName = args[2].toLowerCase();
        const pkg = Object.values(packageStore.packages).find((candidate) => candidate.manifest.name.toLowerCase() === pkgName);
        if (!pkg) return `ERROR: Package "${pkgName}" not found.`;
        const lines = [
          `PACKAGE: ${pkg.manifest.name}`,
          `DISPLAY NAME: ${pkg.manifest.displayName}`,
          `VERSION: ${pkg.manifest.version}`,
          `AUTHOR: ${pkg.manifest.author}`,
          `DESCRIPTION: ${pkg.manifest.description}`,
          `CAPABILITIES: ${pkg.manifest.capabilities.join(', ')}`,
          `DEPENDENCIES: ${pkg.manifest.dependencies ? Object.entries(pkg.manifest.dependencies).map(([k, v]) => `${k}@${v}`).join(', ') : 'None'}`,
        ];
        return lines.join('\n');
      }

      case 'export': {
        if (args.length < 3) return 'ERROR: Usage: package export <name>';
        const pkgName = args[2].toLowerCase();
        const pkg = Object.values(packageStore.packages).find((candidate) => candidate.manifest.name.toLowerCase() === pkgName);
        if (!pkg) return `ERROR: Package "${pkgName}" not found.`;

        const scripts = pkg.scripts.map((id) => useScriptStore.getState().scripts.find((script) => script.id === id));
        const modules = pkg.modules.map((id) => useModuleStore.getState().modules.find((module) => module.id === id));
        if (scripts.some((script) => !script) || modules.some((module) => !module)) {
          return `ERROR: Package "${pkg.manifest.name}" is missing one or more owned files and cannot be exported.`;
        }

        const exported = await signPackage({
          manifest: pkg.manifest,
          scripts: scripts.map((script) => ({
            id: script!.origin?.fileId || script!.id,
            name: script!.name,
            description: script!.description,
            content: script!.source,
          })),
          modules: modules.map((module) => ({
            id: module!.origin?.fileId || module!.id,
            name: module!.name,
            description: module!.description,
            content: module!.source,
          })),
          templates: pkg.templates.map((template) => ({ ...template })),
        });
        return JSON.stringify(exported, null, 2);
      }

      case 'deps': {
        const packages = Object.values(packageStore.packages);
        if (packages.length === 0) return 'No packages installed.';
        const lines = ['PACKAGE DEPENDENCIES:\n'];
        packages.forEach(pkg => {
          const deps = pkg.manifest.dependencies ? Object.entries(pkg.manifest.dependencies).map(([k, v]) => `${k}@${v}`).join(', ') : 'None';
          lines.push(`${pkg.manifest.name}:\n  -> ${deps}`);
        });
        return lines.join('\n');
      }

      case 'import':
      case 'create':
      case 'update':
      case 'uninstall': {
        return `[SWARM PACKAGE MANAGER] Operations like '${subCmd}' require conflict resolution and capability review. Please open the Package Manager UI (type 'package' or click Packages...) to perform this action.`;
      }

      default:
        return 'PACKAGE COMMANDS: package list, package inspect <name>, package deps, package export <name>. (For install/update/uninstall, open the Package Manager UI by typing "package" alone).';
    }
  }
}

// Wire executors to default to CommandParser.execute
if (typeof MacroExecutor !== 'undefined' && MacroExecutor?.setCommandExecutor) {
  MacroExecutor.setCommandExecutor(CommandParser.execute);
}
if (typeof ScriptExecutor !== 'undefined' && ScriptExecutor?.setCommandExecutor) {
  ScriptExecutor.setCommandExecutor(CommandParser.execute);
}
