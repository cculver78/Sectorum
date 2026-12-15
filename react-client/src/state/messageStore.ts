import { create } from 'zustand';
import { useSessionStore, usePlayerStore, useSectorStore } from './stores';
import { useNoticeStore } from './noticeStore';
import { useCommunicationsStore } from './useCommunicationsStore';
import { sectorumApi } from '../api/client';
import { ServerMessage, parseServerMessage, strongUnescape } from '../models';
import type { Ship } from '../models';
import { parseJsonPayload } from '../api/protocol';
import { useCombatStore } from '../stores/useCombatStore';
import { isFailureResponse, isSessionExpired } from '../api/protocolCodes';
import { useMovementStore } from './movementStore';
import { useCorporationStore } from './useCorporationStore';

function getMessageShipName(msg: ServerMessage): string {
  const messageShipName = String(msg.shipName || '').trim();
  if (messageShipName) return messageShipName;

  if (msg.obj && typeof msg.obj === 'object' && !Array.isArray(msg.obj)) {
    const shipName = String((msg.obj as Record<string, unknown>).shipName || '').trim();
    if (shipName) return shipName;
  }

  return 'UNKNOWN SHIP';
}

function isStealthMovement(msg: ServerMessage): boolean {
  if (!msg.obj || typeof msg.obj !== 'object' || Array.isArray(msg.obj)) return false;

  const stealthValue = (msg.obj as Record<string, unknown>).stealthModeEnabled;
  return stealthValue === true
    || stealthValue === 1
    || (typeof stealthValue === 'string' && stealthValue.toLowerCase() === 'true');
}

export interface MessageState {
  monitorTimeoutId: number | null;
  messagesProcessed: Set<string>;
  startMonitor: () => void;
  stopMonitor: () => void;
  monitorMessages: () => Promise<void>;
  processMessage: (msg: ServerMessage) => Promise<void>;
  reset: () => void;
}

export const useMessageStore = create<MessageState>((set, get) => ({
  monitorTimeoutId: null,
  messagesProcessed: new Set(),

  startMonitor: () => {
    const { monitorTimeoutId } = get();
    if (monitorTimeoutId !== null) return;

    const runMonitor = async () => {
      await get().monitorMessages();
      
      const { monitorTimeoutId } = get();
      if (monitorTimeoutId === null) return; // Store told us to stop

      const sectorStore = useSectorStore.getState();
      const sectorShips = sectorStore.sector?.ships || [];
      const playerId = usePlayerStore.getState().player?.playerID;
      
      const otherPlayersInSector = sectorShips.some(
        (ship: Ship) => ship.owningPlayerID > 0 && ship.owningPlayerID !== playerId
      );

      const delay = otherPlayersInSector ? 4000 : 8000;

      const nextTimeoutId = window.setTimeout(runMonitor, delay);
      set({ monitorTimeoutId: nextTimeoutId });
    };

    // Run immediately
    const initialTimeoutId = window.setTimeout(runMonitor, 0);
    set({ monitorTimeoutId: initialTimeoutId });
  },

  stopMonitor: () => {
    const { monitorTimeoutId } = get();
    if (monitorTimeoutId !== null) {
      window.clearTimeout(monitorTimeoutId);
      set({ monitorTimeoutId: null });
    }
  },

  reset: () => {
    get().stopMonitor();
    set({ messagesProcessed: new Set() });
  },

  monitorMessages: async () => {
    const session = useSessionStore.getState();
    if (!session.sessionGuid) return;

    const playerState = usePlayerStore.getState();
    const galaxyId = playerState.player?.galaxyID;
    const playerId = playerState.player?.playerID;

    if (!galaxyId || !playerId) return;

    try {
      const result = await sectorumApi.message.getPlayerMessages(
        galaxyId,
        playerId,
        session.sessionGuid
      );

      if (isFailureResponse(result) || isSessionExpired(result)) {
        return;
      }

      const list = parseJsonPayload<Record<string, unknown>[]>(result);
      if (!Array.isArray(list)) return;

      const { messagesProcessed, processMessage } = get();
      const newMessagesProcessed = new Set(messagesProcessed);

      for (const item of list) {
        const msg = parseServerMessage(item);
        if (!messagesProcessed.has(msg.messageID)) {
          try {
            await processMessage(msg);
          } catch (ex) {
            console.error('ERROR PROCESSING MESSAGE', ex);
          }
          newMessagesProcessed.add(msg.messageID);
        }
      }

      set({ messagesProcessed: newMessagesProcessed });

      // Live message routing: polling for Radio and Tavern updates
      const comms = useCommunicationsStore.getState();
      await comms.loadRadioMessages();

      if (comms.activeTavernPortId) {
        await comms.loadTavernPosts(comms.activeTavernPortId);
      }
    } catch (ex) {
      console.error('ERROR MONITORING MESSAGE QUEUE', ex);
    }
  },

  processMessage: async (msg: ServerMessage) => {
    const playerState = usePlayerStore.getState();
    // Repo-man mail historically used the recipient as the notification
    // sender. Keep newemail defensive against that payload while other
    // self-originated messages remain ignored.
    if (msg.key !== 'newemail' && msg.fromPlayerID === playerState.player?.playerID) {
      return;
    }

    if (msg.key === 'alert') {
      useNoticeStore.getState().addNotice({
        type: 'info',
        title: 'GALAXY COMMUNIQUE',
        message: msg.text,
      });
    } else if (msg.key === 'newemail') {
      useNoticeStore.getState().addNotice({
        type: 'success',
        title: 'NEW SUBSPACE MAIL',
        message: 'You have a new subspace mail message.',
      });
      const comms = useCommunicationsStore.getState();
      comms.incrementUnreadCount();
      comms.markMailboxStale();
    } else if (msg.key === 'shipownershipapproval') {
      const status = (msg.data || '').split('|')[1]?.toUpperCase() || 'PENDING';
      const noticeType: 'success' | 'danger' | 'info' = status === 'APPROVED'
        ? 'success'
        : status === 'REJECTED' || status === 'EXPIRED'
          ? 'danger'
          : 'info';
      useNoticeStore.getState().addNotice({
        type: noticeType,
        title: 'SHIP OWNERSHIP APPROVAL',
        message: msg.text || `Ownership approval status: ${status}.`,
      });
      await useCorporationStore.getState().loadOwnershipApprovals();
    } else if (msg.key === 'newhailmessage') {
      let txt = msg.text;
      txt = txt.replace(/___TW___/g, '\n\n');
      const sourceShipName = (msg.data ? strongUnescape(msg.data) : null) || msg.shipName || 'UNKNOWN SHIP';

      if (txt.includes('[SELFIE]')) {
        txt = txt.replace('[SELFIE]', '').trim();
        // Ignoring the Blorp flash for now in React, or handled elsewhere if ported.
      }

      const player = playerState.player;
      const destinationPlayerMatches = msg.toPlayerID <= 0 || msg.toPlayerID === player?.playerID;
      const destinationShipMatches = msg.toShipID <= 0 || Boolean(player?.ships[String(msg.toShipID)]);
      if (!destinationPlayerMatches || !destinationShipMatches) return;

      const route = useCommunicationsStore.getState().receiveHailMessage({
        id: msg.messageID || `${Date.now()}-${Math.random().toString(36).substring(2, 7)}`,
        fromShipID: msg.fromShipID,
        fromPlayerID: msg.fromPlayerID,
        senderName: sourceShipName,
        text: txt,
        timestamp: Date.now(),
      });

      if (route.routed && !route.wasActive && route.contactKey) {
        useCommunicationsStore.getState().setIncomingHailModal({
          sourceName: sourceShipName.toUpperCase(),
          text: txt,
          contactKey: route.contactKey,
        });
        useNoticeStore.getState().addNotice({
          type: 'info',
          title: 'INCOMING HAIL',
          message: `A reply is waiting from ${sourceShipName.toUpperCase()}.`,
        });
      }
    } else if (msg.key === 'hostilewarning') {
      const parts = (msg.data || '').split('|');
      const parsedWarningSectorNumber = Number(parts[2] || 0);
      const warningSectorNumber = Number.isFinite(parsedWarningSectorNumber) && parsedWarningSectorNumber > 0
        ? parsedWarningSectorNumber
        : 0;
      const movement = useMovementStore.getState();
      const currentSectorNumber = playerState.player?.currentSectorNumber || 0;

      // Hostile warnings are queued while the server's delayed encounter task is
      // pending. During Express autopilot, that task can be created in an
      // intermediate sector and polled after the ship has already continued.
      // Only show a warning for the current sector, or for the active destination
      // while a movement request is still in flight.
      const relevantSectorNumber = movement.moving
        ? movement.activeTargetSector ?? currentSectorNumber
        : currentSectorNumber;
      const warningIsRelevant = warningSectorNumber <= 0
        || relevantSectorNumber === warningSectorNumber;
      if (!warningIsRelevant) return;

      const hostileName = (msg.shipName || 'A HOSTILE VESSEL').toUpperCase();
      const seconds = parts[1] || '5';
      useNoticeStore.getState().addNotice({
        type: 'danger',
        title: 'HOSTILE ENCOUNTER DETECTED',
        message: `${hostileName} IS LOCKING WEAPONS! YOU HAVE APPROXIMATELY ${seconds} SECONDS TO WARP AWAY OR DOCK!`,
      });
    } else if (msg.key === 'hostileattack') {
      const hostileName = msg.shipName || 'HOSTILE SHIP';
      useCombatStore.getState().processAutomaticEncounter(strongUnescape(msg.data || ''), false, hostileName, 'YOU');
      const player = playerState.player;
      if (player) {
        await Promise.all([
          playerState.load(player.galaxyID),
          useSectorStore.getState().load(player.galaxyID, player.currentSectorNumber),
        ]);
      }
    } else if (msg.key === 'turntickcompleted') {
      const player = playerState.player;
      if (player) {
        await playerState.load(player.galaxyID);
      }
      useNoticeStore.getState().addNotice({
        type: 'success',
        title: 'TURN TICK',
        message: msg.text || 'TURN TICK COMPLETED!',
      });
    } else if (msg.key === 'exturncompleted') {
      const player = playerState.player;
      if (player) {
        await Promise.all([
          playerState.load(player.galaxyID),
          useSectorStore.getState().load(player.galaxyID, player.currentSectorNumber),
        ]);
      }
      useNoticeStore.getState().addNotice({
        type: 'info',
        title: 'EXTURN',
        message: 'EXTURN COMPLETED!',
      });
    } else if (msg.key === 'planetownershipchanged') {
      const currentSector = playerState.player?.currentSectorNumber;
      if (currentSector === msg.sectorNumber) {
        const parts = (msg.data || '').split('|');
        const owningPlayerID = Number(parts[0] || 0);
        const owningCorporationID = Number(parts[2] || 0);
        const owningPlayerName = strongUnescape(parts[1] || '').trim();
        const owningCorporationName = strongUnescape(parts[3] || '').trim();
        const hasOwner = owningPlayerID > 0
          || owningCorporationID > 0
          || Boolean(owningPlayerName)
          || Boolean(owningCorporationName);
        const planetLabel = msg.planetID > 0 ? `PLANET #${msg.planetID}` : 'PLANET';
        const ownerLabel = owningCorporationName || owningPlayerName || 'ANOTHER COMMANDER';

        useNoticeStore.getState().addNotice({
          type: 'warning',
          title: hasOwner ? 'PLANET CAPTURED' : 'PLANET OWNERSHIP RELEASED',
          message: hasOwner
            ? `${planetLabel} IS NOW CONTROLLED BY ${ownerLabel.toUpperCase()}.`
            : `${planetLabel} IS NO LONGER CLAIMED.`,
          raw: msg.data,
        });

        const sectorStore = useSectorStore.getState();
        if (sectorStore.sector && sectorStore.sector.sectorNumber > 0) {
          const galaxyId = playerState.player?.galaxyID;
          if (galaxyId) {
            await sectorStore.load(galaxyId, sectorStore.sector.sectorNumber);
          }
        }
      }
    } else if (msg.key === 'planetexplodes' || msg.key === 'planetdestroyed') {
      const currentSector = playerState.player?.currentSectorNumber;
      if (currentSector === msg.sectorNumber) {
        useNoticeStore.getState().addNotice({
          type: 'danger',
          title: 'PLANET DESTROYED',
          message: msg.text || `PLANET #${msg.planetID} WAS DESTROYED.`,
          raw: msg.text || undefined,
        });

        const sectorStore = useSectorStore.getState();
        if (sectorStore.sector && sectorStore.sector.sectorNumber > 0) {
          const galaxyId = playerState.player?.galaxyID;
          if (galaxyId) {
            await sectorStore.load(galaxyId, sectorStore.sector.sectorNumber);
          }
        }
      }
    } else if (msg.key === 'shipchanged' || msg.key === 'sectorchanged' || msg.key === 'addship' || msg.key === 'removeship' || msg.key === 'moveship') {
      const currentSector = playerState.player?.currentSectorNumber;
      let shouldReload = false;

      if (msg.key === 'sectorchanged') {
        shouldReload = true;
      } else if (msg.key === 'moveship') {
        const movedIntoCurrentSector = currentSector === msg.toSectorNumber;
        const movedOutOfCurrentSector = currentSector === msg.fromSectorNumber;
        if (movedIntoCurrentSector || movedOutOfCurrentSector) {
          shouldReload = true;

          const shipName = getMessageShipName(msg).toUpperCase();
          if (movedIntoCurrentSector) {
            const announceArrival = () => {
              useNoticeStore.getState().addNotice({
                type: 'info',
                title: 'SHIP ARRIVAL',
                message: `SHIP (${shipName}) JUST WARPED IN TO THE SECTOR!`,
              });
            };

            // Match the classic client: stealth arrivals are announced only
            // after the brief reveal window used by the server-side movement.
            if (isStealthMovement(msg)) {
              window.setTimeout(announceArrival, 2500);
            } else {
              announceArrival();
            }
          } else {
            useNoticeStore.getState().addNotice({
              type: 'info',
              title: 'SHIP DEPARTURE',
              message: `SHIP (${shipName}) JUST WARPED AWAY!`,
            });
          }
        }
      } else {
        if (currentSector === msg.sectorNumber) {
          shouldReload = true;
        }
      }

      if (shouldReload) {
        const sectorStore = useSectorStore.getState();
        if (sectorStore.sector && sectorStore.sector.sectorNumber > 0) {
          
          const galaxyId = playerState.player?.galaxyID;
          if (galaxyId) {
            await sectorStore.load(galaxyId, sectorStore.sector.sectorNumber);
          }
        }
      }
    }
  },
}));
