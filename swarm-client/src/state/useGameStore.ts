import { create } from 'zustand';
import { SectorumApiError, sectorumApi } from '../api/client';
import { ProtocolCodes } from '../api/protocolCodes';
import { type Player, type Sector, type Galaxy, type ShipClass } from '../models';
import { useSessionStore } from './useSessionStore';
import { useKnownUniverseStore } from './useKnownUniverseStore';
import { EventNormalizer } from '../events/EventNormalizer';
import { globalEventDispatcher } from '../events/EventDispatcher';

interface GameState {
  player: Player | null;
  sector: Sector | null;
  galaxy: Galaxy | null;
  shipClasses: Record<string, ShipClass>;
  isLoading: boolean;
  error: string | null;
  hydrate: () => Promise<void>;
  /** Returns false when the refresh failed or the session changed. */
  reloadPlayer: () => Promise<boolean>;
  /** Returns false when the refresh failed or the session changed. */
  reloadSector: (sectorId?: number) => Promise<boolean>;
  reset: () => void;
}

let hydrateRequest = 0;

function checkAndDispatchPlayerDiffs(oldPlayer: Player | null, newPlayer: Player): void {
  if (!oldPlayer) return;

  // 1. Sector movement
  if (oldPlayer.currentSectorNumber !== newPlayer.currentSectorNumber) {
    void globalEventDispatcher.dispatch(
      EventNormalizer.normalizeRaw(
        'sectorEntered',
        {
          sector: {
            number: newPlayer.currentSectorNumber,
            name: `Sector ${newPlayer.currentSectorNumber}`,
          },
          previousSector: oldPlayer.currentSectorNumber,
        },
        'STATE'
      )
    );
  }

  // 2. Credits changed
  if (oldPlayer.bankCredits !== newPlayer.bankCredits) {
    void globalEventDispatcher.dispatch(
      EventNormalizer.normalizeRaw(
        'creditsChanged',
        {
          previous: oldPlayer.bankCredits,
          current: newPlayer.bankCredits,
          delta: newPlayer.bankCredits - oldPlayer.bankCredits,
        },
        'STATE'
      )
    );
  }

  // 3. Ship changed
  if (oldPlayer.currentShipID !== newPlayer.currentShipID && newPlayer.currentShipID) {
    const newShipName = newPlayer.ships?.[newPlayer.currentShipID]?.shipName || 'Ship';
    void globalEventDispatcher.dispatch(
      EventNormalizer.normalizeRaw(
        'shipChanged',
        {
          previousShipId: oldPlayer.currentShipID,
          shipId: newPlayer.currentShipID,
          shipName: newShipName,
        },
        'STATE'
      )
    );
  }

  // 4. Cargo changed on active ship
  const oldShip = oldPlayer.currentShipID ? oldPlayer.ships?.[oldPlayer.currentShipID] : null;
  const newShip = newPlayer.currentShipID ? newPlayer.ships?.[newPlayer.currentShipID] : null;

  if (oldShip && newShip) {
    if (oldPlayer.currentShipID === newPlayer.currentShipID) {
      if (!oldShip.currentPortID && newShip.currentPortID) {
        void globalEventDispatcher.dispatch(
          EventNormalizer.normalizeRaw(
            'docked',
            {
              port: {
                id: String(newShip.currentPortID),
                sector: newPlayer.currentSectorNumber,
              },
            },
            'STATE'
          )
        );
      } else if (oldShip.currentPortID && !newShip.currentPortID) {
        void globalEventDispatcher.dispatch(
          EventNormalizer.normalizeRaw(
            'undocked',
            { sector: newPlayer.currentSectorNumber },
            'STATE'
          )
        );
      }

      if (!oldShip.currentPlanetID && newShip.currentPlanetID) {
        void globalEventDispatcher.dispatch(
          EventNormalizer.normalizeRaw(
            'landed',
            {
              planet: {
                id: String(newShip.currentPlanetID),
                sector: newPlayer.currentSectorNumber,
              },
            },
            'STATE'
          )
        );
      } else if (oldShip.currentPlanetID && !newShip.currentPlanetID) {
        void globalEventDispatcher.dispatch(
          EventNormalizer.normalizeRaw(
            'launched',
            { sector: newPlayer.currentSectorNumber },
            'STATE'
          )
        );
      }
    }

    const commodities: Array<'fuel' | 'organics' | 'equipment' | 'colonists'> = [
      'fuel',
      'organics',
      'equipment',
      'colonists',
    ];
    const mapOld: Record<string, number> = {
      fuel: oldShip.fuelHolds || 0,
      organics: oldShip.organicsHolds || 0,
      equipment: oldShip.equipmentHolds || 0,
      colonists: oldShip.colonistHolds || 0,
    };
    const mapNew: Record<string, number> = {
      fuel: newShip.fuelHolds || 0,
      organics: newShip.organicsHolds || 0,
      equipment: newShip.equipmentHolds || 0,
      colonists: newShip.colonistHolds || 0,
    };

    for (const c of commodities) {
      if (mapOld[c] !== mapNew[c]) {
        void globalEventDispatcher.dispatch(
          EventNormalizer.normalizeRaw(
            'cargoChanged',
            {
              commodity: c,
              previous: mapOld[c],
              current: mapNew[c],
              delta: mapNew[c] - mapOld[c],
            },
            'STATE'
          )
        );
      }
    }
  }
}

function checkAndDispatchSectorDiffs(oldSector: Sector | null, newSector: Sector): void {
  if (!oldSector) return;

  if (oldSector.sectorNumber === newSector.sectorNumber) {
    const oldShips = new Map((oldSector.ships || []).map((ship) => [ship.shipID, ship]));
    const newShips = new Map((newSector.ships || []).map((ship) => [ship.shipID, ship]));

    for (const [shipId, oldShip] of oldShips) {
      if (!newShips.has(shipId)) {
        void globalEventDispatcher.dispatch(
          EventNormalizer.normalizeRaw(
            'shipLeftSector',
            {
              ship: { id: String(oldShip.shipID), name: oldShip.shipName },
              sector: newSector.sectorNumber,
            },
            'STATE'
          )
        );
      }
    }

    for (const [shipId, newShip] of newShips) {
      if (!oldShips.has(shipId)) {
        void globalEventDispatcher.dispatch(
          EventNormalizer.normalizeRaw(
            'shipEnteredSector',
            {
              ship: {
                id: String(newShip.shipID),
                name: newShip.shipName,
                owner: newShip.owningPlayerName,
                isNpc: Boolean(newShip.owningPlayerIsNpc || newShip.npcFaction),
              },
              sector: newSector.sectorNumber,
            },
            'STATE'
          )
        );
      }
    }
  }

  if (oldSector.port && newSector.port) {
    const pOld = oldSector.port;
    const pNew = newSector.port;
    if (
      pOld.fuelOnPort !== pNew.fuelOnPort ||
      pOld.organicsOnPort !== pNew.organicsOnPort ||
      pOld.equipmentOnPort !== pNew.equipmentOnPort
    ) {
      void globalEventDispatcher.dispatch(
        EventNormalizer.normalizeRaw(
          'portUpdated',
          {
            port: {
              id: pNew.portID,
              sector: newSector.sectorNumber,
              commodities: {
                fuel: pNew.fuelOnPort,
                organics: pNew.organicsOnPort,
                equipment: pNew.equipmentOnPort,
              },
            },
          },
          'STATE'
        )
      );
    }
  }
}

export const useGameStore = create<GameState>((set, get) => ({
  player: null,
  sector: null,
  galaxy: null,
  shipClasses: {},
  isLoading: false,
  error: null,

  async hydrate() {
    const { activeGalaxyId, sessionGuid } = useSessionStore.getState();
    if (!activeGalaxyId || !sessionGuid) return;

    const requestId = ++hydrateRequest;

    set({ isLoading: true, error: null });
    try {
      const player = await sectorumApi.getPlayer(activeGalaxyId, sessionGuid);
      if (requestId !== hydrateRequest || !isCurrentGameContext(activeGalaxyId, sessionGuid)) return;

      const sector = await sectorumApi.getSector(activeGalaxyId, player.currentSectorNumber, sessionGuid);
      if (requestId !== hydrateRequest || !isCurrentGameContext(activeGalaxyId, sessionGuid)) return;

      let shipClasses: Record<string, ShipClass> = {};
      if (typeof sectorumApi.getShipClasses === 'function') {
        try { shipClasses = await sectorumApi.getShipClasses(activeGalaxyId, sessionGuid); } catch { /* optional telemetry */ }
      }
      if (requestId !== hydrateRequest || !isCurrentGameContext(activeGalaxyId, sessionGuid)) return;

      let galaxy: Galaxy | null = null;
      if (typeof sectorumApi.getGalaxy === 'function') {
        try { galaxy = await sectorumApi.getGalaxy(activeGalaxyId, sessionGuid); } catch { /* optional telemetry */ }
      }
      if (requestId !== hydrateRequest || !isCurrentGameContext(activeGalaxyId, sessionGuid)) return;

      const oldPlayer = get().player;
      const oldSector = get().sector;
      checkAndDispatchPlayerDiffs(oldPlayer, player);
      checkAndDispatchSectorDiffs(oldSector, sector);

      if (sector.port) {
        useKnownUniverseStore.getState().recordPortReport(sector.sectorNumber, sector.port);
      }
      void useKnownUniverseStore.getState().loadVisitedSectors(activeGalaxyId);

      set({ player, sector, galaxy, shipClasses, isLoading: false, error: null });
    } catch (error) {
      if (error instanceof SectorumApiError && error.code === ProtocolCodes.SESSION_EXPIRED) {
        useSessionStore.getState().handleExpired();
      } else if (error instanceof SectorumApiError && error.code === ProtocolCodes.ADVANCED_INTERFACE_UNAUTHORIZED) {
        useSessionStore.getState().handleUnauthorized();
      }
      if (!isCurrentGameContext(activeGalaxyId, sessionGuid)) return;

      set({ error: error instanceof Error ? error.message : 'Game state could not be loaded.', isLoading: false });
    }
  },

  async reloadPlayer() {
    const { activeGalaxyId, sessionGuid } = useSessionStore.getState();
    if (!activeGalaxyId || !sessionGuid) return false;

    set({ isLoading: true, error: null });
    try {
      const player = await sectorumApi.getPlayer(activeGalaxyId, sessionGuid);
      if (!isCurrentGameContext(activeGalaxyId, sessionGuid)) return false;

      const oldPlayer = get().player;
      checkAndDispatchPlayerDiffs(oldPlayer, player);

      set({ player, isLoading: false, error: null });
      return true;
    } catch (error) {
      if (error instanceof SectorumApiError && error.code === ProtocolCodes.SESSION_EXPIRED) {
        useSessionStore.getState().handleExpired();
      } else if (error instanceof SectorumApiError && error.code === ProtocolCodes.ADVANCED_INTERFACE_UNAUTHORIZED) {
        useSessionStore.getState().handleUnauthorized();
      }
      if (!isCurrentGameContext(activeGalaxyId, sessionGuid)) return false;

      set({ error: error instanceof Error ? error.message : 'Player data could not be loaded.', isLoading: false });
      return false;
    }
  },

  async reloadSector(sectorId?: number) {
    const { activeGalaxyId, sessionGuid } = useSessionStore.getState();
    if (!activeGalaxyId || !sessionGuid) return false;

    const targetSector = sectorId ?? get().player?.currentSectorNumber;
    if (targetSector === undefined) return false;

    set({ isLoading: true, error: null });
    try {
      const sector = await sectorumApi.getSector(activeGalaxyId, targetSector, sessionGuid);
      if (!isCurrentGameContext(activeGalaxyId, sessionGuid)) return false;

      const oldSector = get().sector;
      checkAndDispatchSectorDiffs(oldSector, sector);

      if (sector.port) {
        useKnownUniverseStore.getState().recordPortReport(sector.sectorNumber, sector.port);
      }

      set({ sector, isLoading: false, error: null });
      return true;
    } catch (error) {
      if (error instanceof SectorumApiError && error.code === ProtocolCodes.SESSION_EXPIRED) {
        useSessionStore.getState().handleExpired();
      } else if (error instanceof SectorumApiError && error.code === ProtocolCodes.ADVANCED_INTERFACE_UNAUTHORIZED) {
        useSessionStore.getState().handleUnauthorized();
      }
      if (!isCurrentGameContext(activeGalaxyId, sessionGuid)) return false;

      set({ error: error instanceof Error ? error.message : 'Sector data could not be loaded.', isLoading: false });
      return false;
    }
  },

  reset() {
    hydrateRequest += 1;
    useKnownUniverseStore.getState().reset();
    set({ player: null, sector: null, galaxy: null, shipClasses: {}, isLoading: false, error: null });
  },
}));

function isCurrentGameContext(activeGalaxyId: number, sessionGuid: string): boolean {
  const { activeGalaxyId: currentGalaxyId, sessionGuid: currentSessionGuid } = useSessionStore.getState();
  return currentGalaxyId === activeGalaxyId && currentSessionGuid === sessionGuid;
}
