import { describe, expect, it } from 'vitest';
import { formatEntityKey, formatItemDetails } from '../utils/formatters';
import { getTransferItemPresentation } from '../features/ship/transfer/transferWorkflow';
import type { InventoryItem } from '../models';

describe('INV-01: Remove redundant "Artifact" prefixes from friendly item names', () => {
  it('formats artifact item keys without leading "Artifact " prefix', () => {
    expect(formatEntityKey('artifactFortunesBeacon')).toBe('Fortunes Beacon');
    expect(formatEntityKey('artifactMerchantsAmulet')).toBe('Merchants Amulet');
    expect(formatEntityKey('artifactNebulaCloak')).toBe('Nebula Cloak');
    expect(formatEntityKey('artifactStellarForge')).toBe('Stellar Forge');
    expect(formatEntityKey('artifactCelestialEyestone')).toBe('Celestial Eyestone');
    expect(formatEntityKey('artifactCelestialCompass')).toBe('Celestial Compass');
    expect(formatEntityKey('artifactGravitySphere')).toBe('Gravity Sphere');
    expect(formatEntityKey('artifactQuantumKey')).toBe('Quantum Key');
    expect(formatEntityKey('artifactSolarMatrix')).toBe('Solar Matrix');
    expect(formatEntityKey('artifactMindMelder')).toBe('Mind Melder');
    expect(formatEntityKey('artifactCosmicResonator')).toBe('Cosmic Resonator');
    expect(formatEntityKey('artifactMimicCrystal')).toBe('Mimic Crystal');
    expect(formatEntityKey('artifactNebularPrism')).toBe('Nebular Prism');
    expect(formatEntityKey('artifactVoltaicStone')).toBe('Voltaic Stone');
  });

  it('strips redundant "Artifact" prefix if already present in raw string or key', () => {
    expect(formatEntityKey('Artifact Fortunes Beacon')).toBe('Fortunes Beacon');
    expect(formatEntityKey('Artifact Nebula Cloak')).toBe('Nebula Cloak');
  });

  it('formats artifact item details without redundant "Artifact" prefix', () => {
    // When item details has no pipe (fallback to key)
    const noDetails = formatItemDetails('artifactFortunesBeacon', '');
    expect(noDetails.name).toBe('Fortunes Beacon');

    // When item details contains "Artifact" prefix in 4-part record
    const prefixed4Part = formatItemDetails(
      'artifactMerchantsAmulet',
      'Artifact Merchants Amulet|An elegant amulet|Power: Bargain|Power Description: Better prices',
    );
    expect(prefixed4Part.name).toBe('Merchants Amulet');

    // When item details contains clean name in 4-part record
    const clean4Part = formatItemDetails(
      'artifactNebulaCloak',
      'Nebula Cloak|A flowing cape|Power: Invisibility|Power Description: Invisible',
    );
    expect(clean4Part.name).toBe('Nebula Cloak');

    // When item details contains "Artifact" prefix in 2-part record
    const prefixed2Part = formatItemDetails(
      'artifactStellarForge',
      'Artifact Stellar Forge|Ancient anvil that repairs broken items',
    );
    expect(prefixed2Part.name).toBe('Stellar Forge');

    // Celestial Eyestone already had clean name
    const eyestone = formatItemDetails(
      'artifactCelestialEyestone',
      'Celestial Eyestone|An ancient alien relic resembling an eye|Power: Foresight|Power Description: Grants visions',
    );
    expect(eyestone.name).toBe('Celestial Eyestone');
  });

  it('removes redundant "Artifact" prefixes in transfer item presentation', () => {
    const item1: InventoryItem = {
      inventoryID: 1,
      itemKey: 'artifactFortunesBeacon',
      itemDetails: '',
      count: 1,
      damagedCount: 0,
      totalCount: 1,
    };
    expect(getTransferItemPresentation(item1).name).toBe('Fortunes Beacon');

    const item2: InventoryItem = {
      inventoryID: 2,
      itemKey: 'artifactMerchantsAmulet',
      itemDetails: 'Artifact Merchants Amulet|An elegant amulet',
      count: 1,
      damagedCount: 0,
      totalCount: 1,
    };
    expect(getTransferItemPresentation(item2).name).toBe('Merchants Amulet');

    const item3: InventoryItem = {
      inventoryID: 3,
      itemKey: 'artifactNebulaCloak',
      itemDetails: 'Artifact Nebula Cloak|A flowing cape|Power: Invisibility|Power Description: Cloak',
      count: 1,
      damagedCount: 0,
      totalCount: 1,
    };
    expect(getTransferItemPresentation(item3).name).toBe('Nebula Cloak');

    const item4: InventoryItem = {
      inventoryID: 4,
      itemKey: 'artifactStellarForge',
      itemDetails: '',
      count: 1,
      damagedCount: 0,
      totalCount: 1,
    };
    expect(getTransferItemPresentation(item4).name).toBe('Stellar Forge');

    const item5: InventoryItem = {
      inventoryID: 5,
      itemKey: 'artifactCelestialEyestone',
      itemDetails: 'Celestial Eyestone|An ancient alien relic|Power: Foresight|Power Description: Vision',
      count: 1,
      damagedCount: 0,
      totalCount: 1,
    };
    expect(getTransferItemPresentation(item5).name).toBe('Celestial Eyestone');
  });
});

describe('INV-02: Display crew as Role (Name)', () => {
  it('formats crew names as Role (Name) in formatItemDetails', () => {
    const captain = formatItemDetails(
      'crewCaptain',
      'Chip Drip|An engineer who developed microprocessors|eebeeb',
    );
    expect(captain.name).toBe('Captain (Chip Drip)');
    expect(captain.species).toBe('Eebeeb');
    expect(captain.description).toBe('An engineer who developed microprocessors');

    const helmsman = formatItemDetails(
      'crewHelmsman',
      'Chromix Luxstrand|A textile artist famous for luminescent threads|zephyr',
    );
    expect(helmsman.name).toBe('Helmsman (Chromix Luxstrand)');
    expect(helmsman.species).toBe('Zephyr');

    const importerExporter = formatItemDetails(
      'crewImporterExporter',
      'Clearbrow Son of Translucentfore|A forensic scientist specializing in transparent evidence|veloix',
    );
    expect(importerExporter.name).toBe('Importer Exporter (Clearbrow Son of Translucentfore)');
    expect(importerExporter.species).toBe('Veloix');
  });

  it('falls back to Role when crew name is identical to role or empty', () => {
    const sameName = formatItemDetails('crewNavigator', 'Navigator|Charts visited sectors|terran');
    expect(sameName.name).toBe('Navigator');

    const noDetails = formatItemDetails('crewChiefEngineer', '');
    expect(noDetails.name).toBe('Chief Engineer');
  });

  it('formats crew names as Role (Name) in getTransferItemPresentation', () => {
    const captainItem: InventoryItem = {
      inventoryID: 10,
      itemKey: 'crewCaptain',
      itemDetails: 'Chip Drip|An engineer who developed microprocessors|eebeeb',
      count: 1,
      damagedCount: 0,
      totalCount: 1,
    };
    expect(getTransferItemPresentation(captainItem).name).toBe('Captain (Chip Drip)');

    const helmsmanItem: InventoryItem = {
      inventoryID: 11,
      itemKey: 'crewHelmsman',
      itemDetails: 'Chromix Luxstrand|A textile artist|zephyr',
      count: 1,
      damagedCount: 0,
      totalCount: 1,
    };
    expect(getTransferItemPresentation(helmsmanItem).name).toBe('Helmsman (Chromix Luxstrand)');
  });
});
