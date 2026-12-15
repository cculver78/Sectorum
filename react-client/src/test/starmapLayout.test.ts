import { describe, expect, it } from 'vitest';
import { VisitedSectorData } from '../models';
import { buildStarmapLayout, parsePlanetClasses, SECTOR_GRID_STEP, SECTOR_TILE_SIZE } from '../features/map/starmapLayout';

function sector(overrides: Partial<VisitedSectorData>) {
  return Object.assign(new VisitedSectorData(), overrides);
}

describe('starmap coordinate layout', () => {
  it('parses encoded planet classes into renderable classes', () => {
    expect(parsePlanetClasses('C1H2K3')).toEqual(['C', 'H', 'K']);
    expect(parsePlanetClasses('')).toEqual([]);
  });

  it('places visited sectors on a stable coordinate grid without jitter', () => {
    const sectors = [
      sector({ sectorNumber: 101, sectorCoord: { x: 500, y: 500 }, warps: [102] }),
      sector({ sectorNumber: 102, sectorCoord: { x: 501, y: 500 }, warps: [101] }),
    ];

    const first = buildStarmapLayout(sectors, 101, null, {}, [], [], []);
    const second = buildStarmapLayout(sectors, 101, null, {}, [], [], []);
    const firstCurrent = first.nodes.find((node) => node.sectorNumber === 101)!;
    const firstNeighbor = first.nodes.find((node) => node.sectorNumber === 102)!;
    const secondCurrent = second.nodes.find((node) => node.sectorNumber === 101)!;

    expect(firstCurrent.x).toBe(secondCurrent.x);
    expect(firstCurrent.y).toBe(secondCurrent.y);
    expect(firstNeighbor.x - firstCurrent.x).toBe(SECTOR_GRID_STEP);
    expect(firstNeighbor.y).toBe(firstCurrent.y);
  });

  it('keeps visited metadata and creates deterministic frontier nodes', () => {
    const visited = sector({
      sectorNumber: 201,
      sectorCoord: { x: 900, y: 900 },
      portType: 1,
      portClassification: 'SBB',
      planets: 'C1H2',
      territoryID: 1,
      dangerInSector: true,
      warps: [202],
    });

    const layout = buildStarmapLayout([visited], 201, 202, {}, [], [], [201, 202]);
    const visitedNode = layout.nodes.find((node) => node.sectorNumber === 201)!;
    const frontierNode = layout.nodes.find((node) => node.sectorNumber === 202)!;

    expect(visitedNode.portClassification).toBe('SBB');
    expect(visitedNode.planetClasses).toEqual(['C', 'H']);
    expect(visitedNode.warpTargets).toEqual([202]);
    expect(visitedNode.hasUnknownAssets).toBe(true);
    expect(visitedNode.safeZone).toBe(true);
    expect(frontierNode.visited).toBe(false);
    expect(frontierNode.isSelected).toBe(true);
    expect(frontierNode.planetClasses).toEqual([]);
  });

  it('fans overlapping frontier cards apart deterministically', () => {
    const source = sector({
      sectorNumber: 301,
      sectorCoord: { x: 1000, y: 1000 },
      warps: [302, 303, 304, 305, 306, 307, 308, 309],
    });

    const first = buildStarmapLayout([source], 301, null, {}, [], [], []);
    const second = buildStarmapLayout([source], 301, null, {}, [], [], []);
    const firstNodes = first.nodes;

    for (let leftIndex = 0; leftIndex < firstNodes.length; leftIndex += 1) {
      for (let rightIndex = leftIndex + 1; rightIndex < firstNodes.length; rightIndex += 1) {
        const left = firstNodes[leftIndex];
        const right = firstNodes[rightIndex];
        expect(
          Math.abs(left.x - right.x) >= SECTOR_TILE_SIZE + 18
            || Math.abs(left.y - right.y) >= SECTOR_TILE_SIZE + 18,
        ).toBe(true);
      }
    }

    expect(first.nodes.map((node) => [node.x, node.y])).toEqual(second.nodes.map((node) => [node.x, node.y]));
  });
});
