import { create } from 'zustand';
import { sectorumApi, SectorumApiError } from '../api/client';
import { ProtocolCodes, SectorEntryStatus } from '../api/protocolCodes';
import { TW_SEPARATOR, parseJsonPayload } from '../api/protocol';
import { parseShipActionResult, type ShipActionResult } from '../models';
import { useNoticeStore } from './noticeStore';
import { usePlayerStore, useSessionStore, useGalaxyStore } from './stores';
import { useCombatStore } from '../stores/useCombatStore';
import { useQuestStore } from '../stores/useQuestStore';

export interface SectorEntryPrompt {
  status: number;
  reportText: string;
  sar: ShipActionResult;
  fromSector: number;
  toSector: number;
  autopilotPath?: number[];
  autopilotMode?: string;
  allowRedSectors?: boolean;
  requestedDestinationSector?: number;
}

export interface AutopilotHalt {
  currentSectorNumber: number;
  threatSectorNumber: number;
  reasonText: string;
  kind?: 'hazard' | 'red-sector';
  path?: number[];
  apMode?: string;
  allowRedSectors?: boolean;
  requestedDestinationSector?: number;
}

export interface AutopilotResolution {
  path: number[];
  apMode: string;
  action: string;
  battleReportShown: boolean;
  sectorNumber: number;
  allowRedSectors: boolean;
  requestedDestinationSector: number;
}

interface MovementState {
  moving: boolean;
  activeTargetSector: number | null;
  entryPrompt: SectorEntryPrompt | null;
  autopilotHalt: AutopilotHalt | null;
  autopilotResolution: AutopilotResolution | null;
  pendingDepartureWarp: {
    type: 'port' | 'planet';
    toSector: number;
    usingWormDrive?: boolean;
    usingAutopilot?: boolean;
    pathStr?: string;
    apMode?: string;
    usingCompass?: boolean;
    allowRedSectors?: boolean;
    requestedDestinationSector?: number;
  } | null;
  dangerSectorPrompt: {
    dangerSectorNumber: number;
    toSectorNumber: number;
    usingWormDrive: boolean;
    usingAutopilot: boolean;
    pathStr: string;
    apMode: string;
    usingCompass: boolean;
    skipDepartureCheck: boolean;
    skipNavSentinelCheck: boolean;
    requestedDestinationSector: number;
  } | null;
  moveShip: (
    toSectorNumber: number,
    usingWormDrive?: boolean,
    usingAutopilot?: boolean,
    pathStr?: string,
    apMode?: string,
    usingCompass?: boolean,
    skipDepartureCheck?: boolean,
    skipNavSentinelCheck?: boolean,
    allowRedSectors?: boolean,
    requestedDestinationSector?: number,
    skipDangerNoteCheck?: boolean,
  ) => Promise<boolean>;
  confirmDangerMove: () => Promise<boolean>;
  cancelDangerMove: () => void;
  continueMove: (stepAction: string) => Promise<boolean>;
  clearEntryPrompt: () => Promise<void>;
  clearAutopilotHalt: () => void;
  clearAutopilotResolution: () => void;
  cancelDepartureWarp: () => void;
  navSentinelDanger: { sectorNumber: number, warningText: string } | null;
  clearNavSentinelDanger: () => void;
  reset: () => void;
}

interface PlanetaryDefenseNotice {
  type: 'danger';
  title: string;
}

function getPlanetaryDefenseNotice(reportText: string): PlanetaryDefenseNotice | null {
  const report = reportText.toUpperCase();
  const hasTractorBeam = report.includes('TRACTOR BEAM');
  const hasIonCannon = report.includes('ION CANNON');

  if (!hasTractorBeam && !hasIonCannon) return null;

  return {
    type: 'danger',
    title: hasTractorBeam && hasIonCannon
      ? 'PLANETARY DEFENSES FIRED'
      : hasTractorBeam
        ? 'TRACTOR BEAM ENGAGED'
        : 'ION CANNON FIRE',
  };
}

export const useMovementStore = create<MovementState>((set, get) => ({
  moving: false,
  activeTargetSector: null,
  entryPrompt: null,
  autopilotHalt: null,
  autopilotResolution: null,
  pendingDepartureWarp: null,
  dangerSectorPrompt: null,
  navSentinelDanger: null,

  clearNavSentinelDanger: () => set({ navSentinelDanger: null }),
  clearAutopilotHalt: () => set({ autopilotHalt: null }),
  clearAutopilotResolution: () => set({ autopilotResolution: null }),
  confirmDangerMove: async () => {
    const prompt = get().dangerSectorPrompt;
    if (!prompt) return false;

    set({ dangerSectorPrompt: null });
    return get().moveShip(
      prompt.toSectorNumber,
      prompt.usingWormDrive,
      prompt.usingAutopilot,
      prompt.pathStr,
      prompt.apMode,
      prompt.usingCompass,
      prompt.skipDepartureCheck,
      prompt.skipNavSentinelCheck,
      false,
      prompt.requestedDestinationSector,
      true,
    );
  },
  cancelDangerMove: () => set({ dangerSectorPrompt: null }),

  moveShip: async function (
    toSectorNumber: number,
    usingWormDrive = false,
    usingAutopilot = false,
    pathStr = '',
    apMode = 'NONE',
    usingCompass = false,
    skipDepartureCheck = false,
    skipNavSentinelCheck = false,
    allowRedSectors = false,
    requestedDestinationSector = 0,
    skipDangerNoteCheck = false,
  ) {
    if (get().moving) return false;

    const session = useSessionStore.getState();
    const galaxyId = useGalaxyStore.getState().activeGalaxyId;
    const player = usePlayerStore.getState().player;

    if (!session.sessionGuid || !galaxyId || !player) return false;
    const ship = player.ships[String(player.currentShipID)];
    if (!ship) return false;

    set({ autopilotHalt: null, autopilotResolution: null });

    if (!skipDepartureCheck && ship.currentPortID > 0) {
      const pendingDeparture: NonNullable<MovementState['pendingDepartureWarp']> = {
        type: 'port', toSector: toSectorNumber, usingAutopilot, pathStr, apMode, usingCompass,
      };
      if (usingWormDrive) pendingDeparture.usingWormDrive = true;
      if (allowRedSectors) pendingDeparture.allowRedSectors = true;
      if (requestedDestinationSector > 0) pendingDeparture.requestedDestinationSector = requestedDestinationSector;
      set({ pendingDepartureWarp: pendingDeparture });
      return false;
    }

    if (!skipDepartureCheck && ship.currentPlanetID > 0) {
      const pendingDeparture: NonNullable<MovementState['pendingDepartureWarp']> = {
        type: 'planet', toSector: toSectorNumber, usingAutopilot, pathStr, apMode, usingCompass,
      };
      if (usingWormDrive) pendingDeparture.usingWormDrive = true;
      if (allowRedSectors) pendingDeparture.allowRedSectors = true;
      if (requestedDestinationSector > 0) pendingDeparture.requestedDestinationSector = requestedDestinationSector;
      set({ pendingDepartureWarp: pendingDeparture });
      return false;
    }

    if (!usingAutopilot && !skipDangerNoteCheck) {
      const { useMapStore } = await import('./mapStore');
      const mapState = useMapStore.getState();
      if (!mapState.hasLoaded) {
        await mapState.loadMapData();
      }

      const loadedMapState = useMapStore.getState();
      if (!loadedMapState.hasLoaded) {
        useNoticeStore.getState().addNotice({
          type: 'danger',
          title: 'DANGER NOTES UNAVAILABLE',
          message: 'Movement was canceled because the flight computer could not verify your personal Danger map notes.',
        });
        return false;
      }

      const candidateSectors = pathStr
        .split('_')
        .map(Number)
        .filter((sectorNumber) => Number.isFinite(sectorNumber) && sectorNumber > 0);
      if (candidateSectors.length === 0) candidateSectors.push(toSectorNumber);

      const dangerSectorNumber = candidateSectors.find((sectorNumber) => loadedMapState.mapNotes[sectorNumber]?.badSector);
      if (dangerSectorNumber !== undefined) {
        set({
          dangerSectorPrompt: {
            dangerSectorNumber,
            toSectorNumber,
            usingWormDrive,
            usingAutopilot,
            pathStr,
            apMode,
            usingCompass,
            skipDepartureCheck,
            skipNavSentinelCheck,
            requestedDestinationSector,
          },
        });
        return false;
      }
    }

    if (!usingAutopilot && !usingWormDrive && !skipNavSentinelCheck) {
      const hasSentinel = ship.inventory.some((i) => i.itemKey === 'itemNavSentinel' && i.count > 0);
      const hasSpectro = ship.inventory.some((i) => i.itemKey === 'itemSpectrographicScanner' && i.count > 0);
      const hasGravity = ship.inventory.some((i) => i.itemKey === 'itemGravityScanner' && i.count > 0);

      if (hasSentinel && (hasSpectro || hasGravity)) {
        set({ moving: true });
        try {
          const scanRes = await sectorumApi.movement.navSentinelScan(galaxyId, ship.shipID, toSectorNumber, session.sessionGuid);
          if (scanRes && scanRes.startsWith('DANGER')) {
            const parts = scanRes.split('|');
            const hasSpectroScan = parts[1] === '1';
            const fighters = parseInt(parts[2] || '0');
            const mines = parseInt(parts[3] || '0');
            const navHaz = parseFloat(parts[4] || '0');
            
            let warningText = `Nav Sentinel has detected severe dangers in Sector ${toSectorNumber}:\n\n`;
            if (fighters > 0) warningText += `• Enemy Fighters Detected\n`;
            if (mines > 0) warningText += `• Enemy Sentry Mines Detected\n`;
            if (navHaz > 0) warningText += `• Navigation Hazard (${navHaz.toFixed(1)}%)\n`;
            
            if (!hasSpectroScan && fighters === 0 && mines === 0 && navHaz === 0) {
                warningText += `• Anomalous energy signatures detected. (Requires Spectrographic Scanner for details)\n`;
            }

            set({ navSentinelDanger: { sectorNumber: toSectorNumber, warningText }, moving: false });
            return false;
          }
        } catch (e) {
          console.error('Nav Sentinel scan failed', e);
        }
        set({ moving: false });
      }
    }

    if (player.turnsLeft < 1) {
      useNoticeStore.getState().addNotice({
        type: 'warning',
        title: 'INSUFFICIENT TURNS',
        message: 'Not enough turns remaining to initiate warp jump.',
      });
      return false;
    }

    set({ moving: true, activeTargetSector: toSectorNumber });

    try {
      const result = await sectorumApi.movement.moveShip(
        galaxyId,
        ship.shipID,
        toSectorNumber,
        usingWormDrive,
        usingAutopilot,
        pathStr,
        apMode,
        usingCompass,
        session.sessionGuid,
        allowRedSectors,
        requestedDestinationSector,
      );

      if (result === ProtocolCodes.NOT_ENOUGH_TURNS) {
        useNoticeStore.getState().addNotice({
          type: 'danger',
          title: 'WARP FAILED',
          message: 'Unable to move ship. Not enough turns remaining.',
          raw: result,
        });
        set({ moving: false, activeTargetSector: null });
        return false;
      }

      if (result === ProtocolCodes.NOT_ENOUGH_FUEL) {
        useNoticeStore.getState().addNotice({
          type: 'danger',
          title: 'WARP FAILED',
          message: 'Unable to move ship. Not enough fuel remaining.',
          raw: result,
        });
        set({ moving: false, activeTargetSector: null });
        return false;
      }

      if (result === ProtocolCodes.IN_BATTLE) {
        useNoticeStore.getState().addNotice({
          type: 'danger',
          title: 'WARP FAILED',
          message: 'Unable to move ship. Ship is in battle.',
          raw: result,
        });
        set({ moving: false, activeTargetSector: null });
        return false;
      }

      if (result.startsWith(ProtocolCodes.FAILURE)) {
        const diagParts = result.split('|');
        const redSectorPart = diagParts.find((part) => part.startsWith('sector='));
        if (usingAutopilot && diagParts.includes(ProtocolCodes.AUTOPILOT_RED_SECTOR)) {
          const threatSectorNumber = redSectorPart ? Number(redSectorPart.split('=')[1]) : toSectorNumber;
          set({
            moving: false,
            activeTargetSector: null,
            autopilotHalt: {
              currentSectorNumber: usePlayerStore.getState().player?.currentSectorNumber || player.currentSectorNumber,
              threatSectorNumber: Number.isFinite(threatSectorNumber) ? threatSectorNumber : toSectorNumber,
              reasonText: `Autopilot stopped before entering Sector #${threatSectorNumber || toSectorNumber}, which is marked DANGER in your map notes.`,
              kind: 'red-sector',
              path: pathStr.split('_').map(Number).filter((sectorNumber) => Number.isFinite(sectorNumber) && sectorNumber > 0),
              apMode,
              allowRedSectors,
              requestedDestinationSector,
            },
          });
          return false;
        }
        if (diagParts.some((p) => p.startsWith('FEDSPACE_SECTOR_FULL') || p.startsWith('SECTOR_SHIP_LIMIT'))) {
          const maxPart = diagParts.find((p) => p.startsWith('max='));
          const maxLimit = maxPart ? maxPart.split('=')[1] : '10';
          useNoticeStore.getState().addNotice({
            type: 'warning',
            title: 'FEDERATION SECTOR AT CAPACITY',
            message: `Federation regulations limit sectors 1–10 to ${maxLimit} ships. Sector #${toSectorNumber} has reached maximum occupancy.`,
            raw: result,
          });
          set({ moving: false, activeTargetSector: null });
          return false;
        }
        const reason = diagParts.length > 1 ? diagParts.slice(1).join(' ') : '';
        useNoticeStore.getState().addNotice({
          type: 'danger',
          title: 'WARP FAILED',
          message: `Navigation computer rejected the jump command.${reason ? ` [${reason}]` : ''}`,
          raw: result,
        });
        set({ moving: false, activeTargetSector: null });
        return false;
      }

      // Check if entry report exists
      if (!result.includes(ProtocolCodes.NO_ENTRY_REPORT)) {
        const parts = result.split(TW_SEPARATOR);
        const reportText = (parts[0] || '').replace(/\\n/g, '\n');
        const shipActionJson = (parts[1] || '').replace(/\[QUOTE\]/g, '"');

        if (shipActionJson) {
          const sar = parseShipActionResult(parseJsonPayload<Record<string, unknown>>(shipActionJson));
          const planetaryDefenseNotice = getPlanetaryDefenseNotice(reportText);

          // Reload authoritative state
          await usePlayerStore.getState().load(galaxyId);
          await useQuestStore.getState().evaluateQuests(sectorumApi, galaxyId, player.playerID);

          // Quest cargo cache retrieved notification
          if (sar.cargoCacheRetrieved) {
            useNoticeStore.getState().addNotice({
              type: 'success',
              title: "JAX'S CARGO CACHE RETRIEVED",
              message: 'Quest complete! Go to Operations to claim your reward.',
            });
          }

          // Homeworld discovery notification
          if (sar.discoveredHomeworldKey) {
            const speciesName =
              sar.discoveredHomeworldKey.charAt(0).toUpperCase() +
              sar.discoveredHomeworldKey.slice(1);
            useNoticeStore.getState().addNotice({
              type: 'success',
              title: `${speciesName.toUpperCase()} HOMEWORLD DISCOVERED`,
              message: `Your visit to the ${speciesName} homeworld has been recorded.`,
            });
          }

          if (
            sar.sectorEntryStatus === SectorEntryStatus.DEFENSIVE_FIGHTERS_CHALLENGE ||
            sar.sectorEntryStatus === SectorEntryStatus.TOLL_FIGHTERS_CHALLENGE ||
            sar.sectorEntryStatus === SectorEntryStatus.STAY_OR_GO_FINAL
          ) {
            const actualSectorNumber = sar.stoppingSector > 0
              ? sar.stoppingSector
              : sar.sectorNumber > 0
                ? sar.sectorNumber
                : toSectorNumber;
            const autopilotPath = usingAutopilot
              ? pathStr.split('_').map(Number).filter((sectorNumber) => Number.isFinite(sectorNumber) && sectorNumber > 0)
              : undefined;
            // Continuation prompt needed
            set({
              moving: false,
              activeTargetSector: null,
              entryPrompt: {
                status: sar.sectorEntryStatus,
                reportText,
                sar,
                fromSector: sar.lastSectorNumber > 0 ? sar.lastSectorNumber : player.currentSectorNumber,
                toSector: actualSectorNumber,
                autopilotPath,
                autopilotMode: usingAutopilot ? apMode : undefined,
                allowRedSectors: usingAutopilot ? allowRedSectors : undefined,
                requestedDestinationSector: usingAutopilot ? requestedDestinationSector : undefined,
              },
            });

            if (planetaryDefenseNotice) {
              useNoticeStore.getState().addNotice({
                ...planetaryDefenseNotice,
                message: reportText,
                raw: result,
              });
            }

            useNoticeStore.getState().addNotice({
              type: 'warning',
              title: 'SECTOR ENTRY CHALLENGE',
              message: `Sector #${actualSectorNumber} entry requires commander resolution.`,
              raw: result,
            });
            return true;
          }

          if (/ENEMY FIGHTERS ATTACK YOUR SHIP!|SHIP COMBAT STRENGTH/i.test(reportText)) {
            useCombatStore.getState().processAutomaticEncounter(
              result,
              false,
              'ENEMY FIGHTERS',
              'YOU',
            );
          }

          if (sar.actionTerminated) {
            useNoticeStore.getState().addNotice({
              type: planetaryDefenseNotice?.type || 'danger',
              title: planetaryDefenseNotice?.title || 'WARP TERMINATED',
              message: reportText || `Ship movement terminated before reaching Sector #${toSectorNumber}.`,
              raw: result,
            });
            set({ moving: false, activeTargetSector: null });
            return false;
          }

          const navSentinelIndex = reportText.toUpperCase().indexOf('NAV SENTINEL:');
          if (usingAutopilot && navSentinelIndex >= 0) {
            const navSentinelText = reportText.slice(navSentinelIndex).trim();
            const threatMatch = navSentinelText.match(/SECTOR\s+#(\d+)/i);
            set({
              autopilotHalt: {
                currentSectorNumber: sar.stoppingSector > 0 ? sar.stoppingSector : toSectorNumber,
                threatSectorNumber: threatMatch ? Number(threatMatch[1]) : toSectorNumber,
                reasonText: navSentinelText,
                kind: 'hazard',
                path: pathStr.split('_').map(Number).filter((sectorNumber) => Number.isFinite(sectorNumber) && sectorNumber > 0),
                apMode,
                allowRedSectors,
                requestedDestinationSector,
              },
            });
          }

          useNoticeStore.getState().addNotice({
            type: planetaryDefenseNotice?.type || (sar.podded || sar.killed ? 'danger' : 'info'),
            title: planetaryDefenseNotice?.title || 'SECTOR ENTRY REPORT',
            message: reportText || `Arrived in Sector #${sar.stoppingSector > 0 ? sar.stoppingSector : toSectorNumber}.`,
            raw: result,
          });
        }
      } else {
        // Normal arrival without hazard report
        await usePlayerStore.getState().load(galaxyId);
        await useQuestStore.getState().evaluateQuests(sectorumApi, galaxyId, player.playerID);
        useNoticeStore.getState().addNotice({
          type: 'success',
          title: 'WARP SUCCESSFUL',
          message: `Hyperspace conduit traversed. Arrived in Sector #${toSectorNumber}.`,
        });
      }

      set({ moving: false, activeTargetSector: null });
      return true;
    } catch (error) {
      if (error instanceof SectorumApiError && error.code === ProtocolCodes.SESSION_EXPIRED) {
        useSessionStore.getState().handleExpired();
      }
      useNoticeStore.getState().addNotice({
        type: 'danger',
        title: 'WARP ERROR',
        message: error instanceof Error ? error.message : 'Movement command could not be completed.',
      });
      set({ moving: false, activeTargetSector: null });
      return false;
    }
  },

  async continueMove(stepAction: string) {
    const prompt = get().entryPrompt;
    if (!prompt) return false;

    const session = useSessionStore.getState();
    const galaxyId = useGalaxyStore.getState().activeGalaxyId;
    const player = usePlayerStore.getState().player;

    if (!session.sessionGuid || !galaxyId || !player) return false;

    set({ moving: true });
    try {
      const result = await sectorumApi.movement.continueShipMove(
        galaxyId,
        player.currentShipID,
        prompt.sar.sectorNumber || prompt.toSector,
        prompt.status,
        stepAction,
        session.sessionGuid,
      );

      const normalizedResult = result.trim();
      if (normalizedResult === ProtocolCodes.FAILURE || normalizedResult.toUpperCase() === 'FAILURE') {
        set({ moving: false });
        useNoticeStore.getState().addNotice({
          type: 'danger',
          title: 'MOVEMENT ACTION FAILED',
          message: 'The server could not resolve that sector-entry action. The entry decision remains open.',
          raw: result,
        });
        return false;
      }

      const parts = result.split(TW_SEPARATOR);
      const reportText = (parts[0] || '').replace(/\\n/g, '\n');
      const planetaryDefenseNotice = getPlanetaryDefenseNotice(reportText);
      const sar = parts[1]
        ? parseShipActionResult(parseJsonPayload<Record<string, unknown>>(parts[1].replace(/\[QUOTE\]/g, '"')))
        : null;
      const action = stepAction.trim().toUpperCase();
      const isAttack = action.includes('ATTACK');
      const battleReportShown = isAttack && Boolean(sar);

      if (battleReportShown && sar) {
        useCombatStore.getState().processAutomaticEncounter(
          result,
          false,
          'ENEMY FIGHTERS',
          'YOU',
        );
      }

      await usePlayerStore.getState().load(galaxyId);
      await useQuestStore.getState().evaluateQuests(sectorumApi, galaxyId, player.playerID);

      const autopilotPath = prompt.autopilotPath;
      const autopilotMode = prompt.autopilotMode;
      const resolvedSectorNumber = sar && sar.stoppingSector > 0
        ? sar.stoppingSector
        : sar && sar.sectorNumber > 0
          ? sar.sectorNumber
          : prompt.toSector;
      const canResumeAutopilot = Boolean(
        autopilotPath?.length
          && autopilotMode
          && !(sar?.actionTerminated || sar?.killed || sar?.podded || sar?.destroyed || sar?.disabled),
      );

      set({
        entryPrompt: null,
        moving: false,
        autopilotResolution: canResumeAutopilot
          ? {
              path: autopilotPath!,
              apMode: autopilotMode!,
              action,
              battleReportShown,
              sectorNumber: resolvedSectorNumber,
              allowRedSectors: prompt.allowRedSectors ?? false,
              requestedDestinationSector: prompt.requestedDestinationSector ?? 0,
            }
          : null,
      });

      if (!battleReportShown) {
        useNoticeStore.getState().addNotice({
          type: planetaryDefenseNotice?.type || 'success',
          title: planetaryDefenseNotice?.title || 'MOVEMENT ACTION RESOLVED',
          message: planetaryDefenseNotice
            ? reportText || `Sector entry action "${stepAction}" resolved.`
            : `Sector entry action "${stepAction}" resolved.`,
          raw: result,
        });
      }

      return true;
    } catch (error) {
      if (error instanceof SectorumApiError && error.code === ProtocolCodes.SESSION_EXPIRED) {
        useSessionStore.getState().handleExpired();
      }
      set({ moving: false });
      useNoticeStore.getState().addNotice({
        type: 'danger',
        title: 'CONTINUATION ERROR',
        message: error instanceof Error ? error.message : 'Movement resolution failed.',
      });
      return false;
    }
  },

  async clearEntryPrompt() {
    const session = useSessionStore.getState();
    const galaxyId = useGalaxyStore.getState().activeGalaxyId;
    const player = usePlayerStore.getState().player;

    if (session.sessionGuid && galaxyId && player) {
      try {
        await sectorumApi.movement.clearSectorEntryReport(
          galaxyId,
          player.currentShipID,
          session.sessionGuid,
        );
      } catch {
        // silent clear
      }
    }

    set({ entryPrompt: null });
  },

  cancelDepartureWarp: () => {
    set({ pendingDepartureWarp: null });
  },

  reset: () => {
    set({
      moving: false,
      activeTargetSector: null,
      entryPrompt: null,
      autopilotHalt: null,
      autopilotResolution: null,
      pendingDepartureWarp: null,
      dangerSectorPrompt: null,
    });
  },
}));
