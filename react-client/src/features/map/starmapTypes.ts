export interface StarmapSectorNode {
  sectorNumber: number;
  x: number;
  y: number;

  // Visibility & Interaction
  visited: boolean;
  isCurrent: boolean;
  isSelected: boolean;
  
  // Landmarks & Metadata
  portType?: number; // Matches legacy backend definitions
  portClassification?: string;
  planetClasses: string[];
  warpTargets: number[];
  hasPlanets: boolean;
  hasUnknownAssets: boolean;
  hasGateway?: boolean;

  // Territories & Regions
  territoryID?: number;
  safeZone?: boolean;

  // Player Data
  hasNote: boolean;
  noteType?: 'good' | 'bad' | 'warning';
  noteText?: string;

  // Objectives & Escalation
  activeObjective?: string;
  escalationLevel?: number;
}

export interface StarmapWarpLink {
  fromSector: number;
  toSector: number;
  isWormhole: boolean;
  isOneWay: boolean;
}

export interface StarmapNamedStar {
  id: number;
  decorativeStarId: number;
  col: number;
  row: number;
  subColOffset: number;
  subRowOffset: number;
  x: number;
  y: number;
  name: string;
  originalName: string;
  magnitude: number;
  spectralClass: string;
  isNamed: boolean;
}

export interface NamedStarMapFocus {
  galaxyId: number;
  col: number;
  row: number;
  subColOffset: number;
  subRowOffset: number;
}

export interface StarmapLayout {
  nodes: StarmapSectorNode[];
  links: StarmapWarpLink[];
  namedStars?: StarmapNamedStar[];
  coordinateCenter: { x: number; y: number };
  routePath?: number[]; // Array of sector IDs representing the shortest path
  bounds: {
    minX: number;
    maxX: number;
    minY: number;
    maxY: number;
  };
}
