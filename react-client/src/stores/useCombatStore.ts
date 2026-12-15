import { create } from 'zustand';
import { SectorumApi } from '../api/client';
import { usePlayerStore, useSectorStore, useSessionStore } from '../state/stores';
import { useNoticeStore } from '../state/noticeStore';
import { parseBattleReport, BattleReportViewModel } from '../features/combat/battleReport';
import { parseShipActionResult } from '../models';
import { TW_SEPARATOR } from '../api/protocol';
import { ProtocolCodes } from '../api/protocolCodes';

interface CombatState {
  attacking: boolean;
  targetShipId?: number;
  lastReport?: BattleReportViewModel;
  showBattleReport: boolean;
  clearReport: () => void;
  attack: (api: SectorumApi, targetShipId: number, fighters: number, alienAttacking: boolean) => Promise<void>;
  raid: (api: SectorumApi, targetShipId: number, raidType: string, alienRaiding: boolean) => Promise<void>;
  processAutomaticEncounter: (rawResult: string, isAttacker: boolean, attackerName: string, defenderName: string) => void;
  reset: () => void;
}

export const useCombatStore = create<CombatState>((set, get) => ({
  attacking: false,
  targetShipId: undefined,
  lastReport: undefined,
  showBattleReport: false,

  clearReport: () => {
    set({ showBattleReport: false, lastReport: undefined, targetShipId: undefined });
  },

  reset: () => set({
    attacking: false,
    targetShipId: undefined,
    lastReport: undefined,
    showBattleReport: false,
  }),

  processAutomaticEncounter: (rawResult: string, isAttacker: boolean, attackerName: string, defenderName: string) => {
    try {
      // Typically rawResult looks like "SOMERESULT___TW___{...json...}"
      // We parse out the ShipActionResult
      const parts = rawResult.split(TW_SEPARATOR);
      const jsonStr = parts.length > 1 ? parts[1].replace(/\[QUOTE\]/g, '"') : parts[0];
      const sar = parseShipActionResult(JSON.parse(jsonStr));
      sar.rawJson = rawResult;

      const report = parseBattleReport(sar, isAttacker, attackerName, defenderName);
      
      set({ lastReport: report, showBattleReport: true });
    } catch (e) {
      console.error('Failed to parse combat encounter:', e);
      const reportText = rawResult.split(TW_SEPARATOR)[0].trim() || 'The server returned an unreadable combat result.';
      set({
        lastReport: {
          outcome: 'inconclusive',
          headline: 'COMBAT REPORT RECEIVED',
          summary: 'Some combat telemetry could not be interpreted. The original result is preserved below.',
          attackerName,
          defenderName,
          isPlayerAttacker: isAttacker,
          raw: rawResult,
          parsedData: {
            encounterType: 'unknown',
            rawText: rawResult,
            parseWarnings: ['Combat telemetry could not be parsed.'],
            log: [reportText],
          },
        },
        showBattleReport: true,
      });
    }
  },

  attack: async (api: SectorumApi, targetShipId: number, fighters: number, alienAttacking: boolean) => {
    if (get().attacking) return;
    set({ attacking: true, targetShipId });

    const playerStore = usePlayerStore.getState();
    const sectorStore = useSectorStore.getState();
    const player = playerStore.player;
    const { sessionGuid } = useSessionStore.getState();

    if (!player || !sessionGuid) {
      set({ attacking: false, targetShipId: undefined });
      return;
    }

    try {
      const result = await api.combat.attackShip(
        player.galaxyID,
        player.currentShipID,
        targetShipId,
        fighters,
        alienAttacking,
        sessionGuid,
      );

      if (result === ProtocolCodes.FAILURE) {
        set({ targetShipId: undefined });
        useNoticeStore.getState().addNotice({ type: 'info', message: 'ATTACK FAILED. SERVER REJECTED ACTION.' });
      } else if (result === ProtocolCodes.SHIP_WARPED_AWAY || result === ProtocolCodes.NO_TARGET) {
        set({ targetShipId: undefined });
        useNoticeStore.getState().addNotice({ type: 'info', message: 'TARGET WARPED AWAY OR NO TARGET FOUND.' });
      } else if (result === ProtocolCodes.IN_BATTLE) {
        set({ targetShipId: undefined });
        useNoticeStore.getState().addNotice({ type: 'info', message: 'YOU ARE CURRENTLY IN BATTLE AND CANNOT ATTACK OTHERS.' });
      } else {
        // Parse the result
        const targetShip = sectorStore.sector?.ships.find((ship) => ship.shipID === targetShipId);
        get().processAutomaticEncounter(
          result,
          !alienAttacking,
          alienAttacking ? (targetShip?.shipName || 'ENEMY') : 'YOU',
          alienAttacking ? 'YOU' : (targetShip?.shipName || 'ENEMY')
        );

        // Reload authoritative state
        await Promise.all([
          playerStore.load(player.galaxyID),
          sectorStore.load(player.galaxyID, player.currentSectorNumber)
        ]);
      }
    } catch (e) {
      console.error(e);
      set({ targetShipId: undefined });
      useNoticeStore.getState().addNotice({ type: 'info', message: 'ATTACK ENCOUNTERED AN ERROR.' });
    } finally {
      set({ attacking: false });
    }
  },

  raid: async (api: SectorumApi, targetShipId: number, raidType: string, alienRaiding: boolean) => {
    if (get().attacking) return;
    set({ attacking: true, targetShipId });

    const playerStore = usePlayerStore.getState();
    const sectorStore = useSectorStore.getState();
    const player = playerStore.player;
    const { sessionGuid } = useSessionStore.getState();

    if (!player || !sessionGuid) {
      set({ attacking: false, targetShipId: undefined });
      return;
    }

    try {
      const result = await api.combat.raidShip(
        player.galaxyID,
        player.currentShipID,
        targetShipId,
        raidType,
        alienRaiding,
        sessionGuid,
      );

      if (result === ProtocolCodes.FAILURE) {
        set({ targetShipId: undefined });
        useNoticeStore.getState().addNotice({ type: 'info', message: 'RAID FAILED. SERVER REJECTED ACTION.' });
      } else if (result === ProtocolCodes.SHIP_WARPED_AWAY || result === ProtocolCodes.NO_TARGET) {
        set({ targetShipId: undefined });
        useNoticeStore.getState().addNotice({ type: 'info', message: 'TARGET WARPED AWAY OR NO TARGET FOUND.' });
      } else if (result === ProtocolCodes.IN_BATTLE) {
        set({ targetShipId: undefined });
        useNoticeStore.getState().addNotice({ type: 'info', message: 'YOU ARE CURRENTLY IN BATTLE AND CANNOT RAID OTHERS.' });
      } else {
        // Parse the result
        const targetShip = sectorStore.sector?.ships.find((ship) => ship.shipID === targetShipId);
        get().processAutomaticEncounter(
          result,
          !alienRaiding,
          alienRaiding ? (targetShip?.shipName || 'ENEMY') : 'YOU',
          alienRaiding ? 'YOU' : (targetShip?.shipName || 'ENEMY')
        );

        // Reload authoritative state
        await Promise.all([
          playerStore.load(player.galaxyID),
          sectorStore.load(player.galaxyID, player.currentSectorNumber)
        ]);
      }
    } catch (e) {
      console.error(e);
      set({ targetShipId: undefined });
      useNoticeStore.getState().addNotice({ type: 'info', message: 'RAID ENCOUNTERED AN ERROR.' });
    } finally {
      set({ attacking: false });
    }
  },
}));
