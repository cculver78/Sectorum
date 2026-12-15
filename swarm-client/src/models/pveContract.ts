/**
 * PvE Contract models — mirrors the C# PveContract and PveContractObjective
 * classes serialised by PveContractService.GetContractData().
 */

export interface PveContractObjective {
  objectiveID: number;
  contractID: number;
  objectiveType: string;   // 'PirateKill' | 'AlienKill' | 'ObjectiveCleared'
  targetID: number;
  targetName: string;
  targetSectorNumber: number;
  requiredAmount: number;
  currentAmount: number;
}

export interface PveContract {
  contractID: number;
  galaxyID: number;
  portID: number;
  issuingPortName: string;
  issuingSectorNumber: number;
  playerID: number | null;
  contractTitle: string;
  contractDescription: string;
  rewardCredits: number;
  rewardXP: number;
  state: string;           // 'Offered' | 'Accepted' | 'Completed' | 'Claimed' | 'Cancelled'
  generatedDate: string;
  acceptedDate: string | null;
  expiryDate: string;
  objectives: PveContractObjective[];
}

export interface PveContractBoardData {
  available: PveContract[];
  active: PveContract[];
}

export function parsePveContractBoardData(raw: unknown): PveContractBoardData {
  if (!raw || typeof raw !== 'object') return { available: [], active: [] };
  const data = raw as Record<string, unknown>;
  return {
    available: Array.isArray(data.available) ? data.available.map(parsePveContract) : [],
    active: Array.isArray(data.active) ? data.active.map(parsePveContract) : [],
  };
}

function parsePveContract(raw: unknown): PveContract {
  const d = (raw ?? {}) as Record<string, unknown>;
  return {
    contractID: Number(d.contractID ?? 0),
    galaxyID: Number(d.galaxyID ?? 0),
    portID: Number(d.portID ?? 0),
    issuingPortName: String(d.issuingPortName ?? ''),
    issuingSectorNumber: Number(d.issuingSectorNumber ?? 0),
    playerID: d.playerID != null ? Number(d.playerID) : null,
    contractTitle: String(d.contractTitle ?? ''),
    contractDescription: String(d.contractDescription ?? ''),
    rewardCredits: Number(d.rewardCredits ?? 0),
    rewardXP: Number(d.rewardXP ?? 0),
    state: String(d.state ?? ''),
    generatedDate: String(d.generatedDate ?? ''),
    acceptedDate: d.acceptedDate != null ? String(d.acceptedDate) : null,
    expiryDate: String(d.expiryDate ?? ''),
    objectives: Array.isArray(d.objectives) ? d.objectives.map(parsePveContractObjective) : [],
  };
}

function parsePveContractObjective(raw: unknown): PveContractObjective {
  const d = (raw ?? {}) as Record<string, unknown>;
  return {
    objectiveID: Number(d.objectiveID ?? 0),
    contractID: Number(d.contractID ?? 0),
    objectiveType: String(d.objectiveType ?? ''),
    targetID: Number(d.targetID ?? 0),
    targetName: String(d.targetName ?? ''),
    targetSectorNumber: Number(d.targetSectorNumber ?? 0),
    requiredAmount: Number(d.requiredAmount ?? 0),
    currentAmount: Number(d.currentAmount ?? 0),
  };
}
