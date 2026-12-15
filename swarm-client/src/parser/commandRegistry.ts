import { SectorumApiError, sectorumApi } from '../api/client';
import { isFailureResponse, ProtocolCodes } from '../api/protocolCodes';
import { currentShipFor, isShipDocked, isShipLanded, parsePortTradeQuote } from '../models';
import { useGameStore } from '../state/useGameStore';
import { useSessionStore } from '../state/useSessionStore';
import { useKnownUniverseStore } from '../state/useKnownUniverseStore';
import { useAutomationStore } from '../state/useAutomationStore';
import { useBillingStore } from '../state/useBillingStore';
import { TradeDiscovery } from '../trade/TradeDiscovery';
import { EconomicJobRunner } from '../trade/EconomicJobRunner';
import { TradeCommodity, TradeJobConfig } from '../trade/TradeTypes';
import { getPrimarySwarmSubscription, getSubscriptionDaysRemaining, getSubscriptionDisplayName } from '../utils/formatBilling';
import { EventNormalizer } from '../events/EventNormalizer';
import { globalEventDispatcher } from '../events/EventDispatcher';
import { CommandDefinition } from './commandTypes';

export const RESERVED_KEYWORDS = new Set([
  'macro',
  'macros',
  'run',
  'stop',
  'end',
  'if',
  'while',
  'for',
  'function',
  'return',
  'var',
  'let',
  'const',
  'script',
  'trade',
  'find',
  'job',
  'jobs',
  'billing',
  'subscription',
  'sub',
]);

function actionFailure(operation: string, response: string | null | undefined): string | null {
  const normalized = response?.trim().toUpperCase() ?? '';
  if (!normalized || isFailureResponse(response)) {
    return `${operation} failed: The server rejected the command.`;
  }

  const messages: Record<string, string> = {
    [ProtocolCodes.NOT_ENOUGH_TURNS]: 'Not enough turns remain.',
    [ProtocolCodes.NOT_ENOUGH_FUEL]: 'Not enough fuel remains.',
    [ProtocolCodes.IN_BATTLE]: 'The ship is currently in battle.',
    PORTOCCUPIED: 'The port is occupied.',
    WRONGFREQUENCY: 'This ship cannot use that port frequency.',
  };
  const message = messages[normalized.split('|', 1)[0]];
  return message ? `${operation} failed: ${message}` : null;
}

function expectedResponseFailure(operation: string, response: string, expectedPrefix: string): string | null {
  const failure = actionFailure(operation, response);
  if (failure) return failure;
  const normalized = response.trim().toUpperCase();
  // Older Sectorum deployments used these exact acknowledgements before the
  // quote-backed OFFERACCEPTED response was introduced.  Keep compatibility
  // without accepting arbitrary non-error text as a successful mutation.
  const legacyTradeAck = expectedPrefix === 'OFFERACCEPTED|'
    && ((operation === 'BUY' && normalized === 'BUYSUCCESSFUL')
      || (operation === 'SELL' && normalized === 'SELLSUCCESSFUL'));
  if (!normalized.startsWith(expectedPrefix) && !legacyTradeAck) {
    return `${operation} failed: ${response}`;
  }
  return null;
}

function normalizeCommodity(token: string): 'fuel' | 'organics' | 'equipment' | null {
  const t = token.toLowerCase();
  if (t === 'fuel' || t === 'f') return 'fuel';
  if (t === 'organics' || t === 'organic' || t === 'o' || t === 'org') return 'organics';
  if (t === 'equipment' || t === 'equip' || t === 'e') return 'equipment';
  return null;
}

function parseNonNegativeIntegerToken(value: string | undefined): number | null {
  if (value === undefined || !/^\d+$/.test(value)) return null;
  const parsed = Number(value);
  return Number.isSafeInteger(parsed) ? parsed : null;
}

function parseNonNegativeNumberToken(value: string | undefined, allowPercent = false): number | null {
  if (value === undefined) return null;
  const normalized = allowPercent ? value.replace(/%$/, '') : value;
  if (!/^\d+(?:\.\d+)?$/.test(normalized)) return null;
  const parsed = Number(normalized);
  return Number.isFinite(parsed) && parsed >= 0 ? parsed : null;
}

function validateTradeArgs(args: string[], op: 'buy' | 'sell'): string | null {
  if (args.length < 3) return `ERROR: Usage: ${op} <fuel|organics|equipment> <quantity|max>`;
  const commodity = normalizeCommodity(args[1]);
  if (!commodity) return `ERROR: Invalid commodity "${args[1]}". Must be fuel, organics, or equipment.`;
  const qtyArg = args[2].toLowerCase();
  if (qtyArg !== 'max') {
    const qtyNum = Number(qtyArg);
    if (!/^\d+$/.test(qtyArg) || isNaN(qtyNum) || qtyNum <= 0) {
      return `ERROR: Invalid quantity "${args[2]}". Must be a positive integer or "max".`;
    }
  }
  return null;
}

export function getAliases(): Record<string, string> {
  try {
    return JSON.parse(localStorage.getItem('swarm_cmd_aliases') || '{}');
  } catch {
    return {};
  }
}
export function setAliases(aliases: Record<string, string>): void {
  try {
    localStorage.setItem('swarm_cmd_aliases', JSON.stringify(aliases));
  } catch {
    // localStorage might be unavailable
  }
}

function formatSectorItemSummary(item: { itemKey: string; itemCount: number; itemData?: string; owningPlayerName?: string; owningCorporationName?: string }): string {
  const k = item.itemKey.toLowerCase();
  let label = item.itemKey.replace(/^ITEM/i, '');
  if (k.includes('sentrymine')) label = 'Sentry Mines';
  else if (k.includes('trackingmine')) label = 'Tracking Mines';
  else if (k.includes('fighter')) label = 'Fighters';
  else if (k.includes('markerbeacon')) label = 'Marker Beacon';
  else if (k.includes('minedisruptor')) label = 'Mine Disruptor';
  else if (k.includes('debris')) label = 'Debris';
  else if (k.includes('artifact')) label = 'Artifact';

  const countStr = item.itemCount > 0 ? item.itemCount.toLocaleString() : '';
  const dataStr = item.itemData ? `"${item.itemData}"` : '';
  const val = countStr || dataStr;

  const owner = item.owningCorporationName
    ? `(Corp: ${item.owningCorporationName})`
    : item.owningPlayerName
    ? `(${item.owningPlayerName})`
    : '';

  return [label + (val ? `: ${val}` : ''), owner].filter(Boolean).join(' ');
}

export const COMMAND_DEFINITIONS: CommandDefinition[] = [
  {
    name: 'help',
    aliases: ['?', 'manual'],
    description: 'Displays available commands and opens the user manual.',
    usage: 'help [manual]',
    allowedSources: ['MANUAL'],
    changesGameState: false,
    requiresActiveGalaxy: false,
    execute: async () => {
      return 'AVAILABLE COMMANDS: help, manual, clear, history, alias, status, refresh, sector, warps, port, planets, items, scan, inventory, ships, map, warp, dock, undock, launch, buy, sell, macro, run, stop, script, events, layout, attack, raid';
    },
  },
  {
    name: 'clear',
    aliases: ['cls'],
    description: 'Clears the console log.',
    usage: 'clear',
    allowedSources: ['MANUAL'],
    changesGameState: false,
    requiresActiveGalaxy: false,
    execute: async () => '__CLEAR__',
  },
  {
    name: 'history',
    aliases: [],
    description: 'Displays recently executed commands.',
    usage: 'history',
    allowedSources: ['MANUAL'],
    changesGameState: false,
    requiresActiveGalaxy: false,
    execute: async () => {
      try {
        const historyText = localStorage.getItem('swarm_cmd_history');
        const historyArr: string[] = historyText ? JSON.parse(historyText) : [];
        if (historyArr.length === 0) return 'Command history is empty.';
        return historyArr.map((cmd, i) => `${i + 1}: ${cmd}`).join('\n');
      } catch {
        return 'Command history is empty.';
      }
    },
  },
  {
    name: 'alias',
    aliases: [],
    description: 'Creates or lists command aliases.',
    usage: 'alias [name command]',
    allowedSources: ['MANUAL'],
    changesGameState: false,
    requiresActiveGalaxy: false,
    execute: async (args) => {
      const aliases = getAliases();
      if (args.length === 1) {
        const aliasKeys = Object.keys(aliases);
        if (aliasKeys.length === 0) return 'No aliases defined.';
        return 'Aliases: ' + aliasKeys.map(k => `${k} -> ${aliases[k]}`).join(', ');
      }
      if (args.length < 3) return 'ERROR: Usage: alias <name> <command>';
      const aliasName = args[1].toLowerCase();
      const aliasTarget = args.slice(2).join(' ');
      aliases[aliasName] = aliasTarget;
      setAliases(aliases);
      return `Alias added: ${aliasName} -> ${aliasTarget}`;
    },
  },
  {
    name: 'status',
    aliases: ['refresh'],
    description: 'Refreshes and displays current commander status.',
    usage: 'status',
    allowedSources: ['MANUAL', 'MACRO', 'SCRIPT', 'EVENT'],
    changesGameState: false,
    requiresActiveGalaxy: true,
    execute: async () => {
      await useGameStore.getState().reloadPlayer();
      await useGameStore.getState().reloadSector();
      const currentPlayer = useGameStore.getState().player;
      return `STATUS: Commander ${currentPlayer?.playerName || 'Unknown'}, Sector ${currentPlayer?.currentSectorNumber || 'Unknown'}`;
    },
  },
  {
    name: 'sector',
    aliases: [],
    description: 'Displays current sector information.',
    usage: 'sector',
    allowedSources: ['MANUAL', 'MACRO', 'SCRIPT', 'EVENT'],
    changesGameState: false,
    requiresActiveGalaxy: true,
    execute: async () => {
      const sector = useGameStore.getState().sector;
      if (!sector) return 'ERROR: Sector data not available.';
      const lines = [`SECTOR: ${sector.sectorNumber} - ${sector.sectorName} (${sector.warps?.length || 0} warps)`];
      if (sector.port) {
        lines.push(`  Port: Class ${sector.port.portClassification} - ${sector.port.portName}${sector.port.owningPlayerName ? ` (${sector.port.owningPlayerName})` : ''}`);
      }
      if (sector.planets && sector.planets.length > 0) {
        lines.push(`  Planets: ${sector.planets.map(p => `${p.planetName} (Class ${p.planetClassKey || 'M'})`).join(', ')}`);
      }
      if (sector.sectorItems && sector.sectorItems.length > 0) {
        lines.push(`  Items: ${sector.sectorItems.map(formatSectorItemSummary).join(', ')}`);
      }
      return lines.join('\n');
    },
  },
  {
    name: 'warps',
    aliases: [],
    description: 'Lists outbound warp connections from the current sector.',
    usage: 'warps',
    allowedSources: ['MANUAL', 'MACRO', 'SCRIPT', 'EVENT'],
    changesGameState: false,
    requiresActiveGalaxy: true,
    execute: async () => {
      const sector = useGameStore.getState().sector;
      if (!sector) return 'ERROR: Sector data not available.';
      if (!sector.warps || sector.warps.length === 0) return 'WARPS: None';
      return 'WARPS: ' + sector.warps.map(w => w.sectorNumberTo).join(', ');
    },
  },
  {
    name: 'port',
    aliases: [],
    description: 'Displays port status and stock in current sector, or fetches fresh report for any sector.',
    usage: 'port [report] [sector]',
    allowedSources: ['MANUAL', 'MACRO', 'SCRIPT', 'EVENT', 'JOB'],
    changesGameState: false,
    requiresActiveGalaxy: true,
    execute: async (args: string[]) => {
      const { activeGalaxyId, sessionGuid } = useSessionStore.getState();
      const currentSector = useGameStore.getState().sector;

      const cmdArgs = args.slice(1);
      const isReport = cmdArgs.length > 0 && cmdArgs[0].toLowerCase() === 'report';
      const sectorArg = isReport
        ? cmdArgs[1]
        : (cmdArgs.length > 0 && /^\d+$/.test(cmdArgs[0]) ? cmdArgs[0] : null);

      if (isReport && cmdArgs.length > 2) {
        return 'ERROR: Usage: port report [previously visited sector]';
      }
      if (!isReport && cmdArgs.length > 1) {
        return 'ERROR: Usage: port [report] [previously visited sector]';
      }
      if (!isReport && cmdArgs.length > 0 && sectorArg === null) {
        return 'ERROR: Usage: port [report] [previously visited sector]';
      }
      if (isReport && typeof sectorArg === 'string' && !/^\d+$/.test(sectorArg)) {
        return 'ERROR: Invalid sector number specified.';
      }

      if (isReport || sectorArg) {
        if (!activeGalaxyId || !sessionGuid) return 'ERROR: No active galaxy session.';
        const targetSectorNum = sectorArg ? parseInt(sectorArg, 10) : currentSector?.sectorNumber;
        if (!targetSectorNum || isNaN(targetSectorNum)) {
          return 'ERROR: Invalid sector number specified.';
        }

        // A report is a refresh of discovered knowledge, not a remote sector probe.
        // Keep the command aligned with the player's legitimately visited universe.
        if (useKnownUniverseStore.getState().visitedSectors.size === 0) {
          await useKnownUniverseStore.getState().loadVisitedSectors(activeGalaxyId);
        }
        const known = useKnownUniverseStore.getState().getVisitedSector(targetSectorNum);
        if (!known && targetSectorNum !== currentSector?.sectorNumber) {
          return `PORT REPORT: Sector ${targetSectorNum} is unknown or has not been visited.`;
        }

        try {
          const freshSector = await sectorumApi.getSector(activeGalaxyId, targetSectorNum, sessionGuid);
          const currentContext = useSessionStore.getState();
          if (currentContext.activeGalaxyId !== activeGalaxyId || currentContext.sessionGuid !== sessionGuid) {
            return 'PORT REPORT: Session or galaxy changed while fetching the report.';
          }
          if (!freshSector.port) {
            return `PORT REPORT (Sector ${targetSectorNum}): No port present in this sector.`;
          }

          useKnownUniverseStore.getState().recordPortReport(targetSectorNum, freshSector.port);
          const p = freshSector.port;
          const owner = p.owningPlayerName ? ` (Owner: ${p.owningPlayerName})` : '';
          const classification = p.portClassification?.toUpperCase() || '';
          const reportCommodity = (label: string, index: number, onPort: number, maxHolds: number, buyPrice?: number, sellPrice?: number, fallbackPrice?: number, previewQuantity?: number, previewTotal?: number) => {
            const portSells = classification[index] === 'S';
            const price = (portSells ? buyPrice : sellPrice) ?? fallbackPrice;
            const action = portSells ? 'Buy from port' : 'Sell to port';
            const quote = price !== undefined && price > 0 ? ` @ ${price.toLocaleString()} cr (${action})` : '';
            const preview = previewQuantity !== undefined && previewQuantity > 0
              ? ` | Preview: ${previewQuantity} for ${(previewTotal ?? 0).toLocaleString()} cr`
              : '';
            return `  ${label}: ${onPort ?? 0} / ${maxHolds ?? 0} units${quote}${preview}`;
          };
          return [
            `PORT REPORT: Sector ${targetSectorNum} - ${p.portName}${owner}`,
            `  Class: ${p.portClassification} (Port Type: ${freshSector.portType ?? 'Standard'})`,
            reportCommodity('Fuel', 0, p.fuelOnPort, p.fuelMaxHolds, p.fuelBuyPrice, p.fuelSellPrice, p.fuelPrice, p.fuelPreviewQuantity, p.fuelPreviewTotal),
            reportCommodity('Organics', 1, p.organicsOnPort, p.organicsMaxHolds, p.organicsBuyPrice, p.organicsSellPrice, p.organicsPrice, p.organicsPreviewQuantity, p.organicsPreviewTotal),
            reportCommodity('Equipment', 2, p.equipmentOnPort, p.equipmentMaxHolds, p.equipmentBuyPrice, p.equipmentSellPrice, p.equipmentPrice, p.equipmentPreviewQuantity, p.equipmentPreviewTotal),
            `  Credits: ${p.robbableCredits?.toLocaleString() ?? 0} cr | Fetched: Just now (0 turns)`,
          ].join('\n');
        } catch (err: unknown) {
          const message = err instanceof Error ? err.message : 'Failed to fetch port report';
          return `ERROR: ${message}`;
        }
      }

      if (!currentSector) return 'ERROR: Sector data not available.';
      if (!currentSector.port) return 'PORT: None in this sector.';
      return `PORT: Class ${currentSector.port.portClassification} - ${currentSector.port.portName}${currentSector.port.owningPlayerName ? ` (Owner: ${currentSector.port.owningPlayerName})` : ''} (F: ${currentSector.port.fuelOnPort} / O: ${currentSector.port.organicsOnPort} / E: ${currentSector.port.equipmentOnPort})`;
    },
  },
  {
    name: 'planets',
    aliases: ['planet'],
    description: 'Lists planets in current sector.',
    usage: 'planets',
    allowedSources: ['MANUAL', 'MACRO', 'SCRIPT', 'EVENT'],
    changesGameState: false,
    requiresActiveGalaxy: true,
    execute: async () => {
      const sector = useGameStore.getState().sector;
      if (!sector) return 'ERROR: Sector data not available.';
      if (!sector.planets || sector.planets.length === 0) return 'PLANETS: None in this sector.';
      return 'PLANETS:\n' + sector.planets.map(p => {
        const owner = p.owningCorporationName ? `Corp: ${p.owningCorporationName}` : p.owningPlayerName || 'Uninhabited';
        return `  ${p.planetID}: ${p.planetName} (Class ${p.planetClassKey || 'M'}, Owned by ${owner})`;
      }).join('\n');
    },
  },
  {
    name: 'items',
    aliases: ['defenses', 'mines'],
    description: 'Lists sector defenses, beacons, and items in the current sector.',
    usage: 'items',
    allowedSources: ['MANUAL', 'MACRO', 'SCRIPT', 'EVENT'],
    changesGameState: false,
    requiresActiveGalaxy: true,
    execute: async () => {
      const sector = useGameStore.getState().sector;
      if (!sector) return 'ERROR: Sector data not available.';
      if (!sector.sectorItems || sector.sectorItems.length === 0) return 'ITEMS: None in this sector.';
      return 'SECTOR ITEMS & DEFENSES:\n' + sector.sectorItems.map(item => `  - ${formatSectorItemSummary(item)}`).join('\n');
    },
  },
  {
    name: 'scan',
    aliases: [],
    description: 'Scans sector for other ships.',
    usage: 'scan',
    allowedSources: ['MANUAL', 'MACRO', 'SCRIPT', 'EVENT'],
    changesGameState: false,
    requiresActiveGalaxy: true,
    execute: async () => {
      const sector = useGameStore.getState().sector;
      if (!sector) return 'ERROR: Sector data not available.';
      if (!sector.ships || sector.ships.length === 0) return 'SCAN: No other ships detected.';
      return 'SCAN:\n' + sector.ships.map(s => `  Ship ${s.shipID}: ${s.shipName} (Commander: ${s.owningPlayerName})`).join('\n');
    },
  },
  {
    name: 'inventory',
    aliases: ['inv'],
    description: 'Displays player credits and current ship cargo holds.',
    usage: 'inventory',
    allowedSources: ['MANUAL', 'MACRO', 'SCRIPT', 'EVENT'],
    changesGameState: false,
    requiresActiveGalaxy: true,
    execute: async () => {
      const player = useGameStore.getState().player;
      if (!player) return 'ERROR: Player data not available.';
      const ship = player.ships && player.currentShipID ? player.ships[player.currentShipID] : null;
      let out = `INVENTORY: Bank: ${player.bankCredits?.toLocaleString() ?? 0}`;
      if (ship) {
        out += ` | Cash: ${ship.credits?.toLocaleString() ?? 0}`;
        out += `\nSHIP: ${ship.shipName} (Holds: ${ship.totalHolds?.toLocaleString() ?? 0})`;
        out += `\n  Fighters: ${ship.fighters?.toLocaleString() ?? 0} | Shields: ${ship.shields?.toLocaleString() ?? 0}`;
        out += `\n  Fuel: ${ship.fuelHolds?.toLocaleString() ?? 0} | Organics: ${ship.organicsHolds?.toLocaleString() ?? 0} | Equipment: ${ship.equipmentHolds?.toLocaleString() ?? 0} | Colonists: ${ship.colonistHolds?.toLocaleString() ?? 0}`;
      }
      return out;
    },
  },
  {
    name: 'ships',
    aliases: [],
    description: 'Lists all owned ships and their locations.',
    usage: 'ships',
    allowedSources: ['MANUAL', 'MACRO', 'SCRIPT', 'EVENT'],
    changesGameState: false,
    requiresActiveGalaxy: true,
    execute: async () => {
      const player = useGameStore.getState().player;
      if (!player || !player.ships) return 'ERROR: Player ships not available.';
      const shipList = Object.values(player.ships).filter(s => s.currentSectorNumber >= 0);
      if (shipList.length === 0) return 'SHIPS: None';
      return 'SHIPS:\n' + shipList.map(s => `  ${s.shipID}: ${s.shipName} (Sector ${s.currentSectorNumber}) ${s.shipID === player.currentShipID ? '<-- ACTIVE' : ''}`).join('\n');
    },
  },
  {
    name: 'map',
    aliases: [],
    description: 'Retrieves map data for a target sector.',
    usage: 'map <sectorId>',
    allowedSources: ['MANUAL', 'MACRO', 'SCRIPT', 'EVENT'],
    changesGameState: false,
    requiresActiveGalaxy: true,
    validateArgs: (args) => {
      if (args.length < 2) return 'ERROR: Usage: map <sectorId>';
      const targetSector = Number(args[1]);
      if (isNaN(targetSector) || targetSector <= 0) return 'ERROR: Invalid sector number.';
      return null;
    },
    execute: async (args) => {
      if (args.length < 2) return 'ERROR: Usage: map <sectorId>';
      const targetSector = Number(args[1]);
      if (isNaN(targetSector) || targetSector <= 0) return 'ERROR: Invalid sector number.';
      const { activeGalaxyId, sessionGuid } = useSessionStore.getState();
      if (!activeGalaxyId) return 'ERROR: No active galaxy.';
      try {
        const mapSector = await sectorumApi.getSector(activeGalaxyId, targetSector, sessionGuid);
        return `MAP: Sector ${mapSector.sectorNumber} - ${mapSector.sectorName}\n  Warps: ${mapSector.warps.map(w => w.sectorNumberTo).join(', ') || 'None'}\n  Planets: ${mapSector.planets.length}\n  Port: ${mapSector.port ? 'Yes' : 'No'}`;
      } catch (error) {
        if (error instanceof SectorumApiError) {
          throw error;
        }
        return `ERROR: MAP: Could not load data for sector ${targetSector}.`;
      }
    },
  },
  {
    name: 'warp',
    aliases: [],
    description: 'Warps the active ship to an adjacent sector.',
    usage: 'warp <sectorId>',
    allowedSources: ['MANUAL', 'MACRO', 'SCRIPT', 'EVENT'],
    changesGameState: true,
    requiresActiveGalaxy: true,
    validateArgs: (args) => {
      if (args.length < 2) return 'ERROR: Usage: warp <sectorId>';
      if (!/^\d+$/.test(args[1]) || Number(args[1]) <= 0) return 'ERROR: Invalid sector number.';
      return null;
    },
    execute: async (args) => {
      if (args.length < 2) return 'ERROR: Usage: warp <sectorId>';
      if (!/^\d+$/.test(args[1]) || Number(args[1]) <= 0) return 'ERROR: Invalid sector number.';
      const dest = Number(args[1]);
      const { activeGalaxyId, sessionGuid } = useSessionStore.getState();
      if (!activeGalaxyId) return 'ERROR: No active galaxy.';
      const currentPlayer = useGameStore.getState().player;
      if (!currentPlayer?.currentShipID) return 'ERROR: No active ship.';

      const sector = useGameStore.getState().sector;
      if (!sector) return 'ERROR: Sector data not available.';
      const adjacent = (sector.warps ?? []).map(w => w.sectorNumberTo);
      if (!adjacent.includes(dest)) {
        const available = adjacent.length > 0 ? adjacent.join(', ') : 'None';
        return `ERROR: Sector ${dest} is not adjacent. Available warps: ${available}.`;
      }

      const response = await sectorumApi.movement.moveShip(activeGalaxyId, currentPlayer.currentShipID, dest, false, false, 'NONE', 'NONE', false, sessionGuid);
      const failure = actionFailure('WARP', response);
      if (failure) return failure;
      await useGameStore.getState().reloadPlayer();
      await useGameStore.getState().reloadSector();
      return `WARP: Arrived in sector ${dest}.`;
    },
  },
  {
    name: 'dock',
    aliases: [],
    description: 'Docks the active ship at the sector port.',
    usage: 'dock',
    allowedSources: ['MANUAL', 'MACRO', 'SCRIPT', 'EVENT'],
    changesGameState: true,
    requiresActiveGalaxy: true,
    execute: async () => {
      const { activeGalaxyId, sessionGuid } = useSessionStore.getState();
      if (!activeGalaxyId) return 'ERROR: No active galaxy.';
      const currentPlayer = useGameStore.getState().player;
      if (!currentPlayer?.currentShipID || !currentPlayer?.currentSectorNumber) return 'ERROR: No active ship or sector.';
      const sector = useGameStore.getState().sector;
      if (!sector?.port) return 'ERROR: No port in this sector.';

      const response = await sectorumApi.port.dockShip(activeGalaxyId, currentPlayer.currentShipID, currentPlayer.currentSectorNumber, sector.port.portID, sessionGuid);
      const failure = expectedResponseFailure('DOCK', response, 'DOCKSUCCESSFUL');
      if (failure) return failure;
      await useGameStore.getState().reloadPlayer();
      await useGameStore.getState().reloadSector();
      return 'DOCK: Docked ship.';
    },
  },
  {
    name: 'undock',
    aliases: [],
    description: 'Undocks the active ship from the sector port.',
    usage: 'undock',
    allowedSources: ['MANUAL', 'MACRO', 'SCRIPT', 'EVENT'],
    changesGameState: true,
    requiresActiveGalaxy: true,
    execute: async () => {
      const { activeGalaxyId, sessionGuid } = useSessionStore.getState();
      if (!activeGalaxyId) return 'ERROR: No active galaxy.';
      const currentPlayer = useGameStore.getState().player;
      if (!currentPlayer?.currentShipID || !currentPlayer?.currentSectorNumber) return 'ERROR: No active ship or sector.';
      const sector = useGameStore.getState().sector;
      if (!sector?.port) return 'ERROR: No port in this sector.';

      const ship = currentShipFor(currentPlayer);
      if (!ship) return 'ERROR: Active ship data not available.';
      if (isShipLanded(ship)) return 'ERROR: Ship is landed on a planet. Use launch first.';
      if (!isShipDocked(ship)) return 'ERROR: Not currently docked at a port.';
      if (ship.currentPortID !== sector.port.portID) {
        return 'ERROR: Not docked at this sector\'s port.';
      }

      const response = await sectorumApi.port.disembarkShip(activeGalaxyId, currentPlayer.currentShipID, currentPlayer.currentSectorNumber, sector.port.portID, sessionGuid);
      const failure = expectedResponseFailure('UNDOCK', response, ProtocolCodes.DISEMBARK_SUCCESSFUL);
      if (failure) return failure;
      await useGameStore.getState().reloadPlayer();
      await useGameStore.getState().reloadSector();
      return 'UNDOCK: Disembarked from port.';
    },
  },
  {
    name: 'launch',
    aliases: [],
    description: 'Launches the active ship into orbit from a planet surface.',
    usage: 'launch',
    allowedSources: ['MANUAL', 'MACRO', 'SCRIPT', 'EVENT'],
    changesGameState: true,
    requiresActiveGalaxy: true,
    execute: async () => {
      const { activeGalaxyId, sessionGuid } = useSessionStore.getState();
      if (!activeGalaxyId) return 'ERROR: No active galaxy.';
      const currentPlayer = useGameStore.getState().player;
      const sector = useGameStore.getState().sector;
      if (!currentPlayer?.currentShipID || !currentPlayer?.currentSectorNumber) return 'ERROR: No active ship or sector.';
      const ship = sector?.ships?.find(s => s.shipID === currentPlayer.currentShipID);
      if (!ship || !ship.currentPlanetID) return 'ERROR: Not currently on a planet.';

      const response = await sectorumApi.planet.launchShip(activeGalaxyId, currentPlayer.currentShipID, currentPlayer.currentSectorNumber, ship.currentPlanetID, sessionGuid);
      const failure = expectedResponseFailure('LAUNCH', response, ProtocolCodes.LAUNCH_SUCCESSFUL);
      if (failure) return failure;
      await useGameStore.getState().reloadPlayer();
      await useGameStore.getState().reloadSector();
      return 'LAUNCH: Launched from planet.';
    },
  },
  {
    name: 'buy',
    aliases: ['b'],
    description: 'Purchases commodity from the port in the current sector.',
    usage: 'buy <fuel|organics|equipment> <quantity|max>',
    allowedSources: ['MANUAL', 'MACRO', 'SCRIPT', 'EVENT'],
    changesGameState: true,
    requiresActiveGalaxy: true,
    validateArgs: (args) => validateTradeArgs(args, 'buy'),
    execute: async (args) => {
      const err = validateTradeArgs(args, 'buy');
      if (err) return err;

      const { activeGalaxyId, sessionGuid } = useSessionStore.getState();
      if (!activeGalaxyId) return 'ERROR: No active galaxy.';
      const currentPlayer = useGameStore.getState().player;
      if (!currentPlayer?.currentShipID) return 'ERROR: No active ship.';
      const ship = currentPlayer.ships?.[currentPlayer.currentShipID];
      if (!ship) return 'ERROR: Active ship not found.';
      const sector = useGameStore.getState().sector;
      if (!sector?.port) return 'ERROR: No port in this sector.';

      const commodity = normalizeCommodity(args[1])!;
      const qtyArg = args[2].toLowerCase();

      let requestedQty = 0;
      if (qtyArg === 'max') {
        const usedHolds = (ship.fuelHolds || 0) + (ship.organicsHolds || 0) + (ship.equipmentHolds || 0) + (ship.colonistHolds || 0);
        const freeHolds = Math.max(0, (ship.totalHolds || 0) - usedHolds);
        if (freeHolds <= 0) {
          return 'BUY failed: No empty cargo holds available on ship.';
        }
        requestedQty = freeHolds;
      } else {
        requestedQty = parseInt(qtyArg, 10);
      }

      try {
        const quoteResponse = await sectorumApi.port.getPortTradeQuote(
          activeGalaxyId,
          ship.shipID,
          sector.port.portID,
          sector.sectorNumber,
          commodity,
          requestedQty,
          true,
          sessionGuid
        );

        const parsedQuote = parsePortTradeQuote(quoteResponse);
        if (parsedQuote.type === 'ERROR') {
          return `BUY failed: ${parsedQuote.raw || 'Trade quote unavailable.'}`;
        }

        const validQuantity = parsedQuote.type === 'FULL_QUOTE' ? requestedQty : parsedQuote.maximumQuantity;
        if (validQuantity <= 0) {
          return `BUY failed: No ${commodity} available to purchase or insufficient funds/holds.`;
        }

        const tradeResult = await sectorumApi.port.makeBuyFromPortOffer(
          activeGalaxyId,
          ship.shipID,
          sector.port.portID,
          sector.sectorNumber,
          commodity,
          validQuantity,
          parsedQuote.totalPrice,
          sessionGuid,
          undefined,
          parsedQuote.quoteVersion
        );

        const failure = expectedResponseFailure('BUY', tradeResult, 'OFFERACCEPTED|');
        if (failure) return failure;

        await useGameStore.getState().reloadPlayer();
        await useGameStore.getState().reloadSector();

        const commodityLabel = commodity === 'fuel' ? 'Fuel Ore' : commodity === 'organics' ? 'Organics' : 'Equipment';
        return `BUY: Purchased ${validQuantity} ${commodityLabel} for ${parsedQuote.totalPrice.toLocaleString()} credits.`;
      } catch (error) {
        return `BUY failed: ${error instanceof Error ? error.message : 'Transaction failed.'}`;
      }
    },
  },
  {
    name: 'sell',
    aliases: ['s'],
    description: 'Sells cargo commodity to the port in the current sector.',
    usage: 'sell <fuel|organics|equipment> <quantity|max>',
    allowedSources: ['MANUAL', 'MACRO', 'SCRIPT', 'EVENT'],
    changesGameState: true,
    requiresActiveGalaxy: true,
    validateArgs: (args) => validateTradeArgs(args, 'sell'),
    execute: async (args) => {
      const err = validateTradeArgs(args, 'sell');
      if (err) return err;

      const { activeGalaxyId, sessionGuid } = useSessionStore.getState();
      if (!activeGalaxyId) return 'ERROR: No active galaxy.';
      const currentPlayer = useGameStore.getState().player;
      if (!currentPlayer?.currentShipID) return 'ERROR: No active ship.';
      const ship = currentPlayer.ships?.[currentPlayer.currentShipID];
      if (!ship) return 'ERROR: Active ship not found.';
      const sector = useGameStore.getState().sector;
      if (!sector?.port) return 'ERROR: No port in this sector.';

      const commodity = normalizeCommodity(args[1])!;
      const qtyArg = args[2].toLowerCase();

      let currentHolds = 0;
      if (commodity === 'fuel') currentHolds = ship.fuelHolds || 0;
      else if (commodity === 'organics') currentHolds = ship.organicsHolds || 0;
      else if (commodity === 'equipment') currentHolds = ship.equipmentHolds || 0;

      let requestedQty = 0;
      if (qtyArg === 'max') {
        if (currentHolds <= 0) {
          return `SELL failed: No ${commodity} in ship cargo holds to sell.`;
        }
        requestedQty = currentHolds;
      } else {
        requestedQty = parseInt(qtyArg, 10);
        if (requestedQty > currentHolds) {
          return `SELL failed: Ship holds only contain ${currentHolds} ${commodity}.`;
        }
      }

      try {
        const quoteResponse = await sectorumApi.port.getPortTradeQuote(
          activeGalaxyId,
          ship.shipID,
          sector.port.portID,
          sector.sectorNumber,
          commodity,
          requestedQty,
          false,
          sessionGuid
        );

        const parsedQuote = parsePortTradeQuote(quoteResponse);
        if (parsedQuote.type === 'ERROR') {
          return `SELL failed: ${parsedQuote.raw || 'Trade quote unavailable.'}`;
        }

        const validQuantity = parsedQuote.type === 'FULL_QUOTE' ? requestedQty : parsedQuote.maximumQuantity;
        if (validQuantity <= 0) {
          return `SELL failed: Port is not buying ${commodity} or quote was zero.`;
        }

        const tradeResult = await sectorumApi.port.makeSellToPortOffer(
          activeGalaxyId,
          ship.shipID,
          sector.port.portID,
          sector.sectorNumber,
          commodity,
          validQuantity,
          parsedQuote.totalPrice,
          sessionGuid,
          undefined,
          parsedQuote.quoteVersion
        );

        const failure = expectedResponseFailure('SELL', tradeResult, 'OFFERACCEPTED|');
        if (failure) return failure;

        await useGameStore.getState().reloadPlayer();
        await useGameStore.getState().reloadSector();

        const commodityLabel = commodity === 'fuel' ? 'Fuel Ore' : commodity === 'organics' ? 'Organics' : 'Equipment';
        return `SELL: Sold ${validQuantity} ${commodityLabel} for ${parsedQuote.totalPrice.toLocaleString()} credits.`;
      } catch (error) {
        return `SELL failed: ${error instanceof Error ? error.message : 'Transaction failed.'}`;
      }
    },
  },
  {
    name: 'attack',
    aliases: ['att'],
    description: 'Engages in combat against a ship. (MANUAL ONLY: Cannot be automated).',
    usage: 'attack <shipId>',
    allowedSources: ['MANUAL'], // Restricted from MACRO and SCRIPT!
    changesGameState: true,
    requiresActiveGalaxy: true,
    validateArgs: (args) => {
      if (args.length < 2) return 'ERROR: Usage: attack <shipId>';
      if (!/^\d+$/.test(args[1]) || Number(args[1]) <= 0) return 'ERROR: Invalid target ship ID.';
      return null;
    },
    execute: async (args) => {
      if (args.length < 2) return 'ERROR: Usage: attack <shipId>';
      const targetShipId = Number(args[1]);
      if (isNaN(targetShipId) || targetShipId <= 0) return 'ERROR: Invalid target ship ID.';
      const { activeGalaxyId, sessionGuid } = useSessionStore.getState();
      if (!activeGalaxyId) return 'ERROR: No active galaxy.';
      const currentPlayer = useGameStore.getState().player;
      if (!currentPlayer?.currentShipID) return 'ERROR: No active ship.';

      const ship = currentPlayer.ships?.[currentPlayer.currentShipID];
      const fighters = ship?.fighters || 1;
      const response = await sectorumApi.combat.attackShip(activeGalaxyId, currentPlayer.currentShipID, targetShipId, fighters, false, sessionGuid);
      const failure = actionFailure('ATTACK', response);
      if (failure) return failure;
      void globalEventDispatcher.dispatch(
        EventNormalizer.normalizeRaw(
          'attackStarted',
          { target: String(targetShipId), sector: currentPlayer.currentSectorNumber },
          'CLIENT',
          { executionSource: 'MANUAL' }
        )
      );
      await useGameStore.getState().reloadPlayer();
      await useGameStore.getState().reloadSector();
      return `ATTACK: Combat initiated against ship ${targetShipId}. Server response: ${response}`;
    },
  },
  {
    name: 'raid',
    aliases: [],
    description: 'Raids a target ship. (MANUAL ONLY: Cannot be automated).',
    usage: 'raid <shipId>',
    allowedSources: ['MANUAL'], // Restricted from MACRO and SCRIPT!
    changesGameState: true,
    requiresActiveGalaxy: true,
    validateArgs: (args) => {
      if (args.length < 2) return 'ERROR: Usage: raid <shipId>';
      if (!/^\d+$/.test(args[1]) || Number(args[1]) <= 0) return 'ERROR: Invalid target ship ID.';
      return null;
    },
    execute: async (args) => {
      if (args.length < 2) return 'ERROR: Usage: raid <shipId>';
      const targetShipId = Number(args[1]);
      if (isNaN(targetShipId) || targetShipId <= 0) return 'ERROR: Invalid target ship ID.';
      const { activeGalaxyId, sessionGuid } = useSessionStore.getState();
      if (!activeGalaxyId) return 'ERROR: No active galaxy.';
      const currentPlayer = useGameStore.getState().player;
      if (!currentPlayer?.currentShipID) return 'ERROR: No active ship.';

      const response = await sectorumApi.combat.raidShip(activeGalaxyId, currentPlayer.currentShipID, targetShipId, 'CARGO', false, sessionGuid);
      const failure = actionFailure('RAID', response);
      if (failure) return failure;
      void globalEventDispatcher.dispatch(
        EventNormalizer.normalizeRaw(
          'raidAttempted',
          { attacker: String(currentPlayer.currentShipID), sector: currentPlayer.currentSectorNumber },
          'CLIENT',
          { executionSource: 'MANUAL' }
        )
      );
      await useGameStore.getState().reloadPlayer();
      await useGameStore.getState().reloadSector();
      return `RAID: Raid conducted against ship ${targetShipId}. Server response: ${response}`;
    },
  },
];

const registryMap = new Map<string, CommandDefinition>();
for (const def of COMMAND_DEFINITIONS) {
  registryMap.set(def.name.toLowerCase(), def);
  for (const alias of def.aliases) {
    registryMap.set(alias.toLowerCase(), def);
  }
}

export function getCommandDefinition(nameOrAlias: string): CommandDefinition | undefined {
  return registryMap.get(nameOrAlias.toLowerCase());
}

export function isBuiltInCommand(name: string): boolean {
  return registryMap.has(name.toLowerCase());
}

export function isReservedKeyword(name: string): boolean {
  return RESERVED_KEYWORDS.has(name.toLowerCase()) || isBuiltInCommand(name);
}

// Add macro, run, stop to COMMAND_DEFINITIONS so their metadata & allowedSources are registered
export const MACRO_CONTROL_COMMANDS: CommandDefinition[] = [
  {
    name: 'macro',
    aliases: ['macros'],
    description: 'Manage SWARM macros.',
    usage: 'macro <list|show|run|delete|create|stop>',
    allowedSources: ['MANUAL'],
    changesGameState: false,
    requiresActiveGalaxy: false,
    execute: async () => 'Handled by CommandParser',
  },
  {
    name: 'run',
    aliases: [],
    description: 'Runs a named SWARM macro.',
    usage: 'run <macroName>',
    allowedSources: ['MANUAL'],
    changesGameState: false,
    requiresActiveGalaxy: true,
    execute: async () => 'Handled by CommandParser',
  },
  {
    name: 'stop',
    aliases: [],
    description: 'Stops a currently running macro or script.',
    usage: 'stop',
    allowedSources: ['MANUAL'],
    changesGameState: false,
    requiresActiveGalaxy: false,
    execute: async () => 'Handled by CommandParser',
  },
];

for (const def of MACRO_CONTROL_COMMANDS) {
  COMMAND_DEFINITIONS.push(def);
  registryMap.set(def.name.toLowerCase(), def);
  for (const alias of def.aliases) {
    registryMap.set(alias.toLowerCase(), def);
  }
}

export const SCRIPT_CONTROL_COMMANDS: CommandDefinition[] = [
  {
    name: 'script',
    aliases: ['scripts'],
    description: 'Manage SWARM scripts and arm/disarm event automation.',
    usage: 'script <list|show|run|stop|arm|disarm|armed|validate|delete>',
    allowedSources: ['MANUAL'],
    changesGameState: false,
    requiresActiveGalaxy: false,
    execute: async () => 'Handled by CommandParser',
  },
];

for (const def of SCRIPT_CONTROL_COMMANDS) {
  COMMAND_DEFINITIONS.push(def);
  registryMap.set(def.name.toLowerCase(), def);
  for (const alias of def.aliases) {
    registryMap.set(alias.toLowerCase(), def);
  }
}

export const EVENT_CONTROL_COMMANDS: CommandDefinition[] = [
  {
    name: 'events',
    aliases: ['event'],
    description: 'Manage SWARM event automation, history, and monitoring.',
    usage: 'events <list|monitor|pause|resume|clear|disarm>',
    allowedSources: ['MANUAL'],
    changesGameState: false,
    requiresActiveGalaxy: false,
    execute: async () => 'Handled by CommandParser',
  },
];

for (const def of EVENT_CONTROL_COMMANDS) {
  COMMAND_DEFINITIONS.push(def);
  registryMap.set(def.name.toLowerCase(), def);
  for (const alias of def.aliases) {
    registryMap.set(alias.toLowerCase(), def);
  }
}

export const LAYOUT_CONTROL_COMMANDS: CommandDefinition[] = [
  {
    name: 'layout',
    aliases: ['layouts'],
    description: 'Manage, export, import, or reset SWARM cockpit window layout.',
    usage: 'layout <export|import|preset|reset|share|link>',
    allowedSources: ['MANUAL'],
    changesGameState: false,
    requiresActiveGalaxy: false,
    execute: async () => 'Handled by CommandParser',
  },
];

for (const def of LAYOUT_CONTROL_COMMANDS) {
  COMMAND_DEFINITIONS.push(def);
  registryMap.set(def.name.toLowerCase(), def);
  for (const alias of def.aliases) {
    registryMap.set(alias.toLowerCase(), def);
  }
}

export const BILLING_COMMANDS: CommandDefinition[] = [
  {
    name: 'billing',
    aliases: ['sub', 'subscription'],
    description: 'Displays cached S.W.A.R.M. subscription status; the cockpit opens the management window.',
    usage: 'billing',
    allowedSources: ['MANUAL'],
    changesGameState: false,
    requiresActiveGalaxy: false,
    execute: async () => {
      const billing = useBillingStore.getState();
      if (billing.isLoadingSubscriptions) return 'BILLING: Refreshing subscription status...';
      if (billing.billingError) return `BILLING: ${billing.billingError}`;
      const user = useSessionStore.getState().user;
      if (user?.isAdmin) return 'BILLING: Administrator access (no subscription renewal required).';
      const primary = getPrimarySwarmSubscription(billing.subscriptions);
      if (!primary) return 'BILLING: No active S.W.A.R.M. subscription. Open Billing to view plans.';
      const days = getSubscriptionDaysRemaining(primary);
      const term = days === null ? 'permanent/manual grant' : `${days} day(s) remaining`;
      return `BILLING: ${getSubscriptionDisplayName(primary.planKey)} — ${primary.status.toUpperCase()}, ${term}. Open Billing to manage.`;
    },
  },
];

for (const def of BILLING_COMMANDS) {
  COMMAND_DEFINITIONS.push(def);
  registryMap.set(def.name.toLowerCase(), def);
  for (const alias of def.aliases) registryMap.set(alias.toLowerCase(), def);
}

export const ECONOMIC_AUTOMATION_COMMANDS: CommandDefinition[] = [
  {
    name: 'find',
    aliases: ['search'],
    description: "Finds ports or profitable trade routes in the player's known universe.",
    usage: 'find <ports|routes|best> [options]',
    allowedSources: ['MANUAL', 'MACRO', 'SCRIPT', 'EVENT'],
    changesGameState: false,
    requiresActiveGalaxy: true,
    execute: async (args: string[]) => {
      const cmdArgs = args.slice(1);
      const sub = cmdArgs[0]?.toLowerCase();
      if (!sub) {
        return 'Usage: find <ports|routes|best> [options]';
      }

      // 1. find ports
      if (sub === 'ports' || sub === 'port') {
        let buyingCommodity: TradeCommodity | undefined;
        let sellingCommodity: TradeCommodity | undefined;
        let withinHops = 15;

        for (let i = 1; i < cmdArgs.length; i++) {
          const token = cmdArgs[i].toLowerCase();
          if (token === 'selling' || token === 'buying') {
            const val = normalizeCommodity(cmdArgs[++i] ?? '');
            if (!val) return `ERROR: ${token} requires fuel, organics, or equipment.`;
            if (token === 'selling') sellingCommodity = val;
            else buyingCommodity = val;
          } else if (token === 'within') {
            const parsed = parseNonNegativeIntegerToken(cmdArgs[++i]);
            if (parsed === null) return 'ERROR: within requires a non-negative whole number of hops.';
            withinHops = parsed;
          } else {
            const val = normalizeCommodity(token);
            if (val) sellingCommodity = val;
            else return `ERROR: Unknown find ports option "${cmdArgs[i]}".`;
          }
        }

        const ports = TradeDiscovery.findPorts({ buyingCommodity, sellingCommodity, withinHops });
        if (ports.length === 0) {
          return `FIND: No ports found within ${withinHops} hops matching criteria.`;
        }

        const lines = [`KNOWN PORTS (${ports.length} found within ${withinHops} hops):`];
        for (const p of ports.slice(0, 15)) {
          const ageStr = p.reportAgeMs !== undefined
            ? ` [Cached ${Math.round(p.reportAgeMs / 1000)}s ago]`
            : ' [Prices unvisited]';
          lines.push(
            `  Sector ${p.sectorNumber.toString().padStart(4)}: ${p.name.padEnd(20)} [Class ${p.classification}] - ${p.hopsFromOrigin ?? 0} hops${ageStr}`
          );
        }
        if (ports.length > 15) {
          lines.push(`  ... and ${ports.length - 15} more ports.`);
        }
        return lines.join('\n');
      }

      // 2. find routes (or find trade routes)
      if (sub === 'routes' || sub === 'route' || (sub === 'trade' && cmdArgs[1]?.toLowerCase() === 'routes')) {
        const startIdx = sub === 'trade' ? 2 : 1;
        let withinHops = 8;
        let commodity: TradeCommodity | undefined;
        let minProfit: number | undefined;
        let minMargin: number | undefined;
        let sortBy: 'ppt' | 'profit' | 'margin' = 'ppt';
        let limit = 5;

        for (let i = startIdx; i < cmdArgs.length; i++) {
          const token = cmdArgs[i].toLowerCase();
          if (token === 'within') {
            const parsed = parseNonNegativeIntegerToken(cmdArgs[++i]);
            if (parsed === null) return 'ERROR: within requires a non-negative whole number of hops.';
            withinHops = parsed;
          } else if (token === 'commodity') {
            const val = normalizeCommodity(cmdArgs[++i] ?? '');
            if (!val) return 'ERROR: commodity requires fuel, organics, or equipment.';
            commodity = val;
          } else {
            const bareCommodity = normalizeCommodity(token);
            if (bareCommodity) {
              commodity = bareCommodity;
              continue;
            }
            if (token === 'min-profit') {
              const parsed = parseNonNegativeNumberToken(cmdArgs[++i]);
              if (parsed === null) return 'ERROR: min-profit requires a non-negative number.';
              minProfit = parsed;
            } else if (token === 'min-margin') {
              const parsed = parseNonNegativeNumberToken(cmdArgs[++i], true);
              if (parsed === null) return 'ERROR: min-margin requires a non-negative percentage.';
              minMargin = parsed;
            } else if (token === 'sort') {
              const s = cmdArgs[++i]?.toLowerCase();
              if (s !== 'profit' && s !== 'margin' && s !== 'ppt') return 'ERROR: sort must be ppt, profit, or margin.';
              sortBy = s;
            } else if (token === 'limit') {
              const parsed = parseNonNegativeIntegerToken(cmdArgs[++i]);
              if (parsed === null) return 'ERROR: limit requires a non-negative whole number.';
              limit = parsed;
            } else {
              return `ERROR: Unknown find routes option "${cmdArgs[i]}".`;
            }
          }
        }

        const routes = TradeDiscovery.findTradeRoutes({
          withinHops,
          commodity,
          minProfit,
          minMargin,
          sortBy,
          limit,
        });

        if (routes.length === 0) {
          return `FIND: No viable trade routes found within ${withinHops} hops.`;
        }

        const lines = [`DISCOVERED TRADE ROUTES (Top ${routes.length} ranked by ${sortBy.toUpperCase()}):`];
        routes.forEach((r, idx) => {
          let desc = r.description;
          // Extract the first part of description and replace with our verbose prefix
          const baseDesc = desc.split(' | ')[0];
          lines.push(`${idx + 1}. ${baseDesc} | Startup: ${r.startupTurnCost ?? '?'} turns | Cycle: ${r.cycleTurnCost} turns`);
          
          r.legs.forEach(leg => {
            const profStr = leg.estimatedTotalProfit ? ` (Est Profit: ${leg.estimatedTotalProfit.toLocaleString()} cr)` : '';
            lines.push(`   ${leg.originSector} -> ${leg.destinationSector}: Buy ${leg.commodity.toUpperCase()}${leg.estimatedBuyPrice ? ` @ ${leg.estimatedBuyPrice} cr` : ''}${profStr}`);
          });
          
          if (r.confidence !== 'Candidate') {
            lines.push(`   Net Cycle Profit: ${r.cycleProfit.toLocaleString()} cr | Cycle PPT: ${r.cyclePPT}`);
          } else {
            const sectors = Array.from(new Set(r.legs.map(l => l.originSector)));
            lines.push(`   Prices unvisited; run 'port report ${sectors.join("' and 'port report ")}' to estimate profit.`);
          }
        });
        return lines.join('\n');
      }

      // 3. find best (or find best trade)
      if (sub === 'best') {
        if (cmdArgs.length > 1) return 'Usage: find best';
        const best = TradeDiscovery.findBestTrade();
        if (!best) {
          return 'FIND: No viable trade routes found from current sector.';
        }
        const lines = [
          `BEST TRADE ROUTE FROM CURRENT SECTOR:`,
          `  ${best.description.split(' | ')[0]} | Startup: ${best.startupTurnCost ?? '?'} turns | Cycle: ${best.cycleTurnCost} turns`,
        ];
        best.legs.forEach(leg => {
          lines.push(`  ${leg.originSector} -> ${leg.destinationSector}: Buy ${leg.commodity.toUpperCase()}${leg.estimatedBuyPrice ? ` @ ${leg.estimatedBuyPrice} cr` : ''}`);
        });
        if (best.confidence !== 'Candidate') {
          lines.push(`  Net Cycle Profit: ${best.cycleProfit.toLocaleString()} cr | Cycle PPT: ${best.cyclePPT}`);
        }
        return lines.join('\n');
      }

      return 'Usage: find <ports|routes|best> [options]';
    },
  },
  {
    name: 'trade',
    aliases: [],
    description: 'Automated economic trade route execution and control.',
    usage: 'trade <route|stop> [args...]',
    // Jobs own the shared coordinator and must be started interactively. A
    // macro/script cannot safely hand off its lock to a background job.
    allowedSources: ['MANUAL'],
    changesGameState: true,
    requiresActiveGalaxy: true,
    execute: async (args: string[]) => {
      const cmdArgs = args.slice(1);
      const sub = cmdArgs[0]?.toLowerCase();
      if (!sub) {
        return 'Usage: trade <route|path|stop> [args...]';
      }

      if (sub === 'stop') {
        if (!EconomicJobRunner.isRunning() && useAutomationStore.getState().activeType !== 'JOB') {
          return 'No trade job is currently running.';
        }
        EconomicJobRunner.stop('User issued trade stop.');
        useAutomationStore.getState().cancelActiveExecution('User issued trade stop.');
        return '[SWARM TRADE] Trade job stopped by user.';
      }

      if (sub === 'route' || sub === 'path') {
        if (cmdArgs.length < 3) {
          return 'Usage: trade <route|path> <sectorA> <sectorB> [repeat N] [max-turns N] [reserve-turns N] [keep-cash N] [target-credits N] [min-profit N] [min-margin N] [on-change stop|skip|replan]';
        }

        const sectorA = parseNonNegativeIntegerToken(cmdArgs[1]);
        const sectorB = parseNonNegativeIntegerToken(cmdArgs[2]);
        if (sectorA === null || sectorB === null || sectorA <= 0 || sectorB <= 0) {
          return 'ERROR: Invalid sector numbers specified. Must be positive integers.';
        }
        if (sectorA === sectorB) {
          return 'ERROR: Sector A and Sector B must be different sectors.';
        }

        const config: TradeJobConfig = {
          mode: sub === 'path' ? 'path' : 'loop',
          sectorA,
          sectorB,
        };

        for (let i = 3; i < cmdArgs.length; i++) {
          const token = cmdArgs[i].toLowerCase();
          if (token === 'on-change') {
            const policy = cmdArgs[++i]?.toLowerCase();
            if (policy !== 'stop' && policy !== 'skip' && policy !== 'replan') return 'ERROR: on-change must be stop, skip, or replan.';
            config.onChangePolicy = policy as 'stop' | 'skip' | 'replan';
            continue;
          }

          const integerOption = token === 'repeat' || token === 'max-turns'
            || token === 'reserve-turns' || token === 'keep-cash'
            || token === 'target-credits' || token === 'step-delay';
          if (integerOption) {
            const parsed = parseNonNegativeIntegerToken(cmdArgs[++i]);
            if (parsed === null) return `ERROR: ${token} requires a non-negative whole number.`;
            if (token === 'repeat') config.repeat = parsed;
            else if (token === 'max-turns') config.maxTurns = parsed;
            else if (token === 'reserve-turns') config.reserveTurns = parsed;
            else if (token === 'keep-cash') config.keepCash = parsed;
            else if (token === 'target-credits') config.targetCredits = parsed;
            else config.stepDelayMs = parsed;
          } else if (token === 'min-profit' || token === 'min-margin') {
            const parsed = parseNonNegativeNumberToken(cmdArgs[++i], token === 'min-margin');
            if (parsed === null) return `ERROR: ${token} requires a non-negative number${token === 'min-margin' ? ' or percentage' : ''}.`;
            if (token === 'min-profit') config.minProfit = parsed;
            else config.minMargin = parsed;
          } else {
            return `ERROR: Unknown trade route option "${cmdArgs[i]}".`;
          }
        }

        return await EconomicJobRunner.start(config);
      }

      return 'Usage: trade <route|path|stop> [args...]';
    },
  },
  {
    name: 'jobs',
    aliases: [],
    description: 'Lists the active trade job and recent in-memory completed jobs.',
    usage: 'jobs',
    allowedSources: ['MANUAL', 'MACRO', 'SCRIPT', 'EVENT'],
    changesGameState: false,
    requiresActiveGalaxy: false,
    execute: async () => {
      const activeJob = useKnownUniverseStore.getState().activeJob;
      const recentJobs = useKnownUniverseStore.getState().recentJobs;

      if (!activeJob && recentJobs.length === 0) {
        return 'JOBS: No active or recent trade jobs.';
      }

      const lines: string[] = [];
      if (activeJob) {
        lines.push('ACTIVE TRADE JOB:');
        lines.push(
          `  Job #${activeJob.jobId}: Sector ${activeJob.sectorA} <-> ${activeJob.sectorB} | State: ${activeJob.state} | Cycles: ${activeJob.cyclesCompleted} | Turns: ${activeJob.turnsUsed} | Mutations: ${activeJob.mutationCount ?? 0} | Profit: ${activeJob.netProfit.toLocaleString()} cr`
        );
      } else {
        lines.push('ACTIVE TRADE JOB: None');
      }

      if (recentJobs.length > 0) {
        lines.push('RECENT JOBS:');
        for (const j of recentJobs) {
          const duration = Math.round(((j.completedAt ?? Date.now()) - j.startedAt) / 1000);
          lines.push(
            `  Job #${j.jobId}: Sector ${j.sectorA} <-> ${j.sectorB} | ${j.state} (${j.stopReason ?? 'Finished'}) | Cycles: ${j.cyclesCompleted} | Profit: ${j.netProfit.toLocaleString()} cr (${duration}s)`
          );
        }
      }

      return lines.join('\n');
    },
  },
  {
    name: 'job',
    aliases: [],
    description: 'Shows status or stops an automated trade job.',
    usage: 'job <status|stop> [id]',
    allowedSources: ['MANUAL', 'MACRO', 'SCRIPT'],
    changesGameState: false,
    requiresActiveGalaxy: false,
    execute: async (args: string[]) => {
      const cmdArgs = args.slice(1);
      const sub = cmdArgs[0]?.toLowerCase();
      if (!sub || sub === 'status') {
        const activeJob = useKnownUniverseStore.getState().activeJob;
        if (cmdArgs.length > 2) return 'Usage: job status [id]';
        const targetToken = cmdArgs[1];
        if (targetToken !== undefined && !/^\d+$/.test(targetToken)) {
          return 'ERROR: Job id must be a positive integer.';
        }
        const targetId = targetToken ? Number(targetToken) : undefined;
        if (targetId !== undefined && (!Number.isSafeInteger(targetId) || targetId <= 0)) {
          return 'ERROR: Job id must be a positive integer.';
        }

        let job = activeJob;
        if (targetId) {
          if (activeJob?.jobId === targetId) {
            job = activeJob;
          } else {
            job = useKnownUniverseStore.getState().recentJobs.find((j) => j.jobId === targetId) || null;
          }
        }

        if (!job) {
          return targetId ? `JOB: Job #${targetId} not found.` : 'JOB: No active job running.';
        }

        const duration = Math.round(((job.completedAt ?? Date.now()) - job.startedAt) / 1000);
        return [
          `TRADE JOB #${job.jobId} STATUS:`,
          `  Route: Sector ${job.sectorA} <-> ${job.sectorB}`,
          `  State: ${job.state}${job.stopReason ? ` (${job.stopReason})` : ''}`,
          `  Cycles Completed: ${job.cyclesCompleted}`,
          `  Turns Used: ${job.turnsUsed}`,
          `  Mutations: ${job.mutationCount ?? 0}`,
          `  Net Profit: ${job.netProfit.toLocaleString()} cr`,
          `  Duration: ${duration}s`,
        ].join('\n');
      }

      if (sub === 'stop') {
        if (cmdArgs.length > 2) return 'Usage: job stop [id]';
        const targetToken = cmdArgs[1];
        if (targetToken !== undefined && !/^\d+$/.test(targetToken)) {
          return 'ERROR: Job id must be a positive integer.';
        }
        const targetId = targetToken ? Number(targetToken) : undefined;
        if (targetId !== undefined && (!Number.isSafeInteger(targetId) || targetId <= 0)) {
          return 'ERROR: Job id must be a positive integer.';
        }
        const activeJob = useKnownUniverseStore.getState().activeJob;
        if (!EconomicJobRunner.isRunning() && useAutomationStore.getState().activeType !== 'JOB') {
          return 'No trade job is currently running.';
        }
        if (targetId !== undefined && activeJob && activeJob.jobId !== targetId) {
          return `JOB: Job #${targetId} is not the active trade job.`;
        }
        EconomicJobRunner.stop('User issued job stop.');
        useAutomationStore.getState().cancelActiveExecution('User issued job stop.');
        return '[SWARM TRADE] Trade job stopped by user.';
      }

      return 'Usage: job <status|stop> [id]';
    },
  },
];

for (const def of ECONOMIC_AUTOMATION_COMMANDS) {
  COMMAND_DEFINITIONS.push(def);
  registryMap.set(def.name.toLowerCase(), def);
  for (const alias of def.aliases) {
    registryMap.set(alias.toLowerCase(), def);
  }
}
