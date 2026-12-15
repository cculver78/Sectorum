import { create } from 'zustand';
import { SectorumApiError, sectorumApi } from '../api/client';
import { ProtocolCodes, SectorEntryStatus } from '../api/protocolCodes';
import { parseJsonPayload, TW_SEPARATOR } from '../api/protocol';
import { funEncrypt } from '../api/crypto';
import { clearReactSession, loadReactSession, saveReactSession, loadReactGalaxy, saveReactGalaxy } from '../storage';
import { parseShipActionResult, hasInventory, type Galaxy, type GalaxyActivity, type Player, type Sector, type SectorumUser, type ShipClass, type PlanetClassInfo, type AlienClass, type OuterRimSector } from '../models';
import { useMovementStore } from './movementStore';
import { usePortStore } from './portStore';
import { usePlanetStore } from './planetStore';
import { useNoticeStore } from './noticeStore';
import { useQuestStore } from '../stores/useQuestStore';
import { useCombatStore } from '../stores/useCombatStore';
import { useDeploymentStore } from '../stores/useDeploymentStore';
import { useContractStore } from '../stores/useContractStore';
import { useAdventureStore } from './adventureStore';
import { useCommunicationsStore } from './useCommunicationsStore';
import { useCorporationStore } from './useCorporationStore';
import { useMessageStore } from './messageStore';
import { useMapStore } from './mapStore';
import { useCasinoStore } from '../stores/useCasinoStore';
import { useHostingStore, setSessionAccessor } from '../stores/useHostingStore';
import { trackEvent } from '../analytics';
export * from './useCommunicationsStore';

// Register the session accessor so useHostingStore can read the session GUID
// without importing stores.ts (which would create a circular dependency).
setSessionAccessor(
  () => useSessionStore.getState().sessionGuid,
  () => useSessionStore.getState().handleExpired(),
);


function errorMessage(error: unknown): string {
  if (error instanceof SectorumApiError && error.code === ProtocolCodes.SESSION_EXPIRED) {
    return 'Your session expired. Please log in again.';
  }
  if (error instanceof Error) return error.message;
  return 'The request could not be completed.';
}

interface SessionState {
  status: 'checking' | 'anonymous' | 'authenticated' | 'loading';
  user: SectorumUser | null;
  sessionGuid: string;
  error: string;
  boot: () => Promise<boolean>;
  login: (loginId: string, password: string) => Promise<boolean>;
  loginWithGoogle: (idToken: string) => Promise<boolean>;
  setUser: (user: SectorumUser) => void;
  logout: () => void;
  handleExpired: () => void;
}

export const useSessionStore = create<SessionState>((set, get) => ({
  status: 'checking',
  user: null,
  sessionGuid: '',
  error: '',

  async boot() {
    const existingGuid = loadReactSession();
    if (!existingGuid) {
      set({ status: 'anonymous', error: '' });
      return false;
    }

    try {
      const user = await sectorumApi.resumeSession(existingGuid);
      saveReactSession(user.sessionGUID);
      set({ status: 'authenticated', user, sessionGuid: user.sessionGUID, error: '' });
      return true;
    } catch {
      clearReactSession();
      set({ status: 'anonymous', user: null, sessionGuid: '', error: '' });
      return false;
    }
  },

  async login(loginId, password) {
    set({ status: 'loading', error: '' });
    try {
      const user = await sectorumApi.login(loginId, password);
      saveReactSession(user.sessionGUID);
      set({ status: 'authenticated', user, sessionGuid: user.sessionGUID, error: '' });
      return true;
    } catch (error) {
      set({ status: 'anonymous', error: errorMessage(error) });
      return false;
    }
  },

  async loginWithGoogle(idToken) {
    set({ status: 'loading', error: '' });
    try {
      const user = await sectorumApi.attemptGoogleLogin(idToken);
      saveReactSession(user.sessionGUID);
      set({ status: 'authenticated', user, sessionGuid: user.sessionGUID, error: '' });
      return true;
    } catch (error) {
      set({ status: 'anonymous', error: errorMessage(error) });
      return false;
    }
  },

  setUser(user) {
    saveReactSession(user.sessionGUID);
    set({ status: 'authenticated', user, sessionGuid: user.sessionGUID, error: '' });
  },

  logout() {
    const activeGalaxyId = useGalaxyStore.getState().activeGalaxyId;
    const sessionGuid = get().sessionGuid;
    if (activeGalaxyId && sessionGuid) {
      // Match the classic client: presence cleanup is best effort so a stale
      // connection cannot prevent the local session from ending.
      void sectorumApi.playerLeftGalaxy(activeGalaxyId, sessionGuid).catch(() => undefined);
    }
    clearReactSession();
    set({ status: 'anonymous', user: null, sessionGuid: '', error: '' });
    resetGalaxyScopedClientState();
  },

  handleExpired() {
    get().logout();
    set({ error: 'Your session expired. Please log in again.' });
  },
}));

interface GalaxyState {
  galaxies: Galaxy[];
  activeGalaxyId: number | null;
  status: 'idle' | 'loading' | 'ready' | 'error';
  error: string;
  joinStatus: 'idle' | 'loading';
  load: () => Promise<void>;
  enter: (galaxyId: number) => Promise<void>;
  leave: () => Promise<void>;
  join: (input: JoinInput) => Promise<boolean>;
  resetCharacter: () => Promise<boolean>;
  reset: () => void;
}

export interface JoinInput {
  galaxyId: number;
  playerName: string;
  shipName: string;
  password: string;
  originStory: 'standard' | 'smuggler' | 'merc';
}

export function preserveCitadelSession(previous: Player | null, refreshed: Player): Player {
  if (!previous) return refreshed;

  const previousShip = previous.ships[String(previous.currentShipID)];
  const refreshedShip = refreshed.ships[String(refreshed.currentShipID)];
  const remainsOnSamePlanet = Boolean(
    previousShip
      && refreshedShip
      && previous.currentShipID === refreshed.currentShipID
      && previousShip.currentPlanetID > 0
      && refreshedShip.currentPlanetID === previousShip.currentPlanetID,
  );

  if (!previousShip?.inCitadelOnCurrentPlanet || !remainsOnSamePlanet || !refreshedShip) {
    return refreshed;
  }

  return {
    ...refreshed,
    ships: {
      ...refreshed.ships,
      [String(refreshed.currentShipID)]: {
        ...refreshedShip,
        inCitadelOnCurrentPlanet: true,
      },
    },
  };
}

export const useGalaxyStore = create<GalaxyState>((set, get) => ({
  galaxies: [],
  activeGalaxyId: loadReactGalaxy(),
  status: 'idle',
  error: '',
  joinStatus: 'idle',

  async load() {
    const session = useSessionStore.getState();
    const { sessionGuid } = session;
    const refreshKnockoutStatus = session.user?.galaxies.some((galaxyId) => galaxyId < 0) ?? false;
    set({ status: 'loading', error: '' });
    try {
      const [galaxies, refreshedUser] = await Promise.all([
        sectorumApi.getGalaxies(sessionGuid),
        refreshKnockoutStatus ? sectorumApi.resumeSession(sessionGuid) : Promise.resolve(null),
      ]);
      if (refreshedUser) {
        useSessionStore.getState().setUser(refreshedUser);
      }
      set({ galaxies, status: 'ready' });
    } catch (error) {
      if (error instanceof SectorumApiError && error.code === ProtocolCodes.SESSION_EXPIRED) {
        useSessionStore.getState().handleExpired();
      }
      set({ status: 'error', error: errorMessage(error) });
    }
  },

  async enter(galaxyId) {
    const session = useSessionStore.getState();
    if (!session.sessionGuid) return;
    const isDead = session.user?.galaxies?.includes(-galaxyId) ?? false;
    if (isDead && !session.user?.isAdmin) {
      set({
        error:
          'Your commander was destroyed in combat and is temporarily knocked out until the next daily exturn. Character progress and bank credits are preserved. Flight clearance will resume on the next game day.',
      });
      return;
    }
    saveReactGalaxy(galaxyId);
    set({ activeGalaxyId: galaxyId, error: '' });

    try {
      const result = await sectorumApi.playerLaunchedGalaxy(galaxyId, session.sessionGuid);
      if (result === ProtocolCodes.SESSION_EXPIRED) {
        useSessionStore.getState().handleExpired();
        return;
      }
    } catch (error) {
      if (error instanceof SectorumApiError && error.code === ProtocolCodes.SESSION_EXPIRED) {
        useSessionStore.getState().handleExpired();
        return;
      }
      // Arrival logging must not strand a commander outside a valid galaxy.
    }

    await usePlayerStore.getState().load(galaxyId);
  },

  async leave() {
    const galaxyId = get().activeGalaxyId;
    const sessionGuid = useSessionStore.getState().sessionGuid;
    if (galaxyId && sessionGuid) {
      // Match the classic client: leave locally immediately and clean the
      // server presence cache on a best-effort fire-and-forget request.
      void sectorumApi.playerLeftGalaxy(galaxyId, sessionGuid).catch(() => undefined);
    }
    set({ activeGalaxyId: null, error: '' });
  },

  async resetCharacter() {
    const galaxyId = get().activeGalaxyId;
    const session = useSessionStore.getState();
    if (!galaxyId || !session.sessionGuid) return false;

    set({ error: '' });
    try {
      const result = await sectorumApi.resetPlayerInGalaxy(galaxyId, session.sessionGuid);
      if (result !== ProtocolCodes.SUCCESS && result !== 'SUCCESS') {
        const message = result === ProtocolCodes.PLAYER_IN_CORPORATION
          ? 'You cannot reset your character while you are a member of a corporation. Leave the corporation first, or dissolve it if you are the only member, then try again.'
          : result === ProtocolCodes.IN_BATTLE
            ? 'Wait until combat or a hostile encounter has finished, then try again.'
            : 'The character could not be reset. Please try again.';
        throw new SectorumApiError(message, result);
      }

      if (session.user) {
        useSessionStore.getState().setUser({
          ...session.user,
          galaxies: session.user.galaxies.filter((joinedGalaxyId) => Math.abs(joinedGalaxyId) !== galaxyId),
        });
      }

      resetGalaxyScopedClientState();
      await useGalaxyStore.getState().load();
      return true;
    } catch (error) {
      if (error instanceof SectorumApiError && error.code === ProtocolCodes.SESSION_EXPIRED) {
        useSessionStore.getState().handleExpired();
      }
      set({ error: errorMessage(error) });
      return false;
    }
  },

  async join(input) {
    const session = useSessionStore.getState();
    if (!session.sessionGuid) return false;
    const isDead = session.user?.galaxies?.includes(-input.galaxyId) ?? false;
    if (isDead) {
      set({
        joinStatus: 'idle',
        error:
          'You are already enlisted in this galaxy. Your commander was destroyed and is temporarily knocked out until the next daily exturn.',
      });
      return false;
    }
    const isFirstGalaxyJoin = (session.user?.galaxies.length ?? 0) === 0;
    set({ joinStatus: 'loading', error: '' });
    try {
      const galaxy = get().galaxies.find((candidate) => candidate.galaxyID === input.galaxyId);
      let encryptedPassword = '';
      if (input.password && galaxy?.privateGame) {
        encryptedPassword = funEncrypt(input.password.trim(), String(input.galaxyId));
        const validation = await sectorumApi.validateGalaxyPassword(
          input.galaxyId,
          encryptedPassword,
          session.sessionGuid,
        );
        if (validation !== ProtocolCodes.SUCCESS) {
          throw new SectorumApiError(joinMessage(validation), validation);
        }
      }

      const result = await sectorumApi.joinGalaxy(
        input.galaxyId,
        input.playerName.trim(),
        input.shipName.trim(),
        encryptedPassword,
        input.originStory,
        session.sessionGuid,
      );

      if (result !== 'SUCCESS') {
        throw new SectorumApiError(joinMessage(result), result);
      }

      if (!session.user?.galaxies.some((g) => Math.abs(g) === input.galaxyId)) {
        const updatedUser: SectorumUser = {
          ...session.user!,
          galaxies: [...(session.user?.galaxies ?? []), input.galaxyId],
        };
        useSessionStore.getState().setUser(updatedUser);
      }
      if (isFirstGalaxyJoin) trackEvent('galaxy_join_complete');
      set({ joinStatus: 'idle' });
      await get().load();
      await get().enter(input.galaxyId);
      return true;
    } catch (error) {
      if (error instanceof SectorumApiError && error.code === ProtocolCodes.SESSION_EXPIRED) {
        useSessionStore.getState().handleExpired();
      }
      set({ joinStatus: 'idle', error: errorMessage(error) });
      return false;
    }
  },

  reset() {
    saveReactGalaxy(null);
    set({ galaxies: [], activeGalaxyId: null, status: 'idle', error: '', joinStatus: 'idle' });
  },
}));

interface PublicActivityState {
  activities: GalaxyActivity[];
  status: 'idle' | 'loading' | 'ready' | 'error';
  error: string;
  load: () => Promise<void>;
  reset: () => void;
}

export const usePublicActivityStore = create<PublicActivityState>((set) => ({
  activities: [],
  status: 'idle',
  error: '',

  async load() {
    const { sessionGuid } = useSessionStore.getState();
    set({ status: 'loading', error: '' });
    try {
      const activities = await sectorumApi.getPublicGalaxyActivity(sessionGuid);
      const uniqueActivities = new Map<number, GalaxyActivity>();
      for (const activity of activities) {
        uniqueActivities.set(activity.galaxyLogID, activity);
      }
      set({
        activities: [...uniqueActivities.values()]
          .sort((left, right) => Date.parse(right.logDate) - Date.parse(left.logDate))
          .slice(0, 50),
        status: 'ready',
      });
    } catch (error) {
      set({ status: 'error', error: errorMessage(error) });
    }
  },

  reset() {
    set({ activities: [], status: 'idle', error: '' });
  },
}));

function joinMessage(code: string): string {
  switch (code) {
    case 'INVALIDPASSWORD':
      return 'Invalid galaxy password.';
    case 'NAMEINUSE':
      return 'That player name is already in use or restricted.';
    case ProtocolCodes.PASSWORD_LOCKED_OUT:
      return 'Too many password attempts. Try again in five minutes.';
    default:
      return 'Unable to join this galaxy.';
  }
}

interface PlayerState {
  player: Player | null;
  shipClasses: Record<string, ShipClass>;
  alienClasses: Record<string, AlienClass>;
  planetClasses: Record<string, PlanetClassInfo>;
  status: 'idle' | 'loading' | 'ready' | 'error';
  error: string;
  jettisonStatus: 'idle' | 'loading';
  load: (galaxyId: number) => Promise<void>;
  jettisonCargo: (
    itemKey: 'fuel' | 'organics' | 'equipment' | 'colonists',
    amount: number,
  ) => Promise<boolean>;
  reset: () => void;
}

// Tracks which galaxy had its initial sectorEntryReport check so we don't
// re-show the report on every player reload (warps, trades, combat, etc.).
let _entryReportCheckedForGalaxy: number | null = null;

export const usePlayerStore = create<PlayerState>((set, get) => ({
  player: null,
  shipClasses: {},
  alienClasses: {},
  planetClasses: {},
  status: 'idle',
  error: '',
  jettisonStatus: 'idle',

  async load(galaxyId) {
    const { sessionGuid } = useSessionStore.getState();
    if (!sessionGuid) return;
    const previousPlayer = get().player;
    set({ status: 'loading', error: '' });
    try {
      const loadedPlayer = await sectorumApi.getPlayer(galaxyId, sessionGuid);
      const player = preserveCitadelSession(previousPlayer, loadedPlayer);
      let shipClasses: Record<string, ShipClass> = {};
      let alienClasses: Record<string, AlienClass> = {};
      let planetClasses: Record<string, PlanetClassInfo> = {};
      try {
        const [sc, ac, pc] = await Promise.all([
          sectorumApi.getShipClasses(galaxyId, sessionGuid),
          sectorumApi.getAlienClasses(galaxyId, sessionGuid),
          sectorumApi.getPlanetClasses(galaxyId, sessionGuid)
        ]);
        shipClasses = sc;
        alienClasses = ac;
        planetClasses = pc;
      } catch (error) {
        console.error('Failed to load classes:', error);
        // Class metadata is supplemental to the player payload. Keep the
        // game usable with current values if an older server omits the
        // metadata command, while still honoring an expired session.
        if (error instanceof SectorumApiError && error.code === ProtocolCodes.SESSION_EXPIRED) {
          throw error;
        }
      }
      set({ player, shipClasses, alienClasses, planetClasses, status: 'ready' });
      
      if (player.locationType === 2 && player.currentOuterRimRegionID && player.currentOuterRimSectorNumber) {
        useMapStore.getState().setMapMode('OuterRim');
        await useSectorStore.getState().loadOuterRim(galaxyId, player.currentOuterRimRegionID, player.currentOuterRimSectorNumber);
      } else if (player.currentSectorNumber && player.currentSectorNumber > 0) {
        useMapStore.getState().setMapMode('Core');
        await useSectorStore.getState().load(galaxyId, player.currentSectorNumber);
      }

      // Show any pending sectorEntryReport on first load per galaxy session only.
      // Subsequent reloads (warps, trades, combat) skip this — the movement
      // response already handles entry reports inline during moves.
      if (_entryReportCheckedForGalaxy !== galaxyId) {
        _entryReportCheckedForGalaxy = galaxyId;
        const currentShip = player.ships[String(player.currentShipID)];
        if (currentShip?.sectorEntryReport && !currentShip.sectorEntryReport.includes('NOENTRYREPORT')) {
          const reportParts = currentShip.sectorEntryReport.split(TW_SEPARATOR);
          const reportText = (reportParts[0] || '').replace(/\\n/g, '\n');
          const actionJson = (reportParts[1] || '').replace(/\[QUOTE\]/g, '"');
          const sar = actionJson
            ? parseShipActionResult(parseJsonPayload<Record<string, unknown>>(actionJson))
            : null;
          const needsResolution = sar && [
            SectorEntryStatus.DEFENSIVE_FIGHTERS_CHALLENGE,
            SectorEntryStatus.TOLL_FIGHTERS_CHALLENGE,
            SectorEntryStatus.STAY_OR_GO_FINAL,
          ].includes(sar.sectorEntryStatus as 20 | 30 | 40);

          if (sar && needsResolution) {
            useMovementStore.setState({
              entryPrompt: {
                status: sar.sectorEntryStatus,
                reportText,
                sar,
                fromSector: player.lastSectorNumber || sar.lastSectorNumber || player.currentSectorNumber,
                toSector: sar.sectorNumber || player.currentSectorNumber,
              },
            });
          } else {
            useNoticeStore.getState().addNotice({
              type: 'warning',
              title: 'SECTOR ENTRY REPORT',
              message: reportText,
            });
            // Non-interactive reports can be acknowledged immediately.
            try {
              await sectorumApi.movement.clearSectorEntryReport(galaxyId, currentShip.shipID, sessionGuid);
            } catch {
              // silent clear — report was already shown
            }
          }
        }
      }
      
      // Prepare the Jax tutorial whenever authoritative player state is loaded.
      // The store keeps this idempotent, so existing players are recovered without
      // restarting a First Flight chain that already exists or was completed.
      await useQuestStore.getState().ensureFirstFlightQuest(sectorumApi, galaxyId, player.playerID);
    } catch (error) {
      if (error instanceof SectorumApiError && error.code === ProtocolCodes.SESSION_EXPIRED) {
        useSessionStore.getState().handleExpired();
      }
      set({ status: 'error', error: errorMessage(error) });
    }
  },

  async jettisonCargo(itemKey, amount) {
    const session = useSessionStore.getState();
    const galaxy = useGalaxyStore.getState();
    const player = get().player;
    const ship = player ? player.ships[String(player.currentShipID)] : null;

    if (!session.sessionGuid || !galaxy.activeGalaxyId || !player || !ship || amount <= 0) {
      return false;
    }

    set({ jettisonStatus: 'loading', error: '' });

    try {
      const result = await sectorumApi.jettisonCargo(
        galaxy.activeGalaxyId,
        ship.shipID,
        player.currentSectorNumber,
        itemKey,
        amount,
        session.sessionGuid,
      );

      if (!result.startsWith(ProtocolCodes.SUCCESS)) {
        useNoticeStore.getState().addNotice({
          type: 'danger',
          title: 'JETTISON BLOCKED',
          message: 'Cargo could not be released here. Imperial Space and Safe Zones prohibit jettisoning.',
          raw: result,
        });
        set({ jettisonStatus: 'idle' });
        return false;
      }

      const nextShip = {
        ...ship,
        ...(itemKey === 'fuel' ? { fuelHolds: Math.max(0, ship.fuelHolds - amount) } : {}),
        ...(itemKey === 'organics' ? { organicsHolds: Math.max(0, ship.organicsHolds - amount) } : {}),
        ...(itemKey === 'equipment' ? { equipmentHolds: Math.max(0, ship.equipmentHolds - amount) } : {}),
        ...(itemKey === 'colonists' ? { colonistHolds: Math.max(0, ship.colonistHolds - amount) } : {}),
      };
      const nextPlayer = {
        ...player,
        alignment: itemKey === 'colonists' ? player.alignment - amount : player.alignment,
        ships: { ...player.ships, [String(ship.shipID)]: nextShip },
      };
      set({ player: nextPlayer, jettisonStatus: 'idle' });

      const responseMessage = result.split(TW_SEPARATOR)[1];
      useNoticeStore.getState().addNotice({
        type: itemKey === 'colonists' ? 'warning' : 'success',
        title: itemKey === 'colonists' ? 'COLONIST JETTISON' : 'CARGO JETTISONED',
        message: responseMessage || `Released ${amount.toLocaleString()} ${itemKey} into space.`,
      });
      return true;
    } catch (error) {
      if (error instanceof SectorumApiError && error.code === ProtocolCodes.SESSION_EXPIRED) {
        useSessionStore.getState().handleExpired();
      }
      set({ jettisonStatus: 'idle', error: errorMessage(error) });
      useNoticeStore.getState().addNotice({
        type: 'danger',
        title: 'JETTISON FAILED',
        message: errorMessage(error),
      });
      return false;
    }
  },

  reset() {
    _entryReportCheckedForGalaxy = null;
    set({ player: null, shipClasses: {}, status: 'idle', error: '', jettisonStatus: 'idle' });
  },
}));

interface SectorState {
  sector: Sector | null;
  outerRimSector: OuterRimSector | null;
  status: 'idle' | 'loading' | 'ready' | 'error';
  error: string;
  scanStatus: 'idle' | 'loading';
  scanResult: string;
  load: (galaxyId: number, sectorNumber: number) => Promise<void>;
  loadOuterRim: (galaxyId: number, regionId: number, sectorNumber: number) => Promise<void>;
  runGravityScan: () => Promise<void>;
  reset: () => void;
}

let sectorLoadGeneration = 0;

export const useSectorStore = create<SectorState>((set) => ({
  sector: null,
  outerRimSector: null,
  status: 'idle',
  error: '',
  scanStatus: 'idle',
  scanResult: '',

  async load(galaxyId, sectorNumber) {
    const { sessionGuid } = useSessionStore.getState();
    if (!sessionGuid) return;
    const generation = ++sectorLoadGeneration;
    set({ status: 'loading', error: '' });
    try {
      const [sector, ships] = await Promise.all([
        sectorumApi.getSector(galaxyId, sectorNumber, sessionGuid),
        sectorumApi.getShipsInSector(galaxyId, sectorNumber, true, true, true, sessionGuid),
      ]);
      if (generation !== sectorLoadGeneration
        || useSessionStore.getState().sessionGuid !== sessionGuid
        || usePlayerStore.getState().player?.galaxyID !== galaxyId) return;
      const player = usePlayerStore.getState().player;
      const currentShip = player?.ships[String(player.currentShipID)] ?? null;
      const hasVoltaicStone = hasInventory(currentShip, 'artifactVoltaicStone');
      sector.ships = hasVoltaicStone ? ships.map((s) => ({ ...s, scanned: true })) : ships;
      
      // Update map store with newly arrived sector
      useMapStore.getState().recordVisitedSector(sector);
      
      set({ sector, outerRimSector: null, status: 'ready' });
    } catch (error) {
      if (generation !== sectorLoadGeneration) return;
      if (error instanceof SectorumApiError && error.code === ProtocolCodes.SESSION_EXPIRED) {
        useSessionStore.getState().handleExpired();
      }
      set({ status: 'error', error: errorMessage(error) });
    }
  },

  async loadOuterRim(galaxyId, regionId, sectorNumber) {
    const { sessionGuid } = useSessionStore.getState();
    if (!sessionGuid) return;
    const generation = ++sectorLoadGeneration;
    set({ status: 'loading', error: '' });
    try {
      const sector = await sectorumApi.outerRim.getSector(galaxyId, regionId, sectorNumber, sessionGuid);
      const player = usePlayerStore.getState().player;
      if (generation !== sectorLoadGeneration
        || useSessionStore.getState().sessionGuid !== sessionGuid
        || !player
        || player.galaxyID !== galaxyId
        || player.locationType !== 2
        || player.currentOuterRimRegionID !== regionId
        || player.currentOuterRimSectorNumber !== sectorNumber) return;
      
      const dummyCoreSector: Sector = {
        sectorID: 0, galaxyID: galaxyId, sectorNumber: sectorNumber, sectorName: sector.SectorName, sectorType: sector.SectorType,
        territoryID: 0, homeSector: false, hasPort: false, portType: 0, portClassification: '', navHaz: sector.NavHaz,
        safeZone: false, ring: 0, warps: [], planets: [], sectorItems: [], ships: [], port: null, adventureType: '', navHazExplored: false
      };

      set({ sector: dummyCoreSector, outerRimSector: sector, status: 'ready' });
    } catch (error) {
      if (generation !== sectorLoadGeneration) return;
      if (error instanceof SectorumApiError && error.code === ProtocolCodes.SESSION_EXPIRED) {
        useSessionStore.getState().handleExpired();
      }
      set({ status: 'error', error: errorMessage(error) });
    }
  },

  async runGravityScan() {
    const session = useSessionStore.getState();
    const galaxy = useGalaxyStore.getState();
    const player = usePlayerStore.getState().player;
    if (!session.sessionGuid || !galaxy.activeGalaxyId || !player) return;
    const ship = player.ships[String(player.currentShipID)];
    if (!ship) return;

    set({ scanStatus: 'loading', scanResult: '' });
    try {
      const result = await sectorumApi.runGravityScanner(
        galaxy.activeGalaxyId,
        ship.shipID,
        0,
        session.sessionGuid,
      );
      set({ scanStatus: 'idle', scanResult: result });
    } catch (error) {
      if (error instanceof SectorumApiError && error.code === ProtocolCodes.SESSION_EXPIRED) {
        useSessionStore.getState().handleExpired();
      }
      set({ scanStatus: 'idle', scanResult: errorMessage(error) });
    }
  },

  reset() {
    sectorLoadGeneration += 1;
    set({ sector: null, outerRimSector: null, status: 'idle', error: '', scanStatus: 'idle', scanResult: '' });
  },
}));

function resetGalaxyScopedClientState() {
  useGalaxyStore.getState().reset();
  usePlayerStore.getState().reset();
  useSectorStore.getState().reset();
  useMovementStore.getState().reset();
  usePortStore.getState().reset();
  usePlanetStore.getState().reset();
  useCommunicationsStore.getState().reset();
  useCorporationStore.getState().reset();
  useCombatStore.getState().reset();
  useQuestStore.getState().reset();
  useDeploymentStore.getState().reset();
  useContractStore.getState().reset();
  useAdventureStore.getState().reset();
  useMessageStore.getState().reset();
  useCasinoStore.getState().reset();
  useHostingStore.getState().reset();
  useNoticeStore.getState().clearNotices();
  usePublicActivityStore.getState().reset();
}
