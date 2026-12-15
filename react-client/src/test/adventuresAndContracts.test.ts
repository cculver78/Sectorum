import { describe, expect, it } from 'vitest';
import { parseAdventureRewardText } from '../state/adventureStore';
import { useMapStore } from '../state/mapStore';
import { VisitedSectorData } from '../models';

describe('Adventures and Contract Utilities', () => {
  describe('parseAdventureRewardText', () => {
    it('formats warp reward text', () => {
      const text = parseAdventureRewardText('blackhole', 'warptoanewlocation', '');
      expect(text).toBe('Your ship has been warped to a random sector!');
    });

    it('formats credits reward text', () => {
      const text = parseAdventureRewardText('derelictship', 'credits', '150000');
      expect(text).toContain('Derelict Ship');
      expect(text).toContain('$150,000 credits');
    });

    it('formats stolen reward text', () => {
      const text = parseAdventureRewardText('navhaz', 'stolen', 'fuel___TW___50');
      expect(text).toContain('ransacked by pirates');
      expect(text).toContain('50 fuel');
    });

    it('formats crew reward text', () => {
      const text = parseAdventureRewardText(
        'stasispod',
        'crew',
        'crewTacticalOfficer___TW___0___TW___Zarek|A seasoned warrior.|vulcan',
      );
      expect(text).toContain('Zarek');
      expect(text).toContain('Tactical Officer');
      expect(text).toContain('Vulcan');
    });

    it('formats artifact reward text', () => {
      const text = parseAdventureRewardText(
        'alienartifact',
        'artifact',
        'itemArtifact___TW___0___TW___Chrono Matrix|Ancient temporal device.|Temporal Surge|Rewinds_ship_damage',
      );
      expect(text).toContain('Chrono Matrix');
      expect(text).toContain('Ancient temporal device.');
      expect(text).toContain('Rewinds ship damage');
    });

    it('formats trade good and circuit reward text', () => {
      const text = parseAdventureRewardText('abandonedport', 'tradegood', 'itemSubspaceTransceiver');
      expect(text).toContain('Subspace Transceiver');
    });
  });

  describe('findNextUnexplored BFS algorithm', () => {
    function makeVisited(sectorNumber: number, warps: number[]) {
      const v = new VisitedSectorData();
      v.sectorNumber = sectorNumber;
      v.warps = warps;
      return v;
    }

    it('returns direct neighbor if unexplored warp is directly adjacent', () => {
      useMapStore.setState({
        visitedSectors: [
          makeVisited(1, [2, 3]),
          makeVisited(2, [1]),
        ],
      });

      // Sector 3 is unvisited and directly connected to 1
      const next = useMapStore.getState().findNextUnexplored(1);
      expect(next).toBe(3);
    });

    it('returns first hop toward frontier if unexplored sector is multiple hops away', () => {
      useMapStore.setState({
        visitedSectors: [
          makeVisited(1, [2]),
          makeVisited(2, [1, 3]),
          makeVisited(3, [2, 4]),
          // Sector 4 is unvisited (not in visitedSectors)
        ],
      });

      // From Sector 1, frontier is Sector 3 (warp to 4). First step from Sector 1 is Sector 2.
      const next = useMapStore.getState().findNextUnexplored(1);
      expect(next).toBe(2);
    });

    it('returns null if all reachable sectors are explored', () => {
      useMapStore.setState({
        visitedSectors: [
          makeVisited(1, [2]),
          makeVisited(2, [1]),
        ],
      });

      const next = useMapStore.getState().findNextUnexplored(1);
      expect(next).toBeNull();
    });

    it('returns null if visitedSectors is empty', () => {
      useMapStore.setState({ visitedSectors: [] });
      const next = useMapStore.getState().findNextUnexplored(1);
      expect(next).toBeNull();
    });
  });
});
