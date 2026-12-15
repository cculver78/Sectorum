import type { MapNote, OuterRimMapData, PveKnownObjective, VisitedSectorData } from '../../models';
import type { StarmapLayout, StarmapNamedStar, StarmapSectorNode, StarmapWarpLink } from './starmapTypes';
import type { OuterRimGateway } from '../../models';

export const SECTOR_TILE_SIZE = 112;
export const SECTOR_GRID_STEP = 144;
const SECTOR_COLLISION_GAP = SECTOR_TILE_SIZE + 18;

// Deterministic pseudo-random jitter based on sector number
// Generates a float between -1 and 1
function hashJitter(seed: number): number {
  const x = Math.sin(seed * 9999.9999) * 10000;
  return (x - Math.floor(x)) * 2 - 1;
}

function nodesOverlap(left: StarmapSectorNode, right: StarmapSectorNode): boolean {
  return Math.abs(left.x - right.x) < SECTOR_COLLISION_GAP
    && Math.abs(left.y - right.y) < SECTOR_COLLISION_GAP;
}

function fanOutOverlappingNodes(nodes: StarmapSectorNode[]): void {
  // Keep visited coordinate positions as anchors. Frontier nodes and any
  // malformed duplicate coordinates are moved only when their cards overlap.
  const orderedNodes = [...nodes].sort((left, right) => {
    if (left.visited !== right.visited) return left.visited ? -1 : 1;
    return left.sectorNumber - right.sectorNumber;
  });
  const placedNodes: StarmapSectorNode[] = [];

  for (const node of orderedNodes) {
    const originalX = node.x;
    const originalY = node.y;
    let candidateX = originalX;
    let candidateY = originalY;

    for (let attempt = 0; attempt < 48; attempt += 1) {
      const candidate = { ...node, x: candidateX, y: candidateY };
      if (!placedNodes.some((placed) => nodesOverlap(candidate, placed))) break;

      const ring = Math.floor((attempt + 1) / 8);
      const radius = SECTOR_GRID_STEP * (0.82 + ring * 0.55);
      const baseAngle = (hashJitter(node.sectorNumber) + 1) * Math.PI;
      const angle = baseAngle + ((attempt + 1) % 8) * (Math.PI / 4);
      candidateX = originalX + Math.cos(angle) * radius;
      candidateY = originalY + Math.sin(angle) * radius;
    }

    node.x = candidateX;
    node.y = candidateY;
    placedNodes.push(node);
  }
}

export function parsePlanetClasses(planets: string): string[] {
  if (!planets) return [];

  const classes: string[] = [];
  for (let index = 0; index < planets.length; index += 2) {
    const planetClass = planets[index]?.trim().toUpperCase();
    if (planetClass) classes.push(planetClass);
  }
  return classes;
}

export function buildStarmapLayout(
  visitedSectors: VisitedSectorData[],
  currentSector: number,
  selectedSector: number | null,
  mapNotes: Record<number, MapNote>,
  knownObjectives: PveKnownObjective[],
  namedStars: StarmapNamedStar[],
  routePath: number[],
  gateways: OuterRimGateway[] = []
): StarmapLayout {
  const nodes: StarmapSectorNode[] = [];
  const links: StarmapWarpLink[] = [];
  const linksSet = new Set<string>();

  let minX = Infinity;
  let maxX = -Infinity;
  let minY = Infinity;
  let maxY = -Infinity;

  // Track discovered sector nodes to avoid rendering frontier sectors multiple times.
  const discoveredNodes = new Set<number>();

  const positionedSectors = visitedSectors.filter(
    (vsd) => Number.isFinite(vsd.sectorCoord.x) && Number.isFinite(vsd.sectorCoord.y)
      && vsd.sectorCoord.x >= 0 && vsd.sectorCoord.y >= 0,
  );
  const coordinateMinX = positionedSectors.length > 0
    ? Math.min(...positionedSectors.map((vsd) => vsd.sectorCoord.x))
    : 0;
  const coordinateMaxX = positionedSectors.length > 0
    ? Math.max(...positionedSectors.map((vsd) => vsd.sectorCoord.x))
    : 0;
  const coordinateMinY = positionedSectors.length > 0
    ? Math.min(...positionedSectors.map((vsd) => vsd.sectorCoord.y))
    : 0;
  const coordinateMaxY = positionedSectors.length > 0
    ? Math.max(...positionedSectors.map((vsd) => vsd.sectorCoord.y))
    : 0;
  const coordinateCenterX = (coordinateMinX + coordinateMaxX) / 2;
  const coordinateCenterY = (coordinateMinY + coordinateMaxY) / 2;

  // Pass 1: Add all fully visited sectors
  for (const [index, vsd] of visitedSectors.entries()) {
    discoveredNodes.add(vsd.sectorNumber);

    const hasCoordinate = Number.isFinite(vsd.sectorCoord.x) && Number.isFinite(vsd.sectorCoord.y)
      && vsd.sectorCoord.x >= 0 && vsd.sectorCoord.y >= 0;
    const fallbackColumn = index % 8;
    const fallbackRow = Math.floor(index / 8);
    const x = hasCoordinate
      ? (vsd.sectorCoord.x - coordinateCenterX) * SECTOR_GRID_STEP
      : (fallbackColumn - 3.5) * SECTOR_GRID_STEP;
    const y = hasCoordinate
      ? (vsd.sectorCoord.y - coordinateCenterY) * SECTOR_GRID_STEP
      : (fallbackRow - 3.5) * SECTOR_GRID_STEP;

    const planetClasses = parsePlanetClasses(vsd.planets);

    minX = Math.min(minX, x);
    maxX = Math.max(maxX, x);
    minY = Math.min(minY, y);
    maxY = Math.max(maxY, y);

    const note = mapNotes[vsd.sectorNumber];
    const objective = knownObjectives.find(
      (o) => o.sectorNumber === vsd.sectorNumber && o.state === 'active'
    );

    nodes.push({
      sectorNumber: vsd.sectorNumber,
      x,
      y,
      visited: true,
      isCurrent: vsd.sectorNumber === currentSector,
      isSelected: vsd.sectorNumber === selectedSector,
      portType: vsd.portType,
      portClassification: vsd.portClassification || undefined,
      planetClasses,
      warpTargets: [...vsd.warps],
      hasPlanets: planetClasses.length > 0,
      hasUnknownAssets: vsd.dangerInSector,
      hasGateway: gateways.some(g => g.CoreSectorNumber === vsd.sectorNumber),
      territoryID: vsd.territoryID,
      safeZone: vsd.territoryID === 1 || vsd.territoryID === 2, // 1 = Empire, 2 = Federation
      hasNote: !!note,
      noteType: note
        ? note.goodSector
          ? 'good'
          : note.warningSector
          ? 'warning'
          : note.badSector
          ? 'bad'
          : undefined
        : undefined,
      activeObjective: objective ? objective.objectiveType : undefined,
      escalationLevel: objective ? objective.escalationLevel : undefined,
    });

    // Add warps out of this sector
    for (const toSector of vsd.warps) {
      const isWormhole = vsd.wormhole === toSector;
      // We can't know if it's one way until we look at the other sector,
      // but for now we assume 2-way if we don't have the other side's data.
      // A more robust check could verify if the reverse link exists once all are loaded.
      const linkId = vsd.sectorNumber < toSector 
        ? `${vsd.sectorNumber}-${toSector}` 
        : `${toSector}-${vsd.sectorNumber}`;
        
      if (!linksSet.has(linkId)) {
        linksSet.add(linkId);
        links.push({
          fromSector: vsd.sectorNumber,
          toSector,
          isWormhole,
          isOneWay: false, // Default to false, refine later if needed
        });
      }
    }
  }

  // Pass 2: Add frontier sectors (unvisited outbound destinations). The server
  // does not include coordinates for these sectors, so keep the fallback
  // deterministic and attached to the known sector that exposes the warp.
  // These are sectors referenced by warps, but missing from visitedSectors
  for (const link of links) {
    if (!discoveredNodes.has(link.toSector)) {
      // It's a frontier sector! We don't know its exact grid coord, so we just
      // project it a fixed distance away from the 'fromSector'.
      const fromNode = nodes.find((n) => n.sectorNumber === link.fromSector);
      if (fromNode) {
        // Project randomly around the parent to spread out frontier nodes
        const angle = hashJitter(link.toSector) * Math.PI; // -PI to PI
        const distance = SECTOR_GRID_STEP;
        const x = fromNode.x + Math.cos(angle) * distance;
        const y = fromNode.y + Math.sin(angle) * distance;

        nodes.push({
          sectorNumber: link.toSector,
          x,
          y,
          visited: false,
          isCurrent: link.toSector === currentSector,
          isSelected: link.toSector === selectedSector,
          planetClasses: [],
          warpTargets: [],
          hasPlanets: false,
          hasUnknownAssets: false,
          hasGateway: gateways.some(g => g.CoreSectorNumber === link.toSector),
          hasNote: false,
        });
        discoveredNodes.add(link.toSector);
      }
    }
  }

  // Determine one-way links by checking reverse connectivity of fully visited pairs
  for (const link of links) {
    if (discoveredNodes.has(link.fromSector) && discoveredNodes.has(link.toSector)) {
      const toVsd = visitedSectors.find(v => v.sectorNumber === link.toSector);
      if (toVsd) {
        if (!toVsd.warps.includes(link.fromSector)) {
          link.isOneWay = true;
        }
      }
    }
  }

  fanOutOverlappingNodes(nodes);
  minX = Math.min(...nodes.map((node) => node.x), 0);
  maxX = Math.max(...nodes.map((node) => node.x), 0);
  minY = Math.min(...nodes.map((node) => node.y), 0);
  maxY = Math.max(...nodes.map((node) => node.y), 0);

  return {
    nodes,
    links,
    coordinateCenter: { x: coordinateCenterX, y: coordinateCenterY },
    namedStars: namedStars.map((star) => ({
      ...star,
      x: (star.col + star.subColOffset - coordinateCenterX) * SECTOR_GRID_STEP,
      y: (star.row + star.subRowOffset - coordinateCenterY) * SECTOR_GRID_STEP,
    })),
    routePath,
    bounds: {
      minX: (Number.isFinite(minX) ? minX : 0) - SECTOR_TILE_SIZE * 2,
      maxX: (Number.isFinite(maxX) ? maxX : 0) + SECTOR_TILE_SIZE * 2,
      minY: (Number.isFinite(minY) ? minY : 0) - SECTOR_TILE_SIZE * 2,
      maxY: (Number.isFinite(maxY) ? maxY : 0) + SECTOR_TILE_SIZE * 2,
    },
  };
}


export function buildOuterRimLayout(
  outerRimMap: OuterRimMapData,
  currentSector: number,
  selectedSector: number | null
): StarmapLayout {
  const nodes: StarmapSectorNode[] = [];
  const links: StarmapWarpLink[] = [];
  const minCol = Math.min(...outerRimMap.sectors.map((sector) => sector.Col), 0);
  const maxCol = Math.max(...outerRimMap.sectors.map((sector) => sector.Col), 0);
  const minRow = Math.min(...outerRimMap.sectors.map((sector) => sector.Row), 0);
  const maxRow = Math.max(...outerRimMap.sectors.map((sector) => sector.Row), 0);
  const centerCol = (minCol + maxCol) / 2;
  const centerRow = (minRow + maxRow) / 2;

  for (const s of outerRimMap.sectors) {
    nodes.push({
      sectorNumber: s.LocalSectorNumber,
      x: (s.Col - centerCol) * SECTOR_GRID_STEP,
      y: (s.Row - centerRow) * SECTOR_GRID_STEP,
      visited: s.SurveyTier > 0,
      isCurrent: s.LocalSectorNumber === currentSector,
      isSelected: s.LocalSectorNumber === selectedSector,
      planetClasses: [],
      warpTargets: [],
      hasPlanets: false,
      hasUnknownAssets: s.NavHaz > 0,
      hasNote: false,
      territoryID: 0,
      safeZone: false,
    });
  }

  for (const w of outerRimMap.warps) {
    links.push({
      fromSector: w.FromSector,
      toSector: w.ToSector,
      isWormhole: false,
      isOneWay: w.IsOneWay,
    });
  }

  fanOutOverlappingNodes(nodes);
  const minX = Math.min(...nodes.map((node) => node.x), 0) - SECTOR_TILE_SIZE * 2;
  const maxX = Math.max(...nodes.map((node) => node.x), 0) + SECTOR_TILE_SIZE * 2;
  const minY = Math.min(...nodes.map((node) => node.y), 0) - SECTOR_TILE_SIZE * 2;
  const maxY = Math.max(...nodes.map((node) => node.y), 0) + SECTOR_TILE_SIZE * 2;

  return { nodes, links, coordinateCenter: { x: centerCol, y: centerRow }, bounds: { minX, maxX, minY, maxY } };
}
