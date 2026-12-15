import type { PortSummary } from '../../../models';

export type SpecialFacilityType =
  | 'stardock'
  | 'class-0'
  | 'void-market'
  | 'repo-depot'
  | 'artifact-exchange'
  | null;

export interface PortFacilities {
  hasCommodities: boolean;
  hasUpgrades: boolean;
  hasShipyard: boolean;
  hasRepairs: boolean;
  hasEquipment: boolean;
  hasVoidMarket: boolean;
  hasRepoDepot: boolean;
  hasArtifactExchange: boolean;
  hasBank: boolean;
  hasCasino: boolean;
  hasPolice: boolean;
  hasTavern: boolean;
  isSpecialPort: boolean;
  specialFacility: SpecialFacilityType;
}

/**
 * Presentation-only helper to determine available UI features based on portType.
 * Server validation remains the final eligibility engine.
 */
export function getPortFacilities(port: PortSummary): PortFacilities {
  const type = port.portType;
  
  // Standard Port (1)
  if (type === 1) {
    return {
      hasCommodities: true,
      hasUpgrades: false,
      hasShipyard: false,
      hasRepairs: false,
      hasEquipment: false,
      hasVoidMarket: false,
      hasRepoDepot: false,
      hasArtifactExchange: false,
      hasBank: false,
      hasCasino: false,
      hasPolice: false,
      hasTavern: false,
      isSpecialPort: false,
      specialFacility: null,
    };
  }

  // Class 0 (2)
  if (type === 2) {
    return {
      hasCommodities: false,
      hasUpgrades: true,
      hasShipyard: false,
      hasRepairs: false,
      hasEquipment: false,
      hasVoidMarket: false,
      hasRepoDepot: false,
      hasArtifactExchange: false,
      hasBank: false,
      hasCasino: false,
      hasPolice: false,
      hasTavern: false,
      isSpecialPort: true,
      specialFacility: 'class-0',
    };
  }

  // Stardock (3)
  if (type === 3) {
    return {
      hasCommodities: false,
      hasUpgrades: true,
      hasShipyard: true,
      hasRepairs: true,
      hasEquipment: true,
      hasVoidMarket: false,
      hasRepoDepot: false,
      hasArtifactExchange: false,
      hasBank: true,
      hasCasino: true,
      hasPolice: true,
      hasTavern: true,
      isSpecialPort: true,
      specialFacility: 'stardock',
    };
  }

  // Repo Depot (4)
  if (type === 4) {
    return {
      hasCommodities: false,
      hasUpgrades: false,
      hasShipyard: false,
      hasRepairs: false,
      hasEquipment: false,
      hasVoidMarket: false,
      hasRepoDepot: true,
      hasArtifactExchange: false,
      hasBank: false,
      hasCasino: false,
      hasPolice: false,
      hasTavern: false,
      isSpecialPort: true,
      specialFacility: 'repo-depot',
    };
  }

  // Artifact Exchange (5)
  if (type === 5) {
    return {
      hasCommodities: false,
      hasUpgrades: false,
      hasShipyard: false,
      hasRepairs: false,
      hasEquipment: false,
      hasVoidMarket: false,
      hasRepoDepot: false,
      hasArtifactExchange: true,
      hasBank: false,
      hasCasino: false,
      hasPolice: false,
      hasTavern: false,
      isSpecialPort: true,
      specialFacility: 'artifact-exchange',
    };
  }

  // Void Market (6)
  if (type === 6) {
    return {
      hasCommodities: false,
      hasUpgrades: false,
      hasShipyard: false,
      hasRepairs: false,
      hasEquipment: false,
      hasVoidMarket: true,
      hasRepoDepot: false,
      hasArtifactExchange: false,
      hasBank: false,
      hasCasino: false,
      hasPolice: false,
      hasTavern: false,
      isSpecialPort: true,
      specialFacility: 'void-market',
    };
  }

  // Other and unknown ports
  return {
    hasCommodities: false,
    hasUpgrades: false,
    hasShipyard: false,
    hasRepairs: false,
    hasEquipment: false,
    hasVoidMarket: false,
    hasRepoDepot: false,
    hasArtifactExchange: false,
    hasBank: false,
    hasCasino: false,
    hasPolice: false,
    hasTavern: false,
    isSpecialPort: false,
    specialFacility: null,
  };
}
