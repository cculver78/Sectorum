export * from './message';
export * from './quest';
export * from './communications';
export * from './billing';
export { strongUnescape } from '../utils/unescape';

import { strongUnescape } from '../utils/unescape';

export interface Corporation {
  corporationID: number;
  corporationName: string;
  galaxyID: number;
  owningPlayerID: number;
  owningPlayerName: string;
  hasCustomLogo: boolean;
  customLogoRevision: number;
  invites?: string;
}

export interface ShipOwnershipApproval {
  approvalID: number;
  galaxyID: number;
  shipID: number;
  shipName: string;
  corporationID: number;
  corporationName: string;
  requestingPlayerID: number;
  requestingPlayerName: string;
  requestedClaimAsCorporate: boolean;
  requestedCorporationID: number;
  requestedCorporationName: string;
  status: string;
  requestedAt: string;
  expiresAt: string;
  decidedAt?: string | null;
  decidedByPlayerID: number;
  decidedByPlayerName: string;
  canDecide: boolean;
}

export interface CorporationListingMember {
  playerID: number;
  playerName: string;
  role: string;
}

export interface CorporationDirectoryEntry {
  corporationID: number;
  corporationName: string;
  ceoPlayerID: number;
  ceoName: string;
  hasCustomLogo: boolean;
  customLogoRevision: number;
  members: CorporationListingMember[];
}

export interface AccountLogoStatus {
  moderationStatus: 'Pending' | 'Approved' | 'Rejected' | 'Canceled' | 'Disabled' | 'Superseded' | '';
  fileStatus: 'Stored' | 'PendingDeletion' | 'Deleting' | 'Deleted' | 'DeleteFailed' | '';
  revision: number;
  uploadDate: string;
  moderationNote?: string;
  isSubscriptionActive: boolean;
  hasGalaxyCosmeticEntitlement?: boolean;
  hasAccess?: boolean;
  galaxyID?: number;
  playerID?: number;
}

export interface PlayerPictureStatus {
  hasAccess: boolean;
  hasCosmetic: boolean;
  isSubscriptionActive: boolean;
  currentRevision: number;
  entitlementExpiredDate: string | null;
  scheduledDeletionDate: string | null;
  approvedPictureId: number | null;
  approvedModerationStatus: 'Approved' | 'Hidden' | null;
  approvedSubmissionDate: string | null;
  pendingPictureId: number | null;
  pendingModerationStatus: 'Pending' | null;
  pendingSubmissionDate: string | null;
  moderationNote: string;
  rejectedPictureId?: number | null;
  rejectedReviewDate?: string | null;
  rejectedModerationNote?: string | null;
  rejectionCooldownUntil?: string | null;
}

export interface ActiveQuest {
  questID: number;
  questKey: string;
  name: string;
  description: string;
  dateAssigned: string;
  completed: boolean;
  canComplete: boolean;
  successText: string;
  pveFaction: number;
}

export interface Bounty {
  bountyID: number;
  galaxyID: number;
  bountySource: number;
  bountyType: number;
  offeringPlayerID: number;
  targetName: string;
  targetPlayerID: number;
  targetPortID: number;
  targetPlanetID: number;
  targetAmount: number;
  reward: number;
  details: string;
  datePosted: string;
  expireDate: string;
  dateEarned: string;
  completed: boolean;
  rewardReservedForPlayerID: number;
  closed: boolean;
  offeringPlayerName: string;
  rewardReservedForPlayerName: string;
}

export interface SectorumUser {
  userID: number;
  loginID: string;
  sessionGUID: string;
  isAdmin: boolean;
  premiumMember: boolean;
  email: string;
  emailVerified: boolean;
  galaxies: number[];
  selectedTheme?: string;
}

export interface Galaxy {
  galaxyID: number;
  galaxyName: string;
  active: boolean;
  bigBangComplete: boolean;
  readyForJoin: boolean;
  privateGame: boolean;
  locked: boolean;
  closed: boolean;
  lockedForBilling: boolean;
  description: string;
  seed: number;
  eliminationMode: number;
  gameOver: boolean;
  activePlayers: number;
  totalPlayers: number;
  cols: number;
  rows: number;
  dataVersion: number;
  age: number;
  pvpEnabled: boolean;
  numberOfSectors: number;
  maxPlayers: number;
  isPrivateHosted: boolean;
  ownerUsername: string;
  fuelBasePrice: number;
  organicsBasePrice: number;
  equipmentBasePrice: number;
  turnsToBuildPort: number;
  turnsToAttackPort: number;
  properties: Record<string, any>;
  propertyTypes?: Record<string, string>;
}

export interface GalaxyActivity {
  galaxyLogID: number;
  galaxyID: number;
  galaxyName: string;
  playerID: number;
  logDate: string;
  message: string;
}

export interface InventoryItem {
  inventoryID: number;
  itemKey: string;
  itemDetails: string;
  count: number;
  damagedCount: number;
  totalCount: number;
}

export interface Ship {
  shipID: number;
  galaxyID: number;
  owningPlayerID: number;
  shipClassKey: string;
  shipName: string;
  locationType?: number; // 1 = Core, 2 = OuterRim
  currentSectorNumber: number;
  currentOuterRimRegionID?: number;
  currentOuterRimSectorNumber?: number;
  lastLocationType?: number;
  lastSectorNumber?: number;
  lastOuterRimRegionID?: number;
  lastOuterRimSectorNumber?: number;
  currentPortID: number;
  currentPlanetID: number;
  totalHolds: number;
  fuelHolds: number;
  organicsHolds: number;
  equipmentHolds: number;
  colonistHolds: number;
  fighters: number;
  shields: number;
  credits: number;
  disabled: boolean;
  piloted: boolean;
  freeNameChangeUsed?: boolean;
  landingCount?: number;
  inventory: InventoryItem[];
  towingShipID?: number;
  beingTowedByShipID?: number;
  password?: string;
  owningCorporationID: number;
  owningCorporationName: string;
  owningPlayerName: string;
  originalOwnerName?: string;
  owningPlayerIsNpc?: boolean;
  owningPlayerIsAlien?: boolean;
  alienClassKey?: string;
  npcFaction?: number;
  sectorEntryReport?: string;
  sectorEntryStatus?: number;
  trackerAttached?: boolean;
  cloaked?: boolean;
  inCitadelOnCurrentPlanet?: boolean;
  scanned?: boolean;
  hasAlienTradeGood?: boolean;
}

export interface ShipClass {
  shipClassID: number;
  galaxyID: number;
  name: string;
  key: string;
  basicHoldCost: number;
  mainDriveCost: number;
  computerCost: number;
  shipHullCost: number;
  shipBaseCost: number;
  minHolds: number;
  maxHolds: number;
  maxFighters: number;
  maxShields: number;
  turnsPerWarp: number;
  offensiveOdds: number;
  maxMines: number;
  maxMarkerBeacons: number;
  maxBloomMissiles: number;
  maxFightersPerAttack: number;
  maxTransporterRange: number;
  longRangeScan: boolean;
  wormDrive: boolean;
  planetScanner: boolean;
  photonMissiles: boolean;
  canTow: boolean;
  defaultEscapePod: boolean;
  purchasable: boolean;
  stealthCapable: boolean;
  maxRedMatterDevices: number;
}

export interface AlienClass {
  alienClassID: number;
  galaxyID: number;
  alienClassKey: string;
  alienClassName: string;
  alienClassType: number;
  homeworldSectorNumber: number;
  homeworldPlanetID: number;
  staysAtHome: boolean;
  staysInTerritory: boolean;
  expandsTerritory: boolean;
  wandersMap: boolean;
  isAggressive: boolean;
  isPassive: boolean;
  alignment: string;
  homeworldClass: string;
  homeworldName: string;
  commonShipClass: string;
  rareShipClass: string;
  artifactName: string;
  artifactBuyers: string;
  artifactsWanted: string;
}

export interface Player {
  playerID: number;
  userID: number;
  galaxyID: number;
  playerName: string;
  currentShipID: number;
  locationType?: number; // 1 = Core, 2 = OuterRim
  currentSectorNumber: number;
  currentOuterRimRegionID?: number;
  currentOuterRimSectorNumber?: number;
  lastLocationType?: number;
  lastSectorNumber?: number;
  lastOuterRimRegionID?: number;
  lastOuterRimSectorNumber?: number;
  turnsLeft: number;
  bankCredits: number;
  alignment: number;
  experience: number;
  currentLevel: number;
  dead: boolean;
  commissioned?: boolean;
  corporationID: number;
  corporationName: string;
  corporation?: Corporation | null;
  outstandingLoanBalance: number;
  npc: boolean;
  isAlien: boolean;
  enemyAliens: string;
  tradeAllies?: string;
  alienDebts?: Record<string, number>;
  ships: Record<string, Ship>;
  activeCasinoGame: string;
  casinoGameData: string;
  casinoGameStarted: string;
  discoveredCaprica?: boolean;
  hasCustomPlayerPicture?: boolean;
  playerPictureRevision?: number;
  HasCustomPlayerPicture?: boolean | number;
  PlayerPictureRevision?: number;
}

export interface Warp {
  warpID: number;
  sectorNumberFrom: number;
  sectorNumberTo: number;
  warpType: number;
}

export interface PlanetSummary {
  planetID: number;
  planetName: string;
  planetClassKey: string;
  owningPlayerID: number;
  owningCorporationID: number;
  owningPlayerName: string;
  owningCorporationName: string;
  numberOfShipsOnPlanet: number;
  citadelLevel?: number;
  totalColonists?: number;
  colonistsOnFuel?: number;
  colonistsOnOrganics?: number;
  colonistsOnEquipment?: number;
  unassignedColonists?: number;
  fighters?: number;
  planetaryShields?: number;
  planetStatsHidden?: boolean;
}



export interface PortSummary {
  portID: number;
  portName: string;
  portType: number;
  portClassification: string;
  owningPlayerName: string;
  fuelMarketType?: number;
  organicsMarketType?: number;
  equipmentMarketType?: number;
  fuelOnPort: number;
  organicsOnPort: number;
  equipmentOnPort: number;
  fuelMaxHolds: number;
  organicsMaxHolds: number;
  equipmentMaxHolds: number;
  fuelPrice?: number;
  organicsPrice?: number;
  equipmentPrice?: number;
  fuelBuyPrice?: number;
  fuelSellPrice?: number;
  organicsBuyPrice?: number;
  organicsSellPrice?: number;
  equipmentBuyPrice?: number;
  equipmentSellPrice?: number;
  holdsPrice?: number;
  shieldsPrice?: number;
  fightersPrice?: number;
  portBuildDaysRemaining?: number;
  ownerProfitCredits?: number;
  productivityPct?: number;
  pendingUpgrades?: number;
  pendingFuelUpgrades?: number;
  pendingOrganicsUpgrades?: number;
  pendingEquipmentUpgrades?: number;
  robbableCredits?: number;
  creditsOnPort?: number;
  owningPlayerID?: number;
  portSecurityLevel?: number;
  portDefenseLevel?: number;
  numberOfShipsAtPort?: number;
  mercs?: string;
}

export interface VoidMarketListing {
  listingID: number;
  sellerID: number;
  sellerName: string;
  itemID: string;
  itemName: string;
  itemType: string;
  quantity: number;
  priceCredits: number;
  feeRate: number;
  createdAt: string;
}

export interface VoidMarketPayout {
  payoutID: number;
  netPayoutCredits: number;
  createdAt: string;
}

export interface VoidMarketTip {
  authorName: string;
  message: string;
  createdAt: string;
}

export interface VoidMarketData {
  listings: VoidMarketListing[];
  payouts: VoidMarketPayout[];
  tips: VoidMarketTip[];
  feeRate: number;
}

export interface ArtifactExchangeItem {
  inventoryID: number;
  itemKey: string;
  itemDetails: string;
  count: number;
  sellPrice: number;
}

export interface ItemRecovery {
  recoveryID: number;
  itemKey: string;
  itemDetails: string;
  recoveryPrice: number;
  createdAt?: string;
  expiresAt?: string;
}


export interface PlanetClassLevel {
  levelNumber: number;
  daysToConstruct: number;
  colonists: number;
  fuel: number;
  organics: number;
  equipment: number;
}

export interface PlanetClassInfo {
  planetClassID: number;
  classKey: string;
  className: string;
  classDescription: string;
  colonistsNeededForFuel: number;
  colonistsNeededForOrganics: number;
  colonistsNeededForEquipment: number;
  maxColonistsForFuel: number;
  maxColonistsForOrganics: number;
  maxColonistsForEquipment: number;
  maxFuel: number;
  maxOrganics: number;
  maxEquipment: number;
  maxFuelProduction: number;
  maxOrganicsProduction: number;
  maxEquipmentProduction: number;
  maxFighterProduction: number;
  fuelToMakeFighter: number;
  organicsToMakeFighter: number;
  equipmentToMakeFighter: number;
  classLevels: PlanetClassLevel[];
}

export interface Planet {
  planetID: number;
  galaxyID: number;
  sectorNumber: number;
  planetName: string;
  planetClassKey: string;
  owningPlayerID: number;
  lastOfficialOwningPlayerID: number;
  owningPlayerName: string;
  owningCorporationID: number;
  owningCorporationName: string;
  numberOfShipsOnPlanet: number;
  colonistsOnFuel: number;
  colonistsOnOrganics: number;
  colonistsOnEquipment: number;
  unassignedColonists: number;
  fuel: number;
  organics: number;
  equipment: number;
  fighters: number;
  planetStatsHidden?: boolean;
  citadelLevel: number;
  citadelPassword?: string;
  planetaryShields: number;
  treasury: number;
  citadelUpgrading: boolean;
  citadelUpgradeDaysRemaining: number;
  fuelTradePct: number;
  organicsTradePct: number;
  equipmentTradePct: number;
  fuelBuyWeight: number;
  organicsBuyWeight: number;
  equipmentBuyWeight: number;
  importAllocationIsPercentage: boolean;
  tradeAgreementActive: boolean;
  tradeAgreementLastRun: boolean;
  combatComputerPct: number;
  ionCannonSectorPct: number;
  ionCannonGroundPct: number;
  tractorBeamEnabled: boolean;
  fighterProductionEnabled: boolean;
  redMatterDeviceExplodes: string;
  redMatterDeviceDeployedBy: number;
  isHomeworld: boolean;
  alienClassKey: string;
  medicalBonus: boolean;
  medicalBonusSuspended: boolean;
  productionBonus: boolean;
  npc: boolean;
  citadelRushedToday: boolean;
  inventory: InventoryItem[];
  hasCustomLogo: boolean;
  customLogoRevision: number;
  totalColonists?: number; // Depending on how client calculates it
  fuelProduction?: number;
  organicsProduction?: number;
  equipmentProduction?: number;
}

export interface SectorItem {
  sectorItemID: number;
  itemKey: string;
  itemCount: number;
  damagedCount: number;
  itemData: string;
  owningPlayerName: string;
  owningCorporationName: string;
}

export interface Sector {
  sectorID: number;
  galaxyID: number;
  sectorNumber: number;
  sectorName: string;
  sectorType: number;
  territoryID: number;
  homeSector: boolean;
  hasPort: boolean;
  portType: number;
  portClassification: string;
  navHaz: number;
  safeZone: boolean;
  ring: number;
  warps: Warp[];
  planets: PlanetSummary[];
  sectorItems: SectorItem[];
  ships: Ship[];
  port: PortSummary | null;
  adventureType: string;
  navHazExplored: boolean;
  photonMissileDisruptionEnds?: string;
}

export interface ShipActionResult {
  sectorNumber: number;
  shipID: number;
  podded: boolean;
  killed: boolean;
  disabled: boolean;
  destroyed: boolean;
  turnsLeft: number;
  fuelHolds: number;
  lastSectorNumber: number;
  sectorEntryStatus: number;
  stoppingSector: number;
  tollDemanded: number;
  attackerResult: string;
  defenderResult: string;
  portID: number;
  planetID: number;
  targetShipID: number;
  actionTerminated: boolean;
  actionSuccess: boolean;
  cargoCacheRetrieved: boolean;
  discoveredHomeworldKey: string;
  rawJson?: string;
}

export interface PortTradeQuote {
  type: 'FULL_QUOTE' | 'REDUCED_QUOTE' | 'PRICE_CHANGED' | 'ERROR';
  requestedQuantity: number;
  maximumQuantity: number;
  totalPrice: number;
  averageUnitPrice: number;
  direction: 'BUY' | 'SELL';
  quoteDate?: string;
  quoteVersion: string;
  reductionReason?: string;
  raw: string;
}

function stringValue(value: unknown, fallback = ''): string {
  return value === null || value === undefined ? fallback : String(value);
}

function numberValue(value: unknown, fallback = 0): number {
  if (typeof value === 'number' && Number.isFinite(value)) return value;
  const parsed = Number(value);
  return Number.isFinite(parsed) ? parsed : fallback;
}

function booleanValue(value: unknown, fallback = false): boolean {
  if (typeof value === 'boolean') return value;
  if (typeof value === 'number') return value !== 0;
  if (typeof value === 'string') return ['1', 'true', 't', 'y'].includes(value.toLowerCase());
  return fallback;
}

function optionalNumber(value: unknown): number | undefined {
  return value === null || value === undefined ? undefined : numberValue(value);
}

function optionalBoolean(value: unknown): boolean | undefined {
  return value === null || value === undefined ? undefined : booleanValue(value);
}

function recordValue(value: unknown): Record<string, unknown> {
  return value !== null && typeof value === 'object' ? (value as Record<string, unknown>) : {};
}

function parseCorporation(value: unknown): Corporation | undefined {
  const data = recordValue(value);
  if (Object.keys(data).length === 0) return undefined;

  return {
    corporationID: numberValue(data.corporationID),
    corporationName: strongUnescape(stringValue(data.corporationName)),
    galaxyID: numberValue(data.galaxyID),
    owningPlayerID: numberValue(data.owningPlayerID),
    owningPlayerName: strongUnescape(stringValue(data.owningPlayerName)),
    hasCustomLogo: booleanValue(data.hasCustomLogo),
    customLogoRevision: numberValue(data.customLogoRevision),
    invites: stringValue(data.invites),
  };
}

export function parseShipOwnershipApproval(value: unknown): ShipOwnershipApproval {
  const data = recordValue(value);
  return {
    approvalID: numberValue(data.approvalID ?? data.ApprovalID),
    galaxyID: numberValue(data.galaxyID ?? data.GalaxyID),
    shipID: numberValue(data.shipID ?? data.ShipID),
    shipName: strongUnescape(stringValue(data.shipName ?? data.ShipName)),
    corporationID: numberValue(data.corporationID ?? data.CorporationID),
    corporationName: strongUnescape(stringValue(data.corporationName ?? data.CorporationName)),
    requestingPlayerID: numberValue(data.requestingPlayerID ?? data.RequestingPlayerID),
    requestingPlayerName: strongUnescape(stringValue(data.requestingPlayerName ?? data.RequestingPlayerName)),
    requestedClaimAsCorporate: booleanValue(data.requestedClaimAsCorporate ?? data.RequestedClaimAsCorporate),
    requestedCorporationID: numberValue(data.requestedCorporationID ?? data.RequestedCorporationID),
    requestedCorporationName: strongUnescape(stringValue(data.requestedCorporationName ?? data.RequestedCorporationName)),
    status: stringValue(data.status ?? data.Status).toUpperCase(),
    requestedAt: stringValue(data.requestedAt ?? data.RequestedAt),
    expiresAt: stringValue(data.expiresAt ?? data.ExpiresAt),
    decidedAt: (data.decidedAt ?? data.DecidedAt ?? null) as string | null,
    decidedByPlayerID: numberValue(data.decidedByPlayerID ?? data.DecidedByPlayerID),
    decidedByPlayerName: strongUnescape(stringValue(data.decidedByPlayerName ?? data.DecidedByPlayerName)),
    canDecide: booleanValue(data.canDecide ?? data.CanDecide),
  };
}

export function parseUser(value: Record<string, unknown>): SectorumUser {
  return {
    userID: numberValue(value.userID),
    loginID: stringValue(value.loginID),
    sessionGUID: stringValue(value.sessionGUID),
    isAdmin: booleanValue(value.isAdmin),
    premiumMember: booleanValue(value.premiumMember),
    email: stringValue(value.email),
    emailVerified: booleanValue(value.emailVerified),
    galaxies: Array.isArray(value.galaxies) ? value.galaxies.map((id) => numberValue(id)) : [],
    selectedTheme: stringValue(value.selectedTheme) || 'dark_electric',
  };
}

export function parseGalaxy(value: unknown): Galaxy {
  const data = recordValue(value);
  const properties = recordValue(data.properties);
  const propertyTypes = Object.fromEntries(
    Object.entries(recordValue(data.propertyTypes)).map(([key, propertyType]) => [
      key,
      stringValue(propertyType),
    ]),
  );
  return {
    galaxyID: numberValue(data.galaxyID),
    galaxyName: stringValue(data.galaxyName, 'Unnamed Galaxy'),
    active: booleanValue(data.active, true),
    bigBangComplete: booleanValue(data.bigBangComplete),
    readyForJoin: booleanValue(data.readyForJoin),
    privateGame: booleanValue(data.privateGame),
    locked: booleanValue(data.locked),
    closed: booleanValue(data.closed),
    lockedForBilling: booleanValue(data.lockedForBilling),
    description: stringValue(data.description),
    seed: numberValue(data.seed, numberValue(properties.seed)),
    eliminationMode: numberValue(data.eliminationMode, numberValue(properties.eliminationMode)),
    gameOver: booleanValue(data.gameOver, booleanValue(properties.gameOver)),
    activePlayers: numberValue(data.activePlayers),
    totalPlayers: numberValue(data.totalPlayers),
    cols: numberValue(data.cols),
    rows: numberValue(data.rows),
    dataVersion: numberValue(data.dataVersion, 1),
    age: numberValue(data.age),
    pvpEnabled: booleanValue(properties.pvpEnabled, true),
    numberOfSectors: numberValue(properties.numberOfSectors, 1000),
    maxPlayers: numberValue(data.maxPlayers, 500),
    isPrivateHosted: booleanValue(data.isPrivateHosted),
    ownerUsername: stringValue(data.ownerUsername),
    fuelBasePrice: numberValue(properties.fuelBasePrice, 20),
    organicsBasePrice: numberValue(properties.organicsBasePrice, 40),
    equipmentBasePrice: numberValue(properties.equipmentBasePrice, 80),
    turnsToBuildPort: numberValue(properties.turnsToBuildPort, 150),
    turnsToAttackPort: numberValue(properties.turnsToAttackPort, 10),
    properties: properties,
    propertyTypes,
  };
}

export function parseGalaxyActivity(value: unknown): GalaxyActivity {
  const data = recordValue(value);
  return {
    galaxyLogID: numberValue(data.galaxyLogID),
    galaxyID: numberValue(data.galaxyID),
    galaxyName: stringValue(data.galaxyName, 'Unknown galaxy'),
    playerID: numberValue(data.playerID),
    logDate: stringValue(data.logDate),
    message: strongUnescape(stringValue(data.message)),
  };
}

// strongUnescape is imported from ../utils/unescape and re-exported above

function parseInventory(value: unknown): InventoryItem[] {
  if (!Array.isArray(value)) return [];
  return value.map((entry) => {
    const data = recordValue(entry);
    const count = numberValue(data.count);
    const damagedCount = numberValue(data.damagedCount);
    return {
      inventoryID: numberValue(data.inventoryID),
      itemKey: stringValue(data.itemKey),
      itemDetails: stringValue(data.itemDetails),
      count,
      damagedCount,
      totalCount: numberValue(data.totalCount, count + damagedCount),
    };
  });
}

export function parseShip(value: unknown): Ship {
  const data = recordValue(value);
  return {
    shipID: numberValue(data.shipID),
    galaxyID: numberValue(data.galaxyID),
    owningPlayerID: numberValue(data.owningPlayerID),
    shipClassKey: stringValue(data.shipClassKey),
    shipName: strongUnescape(stringValue(data.shipName, 'SHIP')),
    locationType: numberValue(data.locationType, 1),
    currentSectorNumber: numberValue(data.currentSectorNumber),
    currentPortID: numberValue(data.currentPortID),
    currentPlanetID: numberValue(data.currentPlanetID),
    totalHolds: numberValue(data.totalHolds),
    fuelHolds: numberValue(data.fuelHolds),
    organicsHolds: numberValue(data.organicsHolds),
    equipmentHolds: numberValue(data.equipmentHolds),
    colonistHolds: numberValue(data.colonistHolds),
    fighters: numberValue(data.fighters),
    shields: numberValue(data.shields),
    credits: numberValue(data.credits),
    disabled: booleanValue(data.disabled),
    piloted: booleanValue(data.piloted, true),
    freeNameChangeUsed: booleanValue(data.freeNameChangeUsed),
    landingCount: numberValue(data.landingCount, 0),
    towingShipID: data.towingShipID !== undefined ? numberValue(data.towingShipID) : undefined,
    beingTowedByShipID: data.beingTowedByShipID !== undefined ? numberValue(data.beingTowedByShipID) : undefined,
    password: data.password ? String(data.password) : '',
    owningCorporationID: numberValue(data.owningCorporationID, 0),
    owningCorporationName: strongUnescape(data.owningCorporationName ? String(data.owningCorporationName) : ''),
    owningPlayerName: strongUnescape(data.owningPlayerName ? String(data.owningPlayerName) : ''),
    originalOwnerName: strongUnescape(stringValue(data.originalOwnerName)),
    owningPlayerIsNpc: booleanValue(data.owningPlayerIsNpc),
    owningPlayerIsAlien: booleanValue(data.owningPlayerIsAlien),
    npcFaction: numberValue(data.npcFaction),
    sectorEntryReport: strongUnescape(stringValue(data.sectorEntryReport)),
    sectorEntryStatus: numberValue(data.sectorEntryStatus, 1),
    inventory: parseInventory(data.inventory),
    trackerAttached: booleanValue(data.trackerAttached),
    cloaked: booleanValue(data.cloaked),
    inCitadelOnCurrentPlanet: booleanValue(data.inCitadelOnCurrentPlanet),
    scanned: booleanValue(data.scanned),
    hasAlienTradeGood: data.hasAlienTradeGood !== undefined ? booleanValue(data.hasAlienTradeGood) : true,
  };
}

export function parseShipClass(value: unknown, fallbackKey = ''): ShipClass {
  const data = recordValue(value);
  const key = stringValue(data.key, fallbackKey);
  return {
    shipClassID: numberValue(data.shipClassID),
    galaxyID: numberValue(data.galaxyID),
    name: stringValue(data.name, formatShipClassName(key)),
    key,
    basicHoldCost: numberValue(data.basicHoldCost),
    mainDriveCost: numberValue(data.mainDriveCost),
    computerCost: numberValue(data.computerCost),
    shipHullCost: numberValue(data.shipHullCost),
    shipBaseCost: numberValue(data.shipBaseCost),
    minHolds: numberValue(data.minHolds),
    maxHolds: numberValue(data.maxHolds),
    maxFighters: numberValue(data.maxFighters),
    maxShields: numberValue(data.maxShields),
    turnsPerWarp: numberValue(data.turnsPerWarp),
    offensiveOdds: numberValue(data.offensiveOdds),
    maxMines: numberValue(data.maxMines),
    maxMarkerBeacons: numberValue(data.maxMarkerBeacons),
    maxBloomMissiles: numberValue(data.maxBloomMissiles),
    maxFightersPerAttack: numberValue(data.maxFightersPerAttack),
    maxTransporterRange: numberValue(data.maxTransporterRange),
    longRangeScan: booleanValue(data.longRangeScan),
    wormDrive: booleanValue(data.wormDrive),
    planetScanner: booleanValue(data.planetScanner),
    photonMissiles: booleanValue(data.photonMissiles),
    canTow: booleanValue(data.canTow, key.toLowerCase() !== 'escapepod'),
    defaultEscapePod: booleanValue(data.defaultEscapePod, true),
    purchasable: booleanValue(data.purchasable, true),
    stealthCapable: booleanValue(data.stealthCapable),
    maxRedMatterDevices: numberValue(data.maxRedMatterDevices),
  };
}

export function parseShipClasses(value: unknown): Record<string, ShipClass> {
  const classes: Record<string, ShipClass> = {};
  for (const [key, rawShipClass] of Object.entries(recordValue(value))) {
    const shipClass = parseShipClass(rawShipClass, key);
    classes[(shipClass.key || key).toLowerCase()] = shipClass;
  }
  return classes;
}

export interface MapNote {
  mapNoteID: number;
  galaxyID: number;
  sectorNumber: number;
  playerID: number;
  goodSector: boolean;
  warningSector: boolean;
  badSector: boolean;
  notes: string;
}

export interface PveKnownObjective {
  pveKnownObjectiveID: number;
  pveObjectiveID: number;
  galaxyID: number;
  playerID: number;
  objectiveType: string;
  sectorNumber: number;
  state: string; // "active" or "inactive"
  escalationLevel: number;
}

export class VisitedSectorData {
  galaxyID: number = 0;
  playerID: number = 0;
  sectorNumber: number = 0;
  sectorCoord: { x: number; y: number } = { x: -1, y: -1 };
  portTypeAndDisposition: string = '';
  portClassification: string = '';
  planets: string = '';
  dangerInSector: boolean = false;
  territoryID: number = 0;
  wormhole: number = 0;
  warps: number[] = [];

  // calculated data
  portType: number = 0;
  portDisposition: number = 0;

  static parse(vsd: string): VisitedSectorData {
    const data = new VisitedSectorData();
    if (vsd && vsd.length > 0) {
      const arr = vsd.split('.');
      let x = 0;

      data.sectorNumber = parseInt(arr[x++].substring(1), 10);
      
      const scoordStr = arr[x++];
      const scoordStrArr = scoordStr.split(':');
      data.sectorCoord = { x: parseInt(scoordStrArr[0], 10), y: parseInt(scoordStrArr[1], 10) };
      
      data.portTypeAndDisposition = arr[x++];
      data.portClassification = arr[x++];
      
      const pstr = arr[x++];
      data.planets = pstr !== '_' ? pstr : '';
      
      data.dangerInSector = arr[x++] === '1';
      data.territoryID = parseInt(arr[x++], 10);
      data.wormhole = parseInt(arr[x++], 10);

      const warpsStr = arr[x++];
      if (warpsStr && warpsStr !== '_') {
        const warpsStrArr = warpsStr.split('_');
        for (const str of warpsStrArr) {
          if (str) {
            data.warps.push(parseInt(str, 10));
          }
        }
      }

      // calculated values
      if (data.portTypeAndDisposition.length > 1) {
        data.portType = parseInt(
          data.portTypeAndDisposition.substring(0, data.portTypeAndDisposition.length - 1),
          10
        );
        data.portDisposition = parseInt(
          data.portTypeAndDisposition[data.portTypeAndDisposition.length - 1],
          10
        );
      }
    }
    return data;
  }
}

function formatShipClassName(key: string): string {
  if (!key) return 'Unknown Class';
  return key
    .replace(/([a-z])([A-Z])/g, '$1 $2')
    .replace(/[_-]+/g, ' ')
    .replace(/^./, (character) => character.toUpperCase());
}

export function parsePlayer(value: Record<string, unknown>): Player {
  const ships: Record<string, Ship> = {};
  const rawShips = recordValue(value.ships);
  for (const [key, rawShip] of Object.entries(rawShips)) {
    const ship = parseShip(rawShip);
    ships[String(ship.shipID || key)] = ship;
  }
  return {
    playerID: numberValue(value.playerID),
    userID: numberValue(value.userID),
    galaxyID: numberValue(value.galaxyID),
    playerName: strongUnescape(stringValue(value.playerName)),
    currentShipID: numberValue(value.currentShipID),
    locationType: numberValue(value.locationType, 1),
    currentSectorNumber: numberValue(value.currentSectorNumber),
    lastSectorNumber: numberValue(value.lastSectorNumber, 0),
    turnsLeft: numberValue(value.turnsLeft),
    bankCredits: numberValue(value.bankCredits),
    alignment: numberValue(value.alignment),
    experience: numberValue(value.experience),
    currentLevel: numberValue(value.currentLevel),
    dead: booleanValue(value.dead),
    commissioned: booleanValue(value.commissioned),
    corporationID: numberValue(value.corporationID),
    corporationName: stringValue(value.corporationName),
    corporation: parseCorporation(value.corporation),
    outstandingLoanBalance: numberValue(value.outstandingLoanBalance),
    npc: booleanValue(value.npc),
    isAlien: booleanValue(value.isAlien),
    enemyAliens: stringValue(value.enemyAliens),
    tradeAllies: stringValue(value.tradeAllies),
    ships,
    activeCasinoGame: stringValue(value.activeCasinoGame),
    casinoGameData: stringValue(value.casinoGameData),
    casinoGameStarted: stringValue(value.casinoGameStarted),
    discoveredCaprica: booleanValue(value.discoveredCaprica),
    hasCustomPlayerPicture: booleanValue(value.hasCustomPlayerPicture ?? value.HasCustomPlayerPicture),
    playerPictureRevision: numberValue(value.playerPictureRevision ?? value.PlayerPictureRevision, 0),
  };
}

function parsePlanetSummary(value: unknown): PlanetSummary {
  const data = recordValue(value);
  return {
    planetID: numberValue(data.planetID),
    planetName: strongUnescape(stringValue(data.planetName, 'Unnamed Planet')),
    planetClassKey: stringValue(data.planetClassKey),
    owningPlayerID: numberValue(data.owningPlayerID),
    owningCorporationID: numberValue(data.owningCorporationID),
    owningPlayerName: strongUnescape(stringValue(data.owningPlayerName)),
    owningCorporationName: strongUnescape(stringValue(data.owningCorporationName)),
    numberOfShipsOnPlanet: numberValue(data.numberOfShipsOnPlanet),
    citadelLevel: optionalNumber(data.citadelLevel),
    fighters: optionalNumber(data.fighters),
    planetaryShields: optionalNumber(data.planetaryShields),
    totalColonists: optionalNumber(data.totalColonists),
    colonistsOnFuel: optionalNumber(data.colonistsOnFuel),
    colonistsOnOrganics: optionalNumber(data.colonistsOnOrganics),
    colonistsOnEquipment: optionalNumber(data.colonistsOnEquipment),
    unassignedColonists: optionalNumber(data.unassignedColonists),
    planetStatsHidden: optionalBoolean(data.planetStatsHidden),
  };
}

export function parsePlanet(value: unknown): Planet {
  const data = recordValue(value);
  const cFuel = numberValue(data.colonistsOnFuel);
  const cOrg = numberValue(data.colonistsOnOrganics);
  const cEq = numberValue(data.colonistsOnEquipment);
  const cUn = numberValue(data.unassignedColonists);
  return {
    planetID: numberValue(data.planetID),
    galaxyID: numberValue(data.galaxyID),
    sectorNumber: numberValue(data.sectorNumber),
    planetName: strongUnescape(stringValue(data.planetName, 'Unnamed Planet')),
    planetClassKey: stringValue(data.planetClassKey, 'M'),
    owningPlayerID: numberValue(data.owningPlayerID),
    owningPlayerName: strongUnescape(stringValue(data.owningPlayerName)),
    owningCorporationID: numberValue(data.owningCorporationID),
    owningCorporationName: strongUnescape(stringValue(data.owningCorporationName)),
    numberOfShipsOnPlanet: numberValue(data.numberOfShipsOnPlanet),
    colonistsOnFuel: cFuel,
    colonistsOnOrganics: cOrg,
    colonistsOnEquipment: cEq,
    unassignedColonists: cUn,
    fuel: numberValue(data.fuel),
    organics: numberValue(data.organics),
    equipment: numberValue(data.equipment),
    fighters: numberValue(data.fighters),
    planetStatsHidden: booleanValue(data.planetStatsHidden),
    citadelLevel: numberValue(data.citadelLevel),
    citadelPassword: stringValue(data.citadelPassword),
    planetaryShields: numberValue(data.planetaryShields),
    treasury: numberValue(data.treasury),
    isHomeworld: booleanValue(data.isHomeworld),
    alienClassKey: stringValue(data.alienClassKey),
    lastOfficialOwningPlayerID: numberValue(data.lastOfficialOwningPlayerID),
    citadelUpgrading: booleanValue(data.citadelUpgrading),
    citadelUpgradeDaysRemaining: numberValue(data.citadelUpgradeDaysRemaining),
    fuelTradePct: numberValue(data.fuelTradePct),
    organicsTradePct: numberValue(data.organicsTradePct),
    equipmentTradePct: numberValue(data.equipmentTradePct),
    fuelBuyWeight: numberValue(data.fuelBuyWeight),
    organicsBuyWeight: numberValue(data.organicsBuyWeight),
    equipmentBuyWeight: numberValue(data.equipmentBuyWeight),
    importAllocationIsPercentage: booleanValue(data.importAllocationIsPercentage),
    tradeAgreementActive: booleanValue(data.tradeAgreementActive),
    tradeAgreementLastRun: booleanValue(data.tradeAgreementLastRun),
    combatComputerPct: numberValue(data.combatComputerPct),
    ionCannonSectorPct: numberValue(data.ionCannonSectorPct),
    ionCannonGroundPct: numberValue(data.ionCannonGroundPct),
    tractorBeamEnabled: booleanValue(data.tractorBeamEnabled),
    fighterProductionEnabled: booleanValue(data.fighterProductionEnabled),
    redMatterDeviceExplodes: stringValue(data.redMatterDeviceExplodes),
    redMatterDeviceDeployedBy: numberValue(data.redMatterDeviceDeployedBy),
    medicalBonus: booleanValue(data.medicalBonus),
    medicalBonusSuspended: booleanValue(data.medicalBonusSuspended),
    productionBonus: booleanValue(data.productionBonus),
    npc: booleanValue(data.npc),
    citadelRushedToday: booleanValue(data.citadelRushedToday),
    hasCustomLogo: booleanValue(data.hasCustomLogo),
    customLogoRevision: numberValue(data.customLogoRevision),
    inventory: parseInventory(data.inventory),
    totalColonists: cFuel + cOrg + cEq + cUn,
    fuelProduction: numberValue(data.fuelProduction, 0),
    organicsProduction: numberValue(data.organicsProduction, 0),
    equipmentProduction: numberValue(data.equipmentProduction, 0),
  };
}

function parsePort(value: unknown): PortSummary | null {
  if (value === null || value === undefined) return null;
  const data = recordValue(value);
  return {
    portID: numberValue(data.portID),
    portName: strongUnescape(stringValue(data.portName, 'Unnamed Port')),
    portType: numberValue(data.portType),
    portClassification: stringValue(data.portClassification),
    owningPlayerName: strongUnescape(stringValue(data.owningPlayerName)),
    fuelMarketType: optionalNumber(data.fuelMarketType),
    organicsMarketType: optionalNumber(data.organicsMarketType),
    equipmentMarketType: optionalNumber(data.equipmentMarketType),
    fuelOnPort: numberValue(data.fuelOnPort),
    organicsOnPort: numberValue(data.organicsOnPort),
    equipmentOnPort: numberValue(data.equipmentOnPort),
    fuelMaxHolds: numberValue(data.fuelMaxHolds),
    organicsMaxHolds: numberValue(data.organicsMaxHolds),
    equipmentMaxHolds: numberValue(data.equipmentMaxHolds),
    fuelPrice: numberValue(data.fuelPrice, 0),
    organicsPrice: numberValue(data.organicsPrice, 0),
    equipmentPrice: numberValue(data.equipmentPrice, 0),
    fuelBuyPrice: optionalNumber(data.fuelBuyPrice),
    fuelSellPrice: optionalNumber(data.fuelSellPrice),
    organicsBuyPrice: optionalNumber(data.organicsBuyPrice),
    organicsSellPrice: optionalNumber(data.organicsSellPrice),
    equipmentBuyPrice: optionalNumber(data.equipmentBuyPrice),
    equipmentSellPrice: optionalNumber(data.equipmentSellPrice),
    holdsPrice: optionalNumber(data.holdsPrice),
    shieldsPrice: optionalNumber(data.shieldsPrice),
    fightersPrice: optionalNumber(data.fightersPrice),
    portBuildDaysRemaining: numberValue(data.portBuildDaysRemaining, 0),
    ownerProfitCredits: numberValue(data.ownerProfitCredits, 0),
    productivityPct: numberValue(data.productivityPct, 0),
    pendingUpgrades: numberValue(data.pendingUpgrades, 0),
    pendingFuelUpgrades: numberValue(data.pendingFuelUpgrades, 0),
    pendingOrganicsUpgrades: numberValue(data.pendingOrganicsUpgrades, 0),
    pendingEquipmentUpgrades: numberValue(data.pendingEquipmentUpgrades, 0),
    robbableCredits: numberValue(data.robbableCredits, 0),
    creditsOnPort: numberValue(data.creditsOnPort, 0),
    owningPlayerID: numberValue(data.owningPlayerID, 0),
    portSecurityLevel: numberValue(data.portSecurityLevel, 0),
    portDefenseLevel: numberValue(data.portDefenseLevel, 0),
    numberOfShipsAtPort: optionalNumber(data.numberOfShipsAtPort),
    mercs: stringValue(data.mercs),
  };
}

function parseSectorItem(value: unknown): SectorItem {
  const data = recordValue(value);
  return {
    sectorItemID: numberValue(data.sectorItemID),
    itemKey: stringValue(data.itemKey),
    itemCount: numberValue(data.itemCount),
    damagedCount: numberValue(data.damagedCount),
    itemData: strongUnescape(stringValue(data.itemData)),
    owningPlayerName: strongUnescape(stringValue(data.owningPlayerName)),
    owningCorporationName: strongUnescape(stringValue(data.owningCorporationName)),
  };
}

function parseWarp(value: unknown): Warp {
  const data = recordValue(value);
  return {
    warpID: numberValue(data.warpID),
    sectorNumberFrom: numberValue(data.sectorNumberFrom),
    sectorNumberTo: numberValue(data.sectorNumberTo),
    warpType: numberValue(data.warpType),
  };
}

export function parseSector(value: Record<string, unknown>): Sector {
  return {
    sectorID: numberValue(value.sectorID),
    galaxyID: numberValue(value.galaxyID),
    sectorNumber: numberValue(value.sectorNumber),
    sectorName: stringValue(value.sectorName, 'Unknown Sector'),
    sectorType: numberValue(value.sectorType, 1),
    territoryID: numberValue(value.territoryID),
    homeSector: booleanValue(value.homeSector),
    hasPort: booleanValue(value.hasPort),
    portType: numberValue(value.portType),
    portClassification: stringValue(value.portClassification),
    navHaz: numberValue(value.navHaz),
    safeZone: booleanValue(value.safeZone),
    ring: numberValue(value.ring),
    warps: Array.isArray(value.warps) ? value.warps.map(parseWarp) : [],
    planets: Array.isArray(value.planets) ? value.planets.map(parsePlanetSummary) : [],
    sectorItems: Array.isArray(value.sectorItems) ? value.sectorItems.map(parseSectorItem) : [],
    ships: value.ships
      ? Array.isArray(value.ships)
        ? value.ships.map(parseShip).filter((ship) => !ship.cloaked)
        : Object.values(value.ships).map(parseShip).filter((ship) => !ship.cloaked)
      : [],
    port: parsePort(value.port),
    adventureType: stringValue(value.adventureType),
    navHazExplored: booleanValue(value.navHazExplored),
  };
}

export function parseShipActionResult(value: unknown): ShipActionResult {
  const data = recordValue(value);
  return {
    sectorNumber: numberValue(data.sectorNumber),
    shipID: numberValue(data.shipID),
    podded: booleanValue(data.podded),
    killed: booleanValue(data.killed),
    disabled: booleanValue(data.disabled),
    destroyed: booleanValue(data.destroyed),
    turnsLeft: numberValue(data.turnsLeft, -1),
    fuelHolds: numberValue(data.fuelHolds, -1),
    lastSectorNumber: numberValue(data.lastSectorNumber, -1),
    sectorEntryStatus: numberValue(data.sectorEntryStatus, -1),
    stoppingSector: numberValue(data.stoppingSector, -1),
    tollDemanded: numberValue(data.tollDemanded, -1),
    attackerResult: stringValue(data.attackerResult),
    defenderResult: stringValue(data.defenderResult),
    portID: numberValue(data.portID),
    planetID: numberValue(data.planetID),
    targetShipID: numberValue(data.targetShipID),
    actionTerminated: booleanValue(data.actionTerminated),
    actionSuccess: booleanValue(data.actionSuccess),
    cargoCacheRetrieved: booleanValue(data.cargoCacheRetrieved),
    discoveredHomeworldKey: stringValue(data.discoveredHomeworldKey),
    rawJson: JSON.stringify(data),
  };
}

export function parsePlanetClassLevel(value: unknown): PlanetClassLevel {
  const data = recordValue(value);
  return {
    levelNumber: numberValue(data.levelNumber),
    daysToConstruct: numberValue(data.daysToConstruct),
    colonists: numberValue(data.colonists),
    fuel: numberValue(data.fuel),
    organics: numberValue(data.organics),
    equipment: numberValue(data.equipment),
  };
}

export function parsePlanetClassInfo(value: unknown): PlanetClassInfo {
  const data = recordValue(value);
  const rawLevels = Array.isArray(data.classLevels) ? data.classLevels : [];
  return {
    planetClassID: numberValue(data.planetClassID),
    classKey: stringValue(data.classKey, stringValue(data.planetClassKey)),
    className: stringValue(data.className),
    classDescription: stringValue(data.classDescription),
    colonistsNeededForFuel: numberValue(data.colonistsNeededForFuel),
    colonistsNeededForOrganics: numberValue(data.colonistsNeededForOrganics),
    colonistsNeededForEquipment: numberValue(data.colonistsNeededForEquipment),
    maxColonistsForFuel: numberValue(data.maxColonistsForFuel),
    maxColonistsForOrganics: numberValue(data.maxColonistsForOrganics),
    maxColonistsForEquipment: numberValue(data.maxColonistsForEquipment),
    maxFuel: numberValue(data.maxFuel),
    maxOrganics: numberValue(data.maxOrganics),
    maxEquipment: numberValue(data.maxEquipment),
    maxFuelProduction: numberValue(data.maxFuelProduction),
    maxOrganicsProduction: numberValue(data.maxOrganicsProduction),
    maxEquipmentProduction: numberValue(data.maxEquipmentProduction),
    maxFighterProduction: numberValue(data.maxFighterProduction),
    fuelToMakeFighter: numberValue(data.fuelToMakeFighter),
    organicsToMakeFighter: numberValue(data.organicsToMakeFighter),
    equipmentToMakeFighter: numberValue(data.equipmentToMakeFighter),
    classLevels: rawLevels.map(parsePlanetClassLevel),
  };
}

export function parsePortTradeQuote(quoteResult: string): PortTradeQuote {
  const raw = quoteResult.trim();
  const parts = raw.split('|');
  const typeHeader = parts[0] || '';

  if (typeHeader === 'FULL_QUOTE') {
    // FULL_QUOTE|quantity|quantity|totalPrice|averageUnitPrice|direction|marketDate|quoteVersion
    const requestedQuantity = numberValue(parts[1]);
    const maximumQuantity = numberValue(parts[2]);
    const totalPrice = numberValue(parts[3]);
    const averageUnitPrice = numberValue(parts[4]);
    const direction = (parts[5] === 'SELL' ? 'SELL' : 'BUY') as 'BUY' | 'SELL';
    const quoteDate = parts[6] || '';
    const quoteVersion = parts[7] || '';
    return {
      type: 'FULL_QUOTE',
      requestedQuantity,
      maximumQuantity,
      totalPrice,
      averageUnitPrice,
      direction,
      quoteDate,
      quoteVersion,
      raw,
    };
  }

  if (typeHeader === 'REDUCED_QUOTE') {
    // REDUCED_QUOTE|requestedQuantity|maximumQuantity|totalPrice|averageUnitPrice|reason|direction|marketDate|quoteVersion
    const requestedQuantity = numberValue(parts[1]);
    const maximumQuantity = numberValue(parts[2]);
    const totalPrice = numberValue(parts[3]);
    const averageUnitPrice = numberValue(parts[4]);
    const reductionReason = parts[5] || '';
    const direction = (parts[6] === 'SELL' ? 'SELL' : 'BUY') as 'BUY' | 'SELL';
    const quoteDate = parts[7] || '';
    const quoteVersion = parts[8] || '';
    return {
      type: 'REDUCED_QUOTE',
      requestedQuantity,
      maximumQuantity,
      totalPrice,
      averageUnitPrice,
      reductionReason,
      direction,
      quoteDate,
      quoteVersion,
      raw,
    };
  }

  if (typeHeader === 'PRICE_CHANGED') {
    // PRICE_CHANGED|requestedQuantity|maximumQuantity|totalPrice|averageUnitPrice|reason|direction|marketDate|quoteVersion
    const requestedQuantity = numberValue(parts[1]);
    const maximumQuantity = numberValue(parts[2]);
    const totalPrice = numberValue(parts[3]);
    const averageUnitPrice = numberValue(parts[4]);
    const reductionReason = parts[5] || '';
    const direction = (parts[6] === 'SELL' ? 'SELL' : 'BUY') as 'BUY' | 'SELL';
    const quoteDate = parts[7] || '';
    const quoteVersion = parts[8] || '';
    return {
      type: 'PRICE_CHANGED',
      requestedQuantity,
      maximumQuantity,
      totalPrice,
      averageUnitPrice,
      reductionReason,
      direction,
      quoteDate,
      quoteVersion,
      raw,
    };
  }

  return {
    type: 'ERROR',
    requestedQuantity: 0,
    maximumQuantity: 0,
    totalPrice: 0,
    averageUnitPrice: 0,
    direction: 'BUY',
    quoteVersion: '',
    raw,
  };
}

export function currentShipFor(player: Player): Ship | null {
  return player.ships[String(player.currentShipID)] ?? null;
}

export function calculatePortValue(port: PortSummary, galaxy: Galaxy): number {
  return (
    10000
    + port.fuelOnPort * galaxy.fuelBasePrice
    + port.organicsOnPort * galaxy.organicsBasePrice
    + port.equipmentOnPort * galaxy.equipmentBasePrice
    + (port.creditsOnPort ?? 0)
    + port.fuelMaxHolds
    + port.organicsMaxHolds
    + port.equipmentMaxHolds
    + Math.floor(35000 * (port.productivityPct ?? 0))
  );
}

export function hasInventory(ship: Ship | null, itemKey: string): boolean {
  return (
    ship?.inventory?.some(
      (item) => item.itemKey.toLowerCase() === itemKey.toLowerCase() && item.count > 0,
    ) ?? false
  );
}

export function isShipDocked(ship: Ship | null): boolean {
  return Boolean(ship && ship.currentPortID > 0);
}

export function isShipLanded(ship: Ship | null): boolean {
  return Boolean(ship && ship.currentPlanetID > 0);
}

export function generateEconomicRequestId(): string {
  if (typeof crypto !== 'undefined' && typeof crypto.randomUUID === 'function') {
    return crypto.randomUUID().replace(/-/g, '');
  }
  return Math.random().toString(36).substring(2) + Date.now().toString(36);
}

export function parseAlienClass(value: unknown): AlienClass {
  const data = recordValue(value);
  return {
    alienClassID: numberValue(data.alienClassID),
    galaxyID: numberValue(data.galaxyID),
    alienClassKey: stringValue(data.alienClassKey),
    alienClassName: stringValue(data.alienClassName),
    alienClassType: numberValue(data.alienClassType),
    homeworldSectorNumber: numberValue(data.homeworldSectorNumber),
    homeworldPlanetID: numberValue(data.homeworldPlanetID),
    staysAtHome: booleanValue(data.staysAtHome),
    staysInTerritory: booleanValue(data.staysInTerritory),
    expandsTerritory: booleanValue(data.expandsTerritory),
    wandersMap: booleanValue(data.wandersMap),
    isAggressive: booleanValue(data.isAggressive),
    isPassive: booleanValue(data.isPassive),
    alignment: stringValue(data.alignment),
    homeworldClass: stringValue(data.homeworldClass),
    homeworldName: stringValue(data.homeworldName),
    commonShipClass: stringValue(data.commonShipClass),
    rareShipClass: stringValue(data.rareShipClass),
    artifactName: stringValue(data.artifactName),
    artifactBuyers: stringValue(data.artifactBuyers),
    artifactsWanted: stringValue(data.artifactsWanted),
  };
}

export * from './message';
export * from './pveContract';

export interface OuterRimRegion {
  RegionID: number;
  GalaxyID: number;
  DirectorEventID?: number | null;
  RegionName: string;
  Theme: string;
  Status: string;
  AnchorCoreSectorNumber: number;
  CreatedAtUtc: string;
  ExpiresAtUtc: string;
  ResolvedAtUtc?: string | null;
  ClosingWarningSentAtUtc?: string | null;
  MetadataJson?: string | null;
}

export interface OuterRimSector {
  OuterRimSectorID: number;
  RegionID: number;
  GalaxyID: number;
  LocalSectorNumber: number;
  Col: number;
  Row: number;
  SectorName: string;
  SectorType: number;
  NavHaz: number;
  HazardType?: string | null;
  HazardSeverity: number;
  HasRuins: boolean;
  HasDerelict: boolean;
  HasOutpost: boolean;
  SurveyTier: number;
}

export interface OuterRimGateway {
  GatewayID: number;
  RegionID: number;
  GalaxyID: number;
  CoreSectorNumber: number;
  EntryLocalSectorNumber: number;
  GatewayType: string;
  StabilityPct: number;
  GatewayStabilityHours: number;
  IsActive: boolean;
  PassageCount: number;
  CreatedAtUtc: string;
  ExpiresAtUtc: string;
}

export interface OuterRimSurvey {
  SurveyID: number;
  GalaxyID: number;
  RegionID: number;
  LocalSectorNumber: number;
  PlayerID: number;
  SurveyTier: number;
  SurveyedAtUtc: string;
}

export interface OuterRimMapWarp {
  FromSector: number;
  ToSector: number;
  IsOneWay: boolean;
}

export interface OuterRimMapData {
  sectors: OuterRimSector[];
  warps: OuterRimMapWarp[];
}

export interface ResearchProject {
  ProjectID: number;
  Category: string;
  ProjectKey: string;
  Title: string;
  Description: string;
  UnlockKey: string;
  IsCorporationProject: boolean;
  IsGalaxyWide: boolean;
}

export interface CommanderResearchProgress {
  ProgressID: number;
  PlayerID: number;
  GalaxyID: number;
  ProjectID: number;
  Status: string;
  CompletedAtUtc?: string | null;
}

export interface ResearchProjectRequirement {
  RequirementID: number;
  ProjectID: number;
  RequirementType: string;
  TargetAmount: number;
  TargetEntityKey?: string | null;
  ParametersJson?: string | null;
}

export interface CommanderResearchRequirementProgress {
  ProgressReqID: number;
  GalaxyID: number;
  PlayerID: number;
  RequirementID: number;
  CurrentAmount: number;
  IsSatisfied: boolean;
  LastUpdatedAtUtc: string;
}
