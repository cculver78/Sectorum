import { describe, it, expect, beforeEach, vi } from 'vitest';
import { useMessageStore, parseIncomingMessages } from './useMessageStore';
import { sectorumApi } from '../api/client';

vi.mock('../api/client', () => ({
  SectorumApiError: class SectorumApiError extends Error {
    code?: string;
    constructor(message: string, code?: string) {
      super(message);
      this.code = code;
    }
  },
  sectorumApi: {
    message: {
      getPlayerMessages: vi.fn(),
    },
  },
}));

const mockReloadPlayer = vi.fn();
const mockReloadSector = vi.fn();

vi.mock('./useGameStore', () => ({
  useGameStore: {
    getState: vi.fn(() => ({
      player: { playerID: 10, currentShipID: 100 },
      reloadPlayer: mockReloadPlayer,
      reloadSector: mockReloadSector,
    })),
  },
}));

vi.mock('./useSessionStore', () => ({
  useSessionStore: {
    getState: vi.fn(() => ({
      activeGalaxyId: 42,
      sessionGuid: 'fake-guid',
    })),
  },
}));

describe('useMessageStore & parseIncomingMessages', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    useMessageStore.getState().reset();
  });

  describe('parseIncomingMessages', () => {
    it('returns empty events on empty or [] string', () => {
      const processed = new Set<string>();
      expect(parseIncomingMessages('', processed).eventsToAdd).toHaveLength(0);
      expect(parseIncomingMessages('   ', processed).eventsToAdd).toHaveLength(0);
      expect(parseIncomingMessages('[]', processed).eventsToAdd).toHaveLength(0);
      expect(parseIncomingMessages('NOENTRIES', processed).eventsToAdd).toHaveLength(0);
    });

    it('parses JSON messages array correctly', () => {
      const processed = new Set<string>();
      const jsonStr = JSON.stringify([
        {
          messageID: 'msg-1',
          key: 'moveship',
          playerName: 'PilotX',
          shipName: 'Cruiser',
          toSectorNumber: 50,
        },
        {
          messageID: 'msg-2',
          key: 'hostilewarning',
          text: 'Hostile scout spotted in sector 50',
        },
        {
          messageID: 'msg-3',
          key: 'turntick',
        },
      ]);

      const res = parseIncomingMessages(jsonStr, processed);
      expect(res.eventsToAdd).toHaveLength(3);
      expect(res.eventsToAdd[0]).toContain('Ship movement: PilotX (Cruiser) to Sector 50');
      expect(res.eventsToAdd[1]).toContain('WARNING: Hostile scout spotted in sector 50');
      expect(res.eventsToAdd[2]).toBe('Turn tick completed.');
      expect(res.needsSectorReload).toBe(true);
      expect(res.needsPlayerReload).toBe(true);
      expect(processed.has('msg-1')).toBe(true);
      expect(processed.has('msg-2')).toBe(true);
    });

    it('deduplicates already processed message IDs', () => {
      const processed = new Set<string>(['msg-1']);
      const jsonStr = JSON.stringify([
        {
          messageID: 'msg-1',
          key: 'alert',
          text: 'Duplicate alert',
        },
        {
          messageID: 'msg-2',
          key: 'alert',
          text: 'New alert',
        },
      ]);

      const res = parseIncomingMessages(jsonStr, processed);
      expect(res.eventsToAdd).toEqual(['New alert']);
      expect(processed.has('msg-2')).toBe(true);
    });

    it('decodes strong-escaped event text and completed tick keys', () => {
      const processed = new Set<string>();
      const jsonStr = JSON.stringify([
        {
          messageID: 'msg-escaped-text',
          key: 'notification',
          text: 'Turn tickS__58__E S__43__E41 turnsS__46__E',
        },
        {
          messageID: 'msg-completed-tick',
          key: 'turntickcompleted',
          text: 'Turn tickS__58__E S__43__E41 turnsS__46__E',
        },
      ]);

      const res = parseIncomingMessages(jsonStr, processed);
      expect(res.eventsToAdd).toEqual([
        'Turn tick: +41 turns.',
        'Turn tick: +41 turns.',
      ]);
      expect(res.needsPlayerReload).toBe(true);
    });
  });

  describe('pollMessages', () => {
    it('does not add events when server returns []', async () => {
      vi.mocked(sectorumApi.message.getPlayerMessages).mockResolvedValue('[]');

      await useMessageStore.getState().pollMessages();

      expect(useMessageStore.getState().events).toHaveLength(0);
      expect(mockReloadPlayer).not.toHaveBeenCalled();
      expect(mockReloadSector).not.toHaveBeenCalled();
    });

    it('adds events and reloads state when server returns new messages', async () => {
      const payload = JSON.stringify([
        {
          messageID: 'm-100',
          key: 'moveship',
          playerName: 'Dark Helmet',
          shipName: 'Spaceball One',
          toSectorNumber: 708,
        },
      ]);
      vi.mocked(sectorumApi.message.getPlayerMessages).mockResolvedValue(payload);

      await useMessageStore.getState().pollMessages();

      const events = useMessageStore.getState().events;
      expect(events).toHaveLength(1);
      expect(events[0].message).toContain('Dark Helmet');
      expect(mockReloadSector).toHaveBeenCalled();
    });
  });
});
