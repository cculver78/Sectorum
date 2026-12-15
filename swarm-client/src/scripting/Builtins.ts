import { useGameStore } from '../state/useGameStore';
import { useSessionStore } from '../state/useSessionStore';
import { useKnownUniverseStore } from '../state/useKnownUniverseStore';
import { SectorumApiError, sectorumApi } from '../api/client';
import { isFailureResponse, ProtocolCodes } from '../api/protocolCodes';
import { hasInventory } from '../models';
import { ScriptValue } from './Ast';

export type BuiltinFn = (...args: ScriptValue[]) => ScriptValue | Promise<ScriptValue>;

export const BUILTIN_FUNCTIONS: Record<string, BuiltinFn> = {
  // Player & Navigation telemetry
  turns: () => {
    const player = useGameStore.getState().player;
    return player?.turnsLeft ?? 0;
  },

  credits: () => {
    const player = useGameStore.getState().player;
    return player?.bankCredits ?? 0;
  },

  bankCredits: () => {
    const player = useGameStore.getState().player;
    return player?.bankCredits ?? 0;
  },

  cash: () => {
    const player = useGameStore.getState().player;
    if (!player || !player.currentShipID || !player.ships) return 0;
    const ship = player.ships[player.currentShipID];
    return ship?.credits ?? 0;
  },

  shipCash: () => {
    const player = useGameStore.getState().player;
    if (!player || !player.currentShipID || !player.ships) return 0;
    const ship = player.ships[player.currentShipID];
    return ship?.credits ?? 0;
  },

  sectorNumber: () => {
    const player = useGameStore.getState().player;
    return player?.currentSectorNumber ?? 0;
  },

  sector: () => {
    const sector = useGameStore.getState().sector;
    const player = useGameStore.getState().player;
    if (!sector) return null;

    const warps = sector.warps?.map((w) => w.sectorNumberTo) || [];
    const port = sector.port
      ? {
          name: sector.port.portName,
          classification: sector.port.portClassification,
          fuel: sector.port.fuelOnPort,
          organics: sector.port.organicsOnPort,
          equipment: sector.port.equipmentOnPort,
          fuelDirection: sector.port.portClassification?.[0] || 'B',
          organicsDirection: sector.port.portClassification?.[1] || 'B',
          equipmentDirection: sector.port.portClassification?.[2] || 'B',
        }
      : null;

    const planets =
      sector.planets?.map((p) => ({
        id: p.planetID,
        name: p.planetName,
        class: p.planetClassKey || 'M',
        owner: p.owningCorporationName || p.owningPlayerName || 'Uninhabited',
        fighters: p.fighters || 0,
        citadelLevel: p.citadelLevel || 0,
      })) || [];

    const contacts =
      sector.ships
        ?.filter((s) => s.shipID !== player?.currentShipID)
        .map((s) => ({
          id: s.shipID,
          name: s.shipName,
          owner: s.owningPlayerName || 'Unknown',
          corp: s.owningCorporationName || null,
          disabled: Boolean(s.disabled),
          towing: Boolean(s.towingShipID || s.beingTowedByShipID),
        })) || [];

    return {
      number: sector.sectorNumber,
      name: sector.sectorName,
      ring: sector.ring || 0,
      territory: sector.territoryID || null,
      navHaz: sector.navHaz || 0,
      warps,
      port,
      planets,
      contacts,
    };
  },

  warps: () => {
    const sector = useGameStore.getState().sector;
    if (!sector || !sector.warps) return [];
    return sector.warps.map((w) => w.sectorNumberTo);
  },

  docked: () => {
    const player = useGameStore.getState().player;
    const sector = useGameStore.getState().sector;
    if (!player || !player.currentShipID || !sector?.port) return false;
    const ship = sector.ships?.find((s) => s.shipID === player.currentShipID);
    return Boolean(ship?.currentPortID);
  },

  landed: () => {
    const player = useGameStore.getState().player;
    const sector = useGameStore.getState().sector;
    if (!player || !player.currentShipID || !sector) return false;
    const ship = sector.ships?.find((s) => s.shipID === player.currentShipID);
    return Boolean(ship?.currentPlanetID);
  },

  ship: () => {
    const player = useGameStore.getState().player;
    if (!player || !player.currentShipID || !player.ships) return null;
    const ship = player.ships[player.currentShipID];
    if (!ship) return null;

    return {
      name: ship.shipName,
      class: ship.shipClassKey || 'Unknown',
      sector: player.currentSectorNumber,
      fighters: ship.fighters,
      shields: ship.shields,
      credits: ship.credits || 0,
      cash: ship.credits || 0,
      bankCredits: player.bankCredits,
      holds: ship.totalHolds,
      fuel: ship.fuelHolds,
      organics: ship.organicsHolds,
      equipment: ship.equipmentHolds,
      colonists: ship.colonistHolds,
      disabled: Boolean(ship.disabled),
      towing: Boolean(ship.towingShipID || ship.beingTowedByShipID),
    };
  },

  ships: () => {
    const player = useGameStore.getState().player;
    if (!player || !player.ships) return [];
    return Object.values(player.ships).map((s) => ({
      id: s.shipID,
      name: s.shipName,
      class: s.shipClassKey || 'Unknown',
      sector: s.currentSectorNumber,
      fighters: s.fighters,
      shields: s.shields,
      credits: s.credits || 0,
      cash: s.credits || 0,
      holds: s.totalHolds,
      isActive: s.shipID === player.currentShipID,
    }));
  },

  cargo: (commodityName?: ScriptValue) => {
    const player = useGameStore.getState().player;
    if (!player || !player.currentShipID || !player.ships) return 0;
    const ship = player.ships[player.currentShipID];
    if (!ship) return 0;

    const comm = typeof commodityName === 'string' ? commodityName.toLowerCase().trim() : '';
    if (comm === 'fuel' || comm === 'f') return ship.fuelHolds || 0;
    if (comm === 'organics' || comm === 'organic' || comm === 'o' || comm === 'org') return ship.organicsHolds || 0;
    if (comm === 'equipment' || comm === 'equip' || comm === 'e') return ship.equipmentHolds || 0;
    if (comm === 'colonists' || comm === 'colonist' || comm === 'c') return ship.colonistHolds || 0;
    return 0;
  },

  totalHolds: () => {
    const player = useGameStore.getState().player;
    if (!player || !player.currentShipID || !player.ships) return 0;
    return player.ships[player.currentShipID]?.totalHolds || 0;
  },

  freeHolds: () => {
    const player = useGameStore.getState().player;
    if (!player || !player.currentShipID || !player.ships) return 0;
    const ship = player.ships[player.currentShipID];
    if (!ship) return 0;
    const used = (ship.fuelHolds || 0) + (ship.organicsHolds || 0) + (ship.equipmentHolds || 0) + (ship.colonistHolds || 0);
    return Math.max(0, (ship.totalHolds || 0) - used);
  },

  inventory: () => {
    const player = useGameStore.getState().player;
    if (!player) return null;
    const ship = player.ships && player.currentShipID ? player.ships[player.currentShipID] : null;

    return {
      credits: player.bankCredits,
      bankCredits: player.bankCredits,
      cash: ship?.credits || 0,
      holds: ship?.totalHolds || 0,
      fuel: ship?.fuelHolds || 0,
      organics: ship?.organicsHolds || 0,
      equipment: ship?.equipmentHolds || 0,
      colonists: ship?.colonistHolds || 0,
      fighters: ship?.fighters || 0,
      shields: ship?.shields || 0,
    };
  },

  port: () => {
    const sector = useGameStore.getState().sector;
    if (!sector?.port) return null;

    return {
      name: sector.port.portName,
      classification: sector.port.portClassification,
      fuel: sector.port.fuelOnPort,
      organics: sector.port.organicsOnPort,
      equipment: sector.port.equipmentOnPort,
      fuelDirection: sector.port.portClassification?.[0] || 'B',
      organicsDirection: sector.port.portClassification?.[1] || 'B',
      equipmentDirection: sector.port.portClassification?.[2] || 'B',
    };
  },

  planets: () => {
    const sector = useGameStore.getState().sector;
    if (!sector?.planets) return [];
    return sector.planets.map((p) => ({
      id: p.planetID,
      name: p.planetName,
      class: p.planetClassKey || 'M',
      owner: p.owningCorporationName ? `Corp: ${p.owningCorporationName}` : p.owningPlayerName || 'Uninhabited',
      fighters: p.fighters || 0,
      citadelLevel: p.citadelLevel || 0,
    }));
  },

  contacts: () => {
    const player = useGameStore.getState().player;
    const sector = useGameStore.getState().sector;
    if (!sector?.ships) return [];
    return sector.ships
      .filter((s) => s.shipID !== player?.currentShipID)
      .map((s) => ({
        id: s.shipID,
        name: s.shipName,
        owner: s.owningPlayerName || 'Unknown',
        corp: s.owningCorporationName || null,
        disabled: Boolean(s.disabled),
        towing: Boolean(s.towingShipID || s.beingTowedByShipID),
      }));
  },

  alignment: () => {
    const player = useGameStore.getState().player;
    return player?.alignment ?? 0;
  },

  experience: () => {
    const player = useGameStore.getState().player;
    return player?.experience ?? 0;
  },

  knownSectors: () => {
    const knownMap = useKnownUniverseStore.getState().visitedSectors;
    if (knownMap.size > 0) {
      return Array.from(knownMap.keys()).sort((a, b) => a - b);
    }
    // Fallback: Current sector and outbound warps
    const sector = useGameStore.getState().sector;
    if (!sector) return [];
    const set = new Set<number>([sector.sectorNumber]);
    if (sector.warps) {
      sector.warps.forEach((w) => set.add(w.sectorNumberTo));
    }
    return Array.from(set).sort((a, b) => a - b);
  },

  knownPorts: () => {
    const knownList = useKnownUniverseStore.getState().getKnownPorts();
    if (knownList.length > 0) {
      return knownList.map((p) => ({
        sectorNumber: p.sectorNumber,
        name: p.name,
        classification: p.classification,
        portType: p.portType,
      }));
    }
    // Fallback: Current sector port
    const sector = useGameStore.getState().sector;
    if (!sector?.port) return [];
    return [
      {
        sectorNumber: sector.sectorNumber,
        name: sector.port.portName,
        classification: sector.port.portClassification,
        portType: sector.port.portType,
      },
    ];
  },

  knownPlanets: () => {
    const sector = useGameStore.getState().sector;
    if (!sector?.planets) return [];
    return sector.planets.map((p) => ({
      sectorNumber: sector.sectorNumber,
      name: p.planetName,
      class: p.planetClassKey || 'M',
    }));
  },

  shortestPath: async (targetSectorArg?: ScriptValue) => {
    const targetSector = Number(targetSectorArg);
    if (isNaN(targetSector) || targetSector <= 0) return null;

    const { activeGalaxyId, sessionGuid } = useSessionStore.getState();
    const player = useGameStore.getState().player;
    if (!activeGalaxyId || !player?.currentSectorNumber) return null;

    if (player.currentSectorNumber === targetSector) {
      return [targetSector];
    }

    try {
      const activeShip = player.ships?.[player.currentShipID];
      const hasQuantumTunneler = hasInventory(activeShip || null, 'itemQuantumTunneler');

      const pathStr = await sectorumApi.map.getShortestPath(
        activeGalaxyId,
        player.currentSectorNumber,
        targetSector,
        hasQuantumTunneler,
        sessionGuid
      );

      if (!pathStr || pathStr === 'NONE') {
        return null;
      }
      if (pathStr === ProtocolCodes.SESSION_EXPIRED) {
        throw new SectorumApiError('Your Sectorum session has expired.', pathStr);
      }
      if (pathStr === ProtocolCodes.ADVANCED_INTERFACE_UNAUTHORIZED) {
        throw new SectorumApiError('This account is not authorized to use the SWARM interface.', pathStr);
      }
      if (isFailureResponse(pathStr)) {
        throw new SectorumApiError('The server could not calculate a route.', pathStr);
      }

      const path = pathStr
        .split('_')
        .map((s) => parseInt(s, 10))
        .filter((n) => !isNaN(n));

      return path.length > 0 ? path : null;
    } catch (error) {
      if (error instanceof SectorumApiError) {
        if (error.code === ProtocolCodes.SESSION_EXPIRED) {
          useSessionStore.getState().handleExpired();
        } else if (error.code === ProtocolCodes.ADVANCED_INTERFACE_UNAUTHORIZED) {
          useSessionStore.getState().handleUnauthorized();
        }
      }
      throw error;
    }
  },
};

export function isBuiltinFunction(name: string): boolean {
  return Object.prototype.hasOwnProperty.call(BUILTIN_FUNCTIONS, name);
}

export const BUILTIN_NAMES: string[] = Object.keys(BUILTIN_FUNCTIONS);
