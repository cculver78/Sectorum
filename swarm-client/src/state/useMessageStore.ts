import { create } from 'zustand';
import { SectorumApiError, sectorumApi } from '../api/client';
import { ProtocolCodes } from '../api/protocolCodes';
import { useSessionStore } from './useSessionStore';
import { useGameStore } from './useGameStore';
import { strongUnescape } from '../utils/unescape';
import { EventNormalizer } from '../events/EventNormalizer';
import { globalEventDispatcher } from '../events/EventDispatcher';

export interface GameEvent {
  id: number;
  time: string;
  message: string;
}

interface MessageState {
  isPolling: boolean;
  pollIntervalId: number | null;
  events: GameEvent[];
  processedMessageIds: Set<string>;
  startPolling: () => void;
  stopPolling: () => void;
  addEvent: (msg: string) => void;
  pollMessages: () => Promise<void>;
  reset: () => void;
}

let nextEventId = 1;

export function parseIncomingMessages(
  raw: string,
  processedIds: Set<string>
): {
  eventsToAdd: string[];
  needsSectorReload: boolean;
  needsPlayerReload: boolean;
} {
  const trimmed = raw.trim();
  if (!trimmed || trimmed === '[]' || trimmed === 'NOENTRIES' || trimmed === 'NOMESSAGES') {
    return { eventsToAdd: [], needsSectorReload: false, needsPlayerReload: false };
  }

  const eventsToAdd: string[] = [];
  let needsSectorReload = false;
  let needsPlayerReload = false;

  // Attempt JSON parsing first (standard Sectorum API format)
  let parsedList: unknown = null;
  try {
    parsedList = JSON.parse(trimmed);
  } catch {
    parsedList = null;
  }

  if (Array.isArray(parsedList)) {
    for (const item of parsedList) {
      if (!item || typeof item !== 'object') continue;
      const msg = item as Record<string, unknown>;
      const messageID = String(msg.messageID || '');
      if (messageID) {
        if (processedIds.has(messageID)) continue;
        processedIds.add(messageID);
      }

      const key = strongUnescape(String(msg.key || '')).toLowerCase().trim();
      const text = strongUnescape(String(msg.text || '')).trim();
      const playerName = strongUnescape(String(msg.playerName || '')).trim();
      const shipName = strongUnescape(String(msg.shipName || '')).trim();
      const toSector = msg.toSectorNumber || msg.sectorNumber;

      if (key === 'moveship') {
        eventsToAdd.push(
          `Ship movement: ${playerName || 'Unknown'} (${shipName || 'Ship'}) to Sector ${toSector || '?'}`
        );
        needsSectorReload = true;
        void globalEventDispatcher.dispatch(
          EventNormalizer.normalizeRaw(
            'shipEnteredSector',
            {
              ship: {
                id: String(msg.shipID || shipName || 'ship'),
                name: shipName || 'Ship',
                owner: playerName || 'Unknown',
              },
              sector: Number(toSector) || 0,
            },
            'SERVER'
          )
        );
      } else if (key === 'hostilewarning') {
        eventsToAdd.push(`WARNING: ${text || 'Hostile activity detected in sector!'}`);
        needsSectorReload = true;
        needsPlayerReload = true;
        void globalEventDispatcher.dispatch(
          EventNormalizer.normalizeRaw(
            'hostileDetected',
            {
              ship: {
                id: String(msg.shipID || 'hostile'),
                name: text || 'Hostile Contact',
                isHostile: true,
              },
              sector: Number(toSector) || 0,
            },
            'SERVER'
          )
        );
      } else if (key === 'hostileattack' || key === 'combat') {
        eventsToAdd.push(`ALERT: ${text || 'Under attack by hostiles!'}`);
        needsSectorReload = true;
        needsPlayerReload = true;
        void globalEventDispatcher.dispatch(
          EventNormalizer.normalizeRaw(
            'attacked',
            {
              attacker: text || 'Hostile',
              sector: Number(toSector) || 0,
            },
            'SERVER'
          )
        );
      } else if (key === 'planetexplodes') {
        eventsToAdd.push(`ALERT: ${text || 'Planet explosion detected.'}`);
        needsSectorReload = true;
        void globalEventDispatcher.dispatch(
          EventNormalizer.normalizeRaw(
            'planetDestroyed',
            {
              planetName: text || 'Planet',
              sector: Number(toSector) || 0,
            },
            'SERVER'
          )
        );
      } else if (key === 'battlereport') {
        eventsToAdd.push(text ? `Battle report: ${text}` : 'Battle report received.');
        needsPlayerReload = true;
        void globalEventDispatcher.dispatch(
          EventNormalizer.normalizeRaw(
            'battleReport',
            {
              summary: text || 'Battle report received',
            },
            'SERVER'
          )
        );
      } else if (key === 'planetownershipchanged') {
        eventsToAdd.push(text ? `Planet: ${text}` : 'Planet ownership has changed.');
        needsSectorReload = true;
      } else if (key === 'turntick' || key === 'turntickcompleted') {
        eventsToAdd.push(text || 'Turn tick completed.');
        needsPlayerReload = true;
        void globalEventDispatcher.dispatch(
          EventNormalizer.normalizeRaw(
            'turnTick',
            {
              turn: Number(msg.turn || 0),
            },
            'SERVER'
          )
        );
      } else if (key === 'exturn' || key === 'exturncompleted') {
        eventsToAdd.push(text || 'Exturn sweep completed.');
        needsPlayerReload = true;
        void globalEventDispatcher.dispatch(
          EventNormalizer.normalizeRaw(
            'serverTick',
            {
              tick: Date.now(),
            },
            'SERVER'
          )
        );
      } else if (key === 'newemail' || key === 'mail') {
        eventsToAdd.push(playerName ? `New mail received from ${playerName}.` : 'New mail received.');
        needsPlayerReload = true;
        void globalEventDispatcher.dispatch(
          EventNormalizer.normalizeRaw(
            'mailReceived',
            {
              message: {
                id: messageID,
                sender: playerName || 'Unknown',
                subject: text || 'Subspace Communication',
                preview: text || '',
                timestamp: Date.now(),
              },
            },
            'SERVER'
          )
        );
      } else if (key === 'newhailmessage' || key === 'hail' || key === 'commreceived') {
        eventsToAdd.push(playerName ? `Communication received from ${playerName}.` : 'Communication received.');
        void globalEventDispatcher.dispatch(
          EventNormalizer.normalizeRaw(
            'commReceived',
            {
              message: {
                sender: playerName || 'Unknown',
                text: text || '',
                channel: 'hail',
              },
            },
            'SERVER'
          )
        );
      } else if (key === 'news' || key === 'galaxynews' || key === 'newsreceived') {
        eventsToAdd.push(text || 'Galaxy news received.');
        void globalEventDispatcher.dispatch(
          EventNormalizer.normalizeRaw(
            'newsReceived',
            { headline: text || 'Galaxy news', body: text || '' },
            'SERVER'
          )
        );
      } else if (key === 'corporationmessage' || key === 'corpmessage' || key === 'corpmail') {
        eventsToAdd.push(text ? `Corporation message: ${text}` : 'Corporation message received.');
        void globalEventDispatcher.dispatch(
          EventNormalizer.normalizeRaw(
            'corporationMessage',
            { sender: playerName || 'Corporation', text: text || '' },
            'SERVER'
          )
        );
      } else if (key === 'shipdestroyed' || key === 'shipdestroy' || key === 'destroyed') {
        const destroyedShipName = shipName || playerName || text || 'Ship';
        eventsToAdd.push(`ALERT: ${destroyedShipName} was destroyed.`);
        needsSectorReload = true;
        void globalEventDispatcher.dispatch(
          EventNormalizer.normalizeRaw(
            'shipDestroyed',
            { shipName: destroyedShipName, sector: Number(toSector) || 0 },
            'SERVER'
          )
        );
      } else if (text) {
        eventsToAdd.push(text);
      } else if (key && key !== '[]' && key !== 'noentries') {
        eventsToAdd.push(`Event: ${key}`);
      }
    }

    return { eventsToAdd, needsSectorReload, needsPlayerReload };
  }

  // Fallback for pipe-delimited format
  if (trimmed.includes('|')) {
    const parts = trimmed.split('|');
    let i = 0;
    while (i < parts.length) {
      const type = strongUnescape(parts[i] || '').toLowerCase().trim();
      if (!type || type === '[]' || type === 'noentries') {
        i++;
        continue;
      }

      if (type === 'moveship') {
        const dest = strongUnescape(parts[i + 1] || '?');
        const pilot = strongUnescape(parts[i + 2] || 'Unknown');
        eventsToAdd.push(`Ship movement detected: ${pilot} to ${dest}`);
        needsSectorReload = true;
        void globalEventDispatcher.dispatch(
          EventNormalizer.normalizeRaw(
            'shipEnteredSector',
            {
              ship: { id: pilot, name: pilot, owner: pilot },
              sector: Number(dest) || 0,
            },
            'SERVER'
          )
        );
        i += 3;
      } else if (type === 'hostilewarning') {
        eventsToAdd.push('WARNING: Hostile activity detected in sector!');
        needsSectorReload = true;
        needsPlayerReload = true;
        void globalEventDispatcher.dispatch(
          EventNormalizer.normalizeRaw(
            'hostileDetected',
            { ship: { id: 'hostile', name: 'Hostile Contact', isHostile: true }, sector: 0 },
            'SERVER'
          )
        );
        i += 1;
      } else if (type === 'hostileattack' || type === 'combat') {
        eventsToAdd.push('ALERT: Under attack by hostiles!');
        needsSectorReload = true;
        needsPlayerReload = true;
        void globalEventDispatcher.dispatch(
          EventNormalizer.normalizeRaw(
            'attacked',
            { attacker: 'Hostile', sector: 0 },
            'SERVER'
          )
        );
        i += 1;
      } else if (type === 'planetexplodes') {
        const planetId = parts[i + 1] || '';
        eventsToAdd.push(`ALERT: Planet explosion detected${planetId ? ` (${planetId})` : ''}`);
        needsSectorReload = true;
        void globalEventDispatcher.dispatch(
          EventNormalizer.normalizeRaw(
            'planetDestroyed',
            { planetName: planetId || 'Planet', sector: 0 },
            'SERVER'
          )
        );
        i += 2;
      } else if (type === 'battlereport') {
        eventsToAdd.push('Battle report received.');
        needsPlayerReload = true;
        void globalEventDispatcher.dispatch(
          EventNormalizer.normalizeRaw(
            'battleReport',
            { summary: 'Battle report received.' },
            'SERVER'
          )
        );
        i += 1;
      } else if (type === 'planetownershipchanged') {
        eventsToAdd.push('Planet ownership has changed.');
        needsSectorReload = true;
        i += 1;
      } else if (type === 'turntick') {
        eventsToAdd.push('Turn tick completed.');
        needsPlayerReload = true;
        i += 1;
      } else if (type === 'exturn') {
        eventsToAdd.push('Exturn sweep completed.');
        needsPlayerReload = true;
        i += 1;
      } else if (type === 'mail' || type === 'newemail') {
        eventsToAdd.push('New mail received.');
        needsPlayerReload = true;
        void globalEventDispatcher.dispatch(
          EventNormalizer.normalizeRaw(
            'mailReceived',
            {
              message: {
                sender: 'Unknown',
                subject: 'Subspace Communication',
                preview: '',
                timestamp: Date.now(),
              },
            },
            'SERVER'
          )
        );
        i += 1;
      } else if (type === 'newhailmessage' || type === 'hail' || type === 'commreceived') {
        const messageText = strongUnescape(parts[i + 1] || '');
        const sender = strongUnescape(parts[i + 2] || 'Unknown');
        eventsToAdd.push(sender !== 'Unknown' ? `Communication received from ${sender}.` : 'Communication received.');
        void globalEventDispatcher.dispatch(
          EventNormalizer.normalizeRaw(
            'commReceived',
            { message: { sender, text: messageText, channel: 'hail' } },
            'SERVER'
          )
        );
        i += 3;
      } else if (type === 'news' || type === 'galaxynews' || type === 'newsreceived') {
        const headline = strongUnescape(parts[i + 1] || 'Galaxy news');
        eventsToAdd.push(headline);
        void globalEventDispatcher.dispatch(
          EventNormalizer.normalizeRaw(
            'newsReceived',
            { headline, body: headline },
            'SERVER'
          )
        );
        i += 2;
      } else if (type === 'corporationmessage' || type === 'corpmessage' || type === 'corpmail') {
        const messageText = strongUnescape(parts[i + 1] || '');
        eventsToAdd.push(messageText ? `Corporation message: ${messageText}` : 'Corporation message received.');
        void globalEventDispatcher.dispatch(
          EventNormalizer.normalizeRaw(
            'corporationMessage',
            { sender: 'Corporation', text: messageText },
            'SERVER'
          )
        );
        i += 2;
      } else if (type === 'shipdestroyed' || type === 'shipdestroy' || type === 'destroyed') {
        const destroyedShipName = strongUnescape(parts[i + 1] || 'Ship');
        eventsToAdd.push(`ALERT: ${destroyedShipName} was destroyed.`);
        needsSectorReload = true;
        void globalEventDispatcher.dispatch(
          EventNormalizer.normalizeRaw(
            'shipDestroyed',
            { shipName: destroyedShipName, sector: 0 },
            'SERVER'
          )
        );
        i += 2;
      } else {
        if (!type.startsWith('[') && !type.endsWith(']')) {
          eventsToAdd.push(`Event: ${type}`);
        }
        i++;
      }
    }
  }

  return { eventsToAdd, needsSectorReload, needsPlayerReload };
}

export const useMessageStore = create<MessageState>((set, get) => ({
  isPolling: false,
  pollIntervalId: null,
  events: [],
  processedMessageIds: new Set<string>(),

  addEvent(msg: string) {
    const time = new Date().toLocaleTimeString();
    set(state => ({
      events: [{ id: nextEventId++, time, message: msg }, ...state.events].slice(0, 50)
    }));
  },

  async pollMessages() {
    const { activeGalaxyId, sessionGuid } = useSessionStore.getState();
    const { player } = useGameStore.getState();

    if (!activeGalaxyId || !sessionGuid || !player?.playerID) return;

    try {
      const msgs = await sectorumApi.message.getPlayerMessages(activeGalaxyId, player.playerID, sessionGuid);
      const { eventsToAdd, needsSectorReload, needsPlayerReload } = parseIncomingMessages(
        msgs,
        get().processedMessageIds
      );

      for (const evt of eventsToAdd) {
        get().addEvent(evt);
      }

      if (needsPlayerReload) {
        await useGameStore.getState().reloadPlayer();
      }
      if (needsSectorReload) {
        await useGameStore.getState().reloadSector();
      }
    } catch (error) {
      if (error instanceof SectorumApiError && error.code === ProtocolCodes.SESSION_EXPIRED) {
        useSessionStore.getState().handleExpired();
      } else if (error instanceof SectorumApiError && error.code === ProtocolCodes.ADVANCED_INTERFACE_UNAUTHORIZED) {
        useSessionStore.getState().handleUnauthorized();
      }
    }
  },

  startPolling() {
    if (get().isPolling) return;

    const intervalId = window.setInterval(() => {
      void get().pollMessages();
    }, 4000);

    set({ isPolling: true, pollIntervalId: intervalId });
  },

  stopPolling() {
    const { pollIntervalId } = get();
    if (pollIntervalId !== null) {
      window.clearInterval(pollIntervalId);
    }
    set({ isPolling: false, pollIntervalId: null, events: [], processedMessageIds: new Set() });
  },

  reset() {
    get().stopPolling();
  }
}));
