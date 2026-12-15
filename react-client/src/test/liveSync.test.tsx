import { describe, it, expect, vi, beforeEach, afterEach } from 'vitest';
import { useMessageStore } from '../state/messageStore';
import { useSectorStore, usePlayerStore } from '../state/stores';
import { useNoticeStore } from '../state/noticeStore';
import { ServerMessage } from '../models';
import { useCombatStore } from '../stores/useCombatStore';
import { useMovementStore } from '../state/movementStore';
import { useCommunicationsStore } from '../state/useCommunicationsStore';

describe('Live Sync & NPC Movement', () => {
  beforeEach(() => {
    vi.useFakeTimers();
    usePlayerStore.setState({
      player: {
        playerID: 1,
        galaxyID: 1,
        locationType: 1, currentSectorNumber: 100,
        currentShipID: 10,
        ships: {
          '10': { shipID: 10, locationType: 1, currentSectorNumber: 100, inventory: [] }
        }
      } as any
    });
    
    useSectorStore.setState({
      sector: {
        sectorNumber: 100,
        ships: []
      } as any,
      load: vi.fn().mockResolvedValue(true)
    });
    
    useNoticeStore.setState({ notices: [] });
    useCommunicationsStore.getState().reset();
    useMovementStore.setState({ moving: false, activeTargetSector: null });
    useCombatStore.getState().reset();
  });

  afterEach(() => {
    vi.clearAllTimers();
    vi.useRealTimers();
    vi.restoreAllMocks();
  });

  describe('messageStore sector reloading', () => {
    it('announces repo-style mail notifications addressed from the recipient', async () => {
      await useMessageStore.getState().processMessage({
        key: 'newemail',
        messageID: 'repo-email-1',
        fromPlayerID: 1,
        toPlayerID: 1,
      } as any);

      expect(useCommunicationsStore.getState().unreadCount).toBe(1);
      expect(useNoticeStore.getState().notices).toContainEqual(expect.objectContaining({
        type: 'success',
        title: 'NEW SUBSPACE MAIL',
      }));
    });

    it('moveship into current sector triggers sector reload', async () => {
      const loadSpy = vi.spyOn(useSectorStore.getState(), 'load');
      const msg: ServerMessage = { key: 'moveship', fromSectorNumber: 50, toSectorNumber: 100 } as any;
      await useMessageStore.getState().processMessage(msg);
      expect(loadSpy).toHaveBeenCalledWith(1, 100);
    });

    it('announces a ship arriving in the current sector', async () => {
      await useMessageStore.getState().processMessage({
        key: 'moveship',
        fromSectorNumber: 50,
        toSectorNumber: 100,
        shipName: 'The Wayfarer',
      } as any);

      expect(useNoticeStore.getState().notices).toContainEqual(expect.objectContaining({
        type: 'info',
        title: 'SHIP ARRIVAL',
        message: 'SHIP (THE WAYFARER) JUST WARPED IN TO THE SECTOR!',
      }));
    });

    it('moveship out of current sector triggers sector reload', async () => {
      const loadSpy = vi.spyOn(useSectorStore.getState(), 'load');
      const msg: ServerMessage = { key: 'moveship', fromSectorNumber: 100, toSectorNumber: 50 } as any;
      await useMessageStore.getState().processMessage(msg);
      expect(loadSpy).toHaveBeenCalledWith(1, 100);
    });

    it('announces a ship departing the current sector', async () => {
      await useMessageStore.getState().processMessage({
        key: 'moveship',
        fromSectorNumber: 100,
        toSectorNumber: 50,
        shipName: 'The Wayfarer',
      } as any);

      expect(useNoticeStore.getState().notices).toContainEqual(expect.objectContaining({
        type: 'info',
        title: 'SHIP DEPARTURE',
        message: 'SHIP (THE WAYFARER) JUST WARPED AWAY!',
      }));
    });

    it('unrelated moveship does not reload current sector', async () => {
      const loadSpy = vi.spyOn(useSectorStore.getState(), 'load');
      const msg: ServerMessage = { key: 'moveship', fromSectorNumber: 50, toSectorNumber: 51 } as any;
      await useMessageStore.getState().processMessage(msg);
      expect(loadSpy).not.toHaveBeenCalled();
    });

    it('addship affecting current sector triggers reload', async () => {
      const loadSpy = vi.spyOn(useSectorStore.getState(), 'load');
      const msg: ServerMessage = { key: 'addship', sectorNumber: 100 } as any;
      await useMessageStore.getState().processMessage(msg);
      expect(loadSpy).toHaveBeenCalledWith(1, 100);
    });

    it('removeship affecting current sector triggers reload', async () => {
      const loadSpy = vi.spyOn(useSectorStore.getState(), 'load');
      const msg: ServerMessage = { key: 'removeship', sectorNumber: 100 } as any;
      await useMessageStore.getState().processMessage(msg);
      expect(loadSpy).toHaveBeenCalledWith(1, 100);
    });

    it('announces planet ownership changes and refreshes the sector', async () => {
      const loadSpy = vi.spyOn(useSectorStore.getState(), 'load');
      await useMessageStore.getState().processMessage({
        key: 'planetownershipchanged',
        sectorNumber: 100,
        planetID: 7,
        data: '42|RIVAL COMMANDER|0|',
      } as any);

      expect(useNoticeStore.getState().notices).toContainEqual(expect.objectContaining({
        type: 'warning',
        title: 'PLANET CAPTURED',
        message: 'PLANET #7 IS NOW CONTROLLED BY RIVAL COMMANDER.',
      }));
      expect(loadSpy).toHaveBeenCalledWith(1, 100);
    });

    it('announces red-matter planet destruction and refreshes the sector', async () => {
      const loadSpy = vi.spyOn(useSectorStore.getState(), 'load');
      await useMessageStore.getState().processMessage({
        key: 'planetexplodes',
        sectorNumber: 100,
        planetID: 7,
        text: 'A RED MATTER DEVICE HAS EXPLODED! PLANET SEVEN IS DESTROYED!',
      } as any);

      expect(useNoticeStore.getState().notices).toContainEqual(expect.objectContaining({
        type: 'danger',
        title: 'PLANET DESTROYED',
        message: 'A RED MATTER DEVICE HAS EXPLODED! PLANET SEVEN IS DESTROYED!',
      }));
      expect(loadSpy).toHaveBeenCalledWith(1, 100);
    });

    it('hostilewarning message triggers danger countdown notice', async () => {
      const msg: ServerMessage = { key: 'hostilewarning', shipName: 'Alien Marauder', data: '99|5|100' } as any;
      await useMessageStore.getState().processMessage(msg);
      const notices = useNoticeStore.getState().notices;
      expect(notices).toContainEqual(expect.objectContaining({
        type: 'danger',
        title: 'HOSTILE ENCOUNTER DETECTED',
        message: expect.stringContaining('ALIEN MARAUDER IS LOCKING WEAPONS'),
      }));
    });

    it('ignores a hostilewarning for a sector left during Express autopilot', async () => {
      usePlayerStore.setState({
        player: {
          playerID: 1,
          galaxyID: 1,
          locationType: 1, currentSectorNumber: 189,
          currentShipID: 10,
          ships: {
            '10': { shipID: 10, locationType: 1, currentSectorNumber: 189, inventory: [] }
          }
        } as any
      });

      const msg: ServerMessage = { key: 'hostilewarning', shipName: 'Void Wanderer', data: '99|5|100' } as any;
      await useMessageStore.getState().processMessage(msg);

      expect(useNoticeStore.getState().notices).toHaveLength(0);
    });

    it('keeps a hostilewarning for the active autopilot destination during movement', async () => {
      useMovementStore.setState({ moving: true, activeTargetSector: 189 });

      const msg: ServerMessage = { key: 'hostilewarning', shipName: 'Void Wanderer', data: '99|5|189' } as any;
      await useMessageStore.getState().processMessage(msg);

      expect(useNoticeStore.getState().notices).toContainEqual(expect.objectContaining({
        type: 'danger',
        title: 'HOSTILE ENCOUNTER DETECTED',
      }));
    });

    it('hostileattack opens a persistent defender-side battle report', async () => {
      const combatText = 'THE METEOR MARAUDER ATTACKS SPACEBALL 2!\nTHE METEOR MARAUDER IS DESTROYED!\nPIRATE ESCAPES IN AN ESCAPE POD!';
      const telemetry = JSON.stringify({
        sectorNumber: 100,
        shipID: 99,
        attackerResult: 'PODDED',
        defenderResult: 'SAFE',
      });
      const msg: ServerMessage = {
        key: 'hostileattack',
        shipName: 'The Meteor Marauder',
        data: `${combatText}___TW___${telemetry}`,
      } as any;

      await useMessageStore.getState().processMessage(msg);

      const combat = useCombatStore.getState();
      expect(combat.showBattleReport).toBe(true);
      expect(combat.targetShipId).toBeUndefined();
      expect(combat.lastReport?.outcome).toBe('victory');
      expect(combat.lastReport?.headline).toBe('VICTORY: The Meteor Marauder DEFEATED');
      expect(combat.lastReport?.parsedData?.attacker?.status).toBe('PODDED');
      expect(combat.lastReport?.parsedData?.defender?.status).toBe('SAFE');
    });

    it('keeps unreadable combat telemetry in a persistent fallback report', () => {
      const errorSpy = vi.spyOn(console, 'error').mockImplementation(() => undefined);
      useCombatStore.getState().processAutomaticEncounter(
        'UNRECOGNIZED COMBAT RESULT___TW___not-json',
        false,
        'UNKNOWN ATTACKER',
        'YOU',
      );

      const combat = useCombatStore.getState();
      expect(combat.showBattleReport).toBe(true);
      expect(combat.lastReport?.headline).toBe('COMBAT REPORT RECEIVED');
      expect(combat.lastReport?.parsedData?.encounterType).toBe('unknown');
      expect(combat.lastReport?.raw).toContain('UNRECOGNIZED COMBAT RESULT');
      expect(errorSpy).toHaveBeenCalled();
    });
  });

});
