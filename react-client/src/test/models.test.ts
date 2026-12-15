import { describe, expect, it } from 'vitest';
import { calculatePortValue, currentShipFor, hasInventory, parseGalaxy, parseGalaxyActivity, parsePlayer, parseSector, type PortSummary } from '../models';

describe('Sectorum model parsing', () => {
  it('parses public galaxy and activity data', () => {
    const galaxy = parseGalaxy({
      galaxyID: 29,
      galaxyName: 'Nebulonova',
      age: 44,
      totalPlayers: 26,
      properties: { pvpEnabled: '0' },
    });
    const activity = parseGalaxyActivity({
      galaxyLogID: 103226,
      galaxyName: 'Nebulonova',
      logDate: '2026-08-13T21:09:37.143',
      message: 'Han Dee Solo materializesS__44__E from the quantum realm',
    });

    expect(galaxy.pvpEnabled).toBe(false);
    expect(galaxy.maxPlayers).toBe(500);
    expect(activity.message).toBe('Han Dee Solo materializes, from the quantum realm');
  });

  it('parses admin galaxy metadata and calculates the authoritative port value', () => {
    const galaxy = parseGalaxy({
      seed: 123,
      eliminationMode: 2,
      gameOver: true,
      propertyTypes: { primary: 'turnsPerDay,portUpgradeCost' },
      properties: {
        fuelBasePrice: '24',
        organicsBasePrice: '35',
        equipmentBasePrice: '50',
      },
    });

    expect(galaxy.seed).toBe(123);
    expect(galaxy.eliminationMode).toBe(2);
    expect(galaxy.gameOver).toBe(true);
    expect(galaxy.propertyTypes?.primary).toBe('turnsPerDay,portUpgradeCost');
    const port: PortSummary = {
      portID: 1,
      portName: 'Test Port',
      portType: 1,
      portClassification: 'SBB',
      owningPlayerName: '',
      fuelOnPort: 100,
      organicsOnPort: 200,
      equipmentOnPort: 300,
      creditsOnPort: 400,
      fuelMaxHolds: 10,
      organicsMaxHolds: 20,
      equipmentMaxHolds: 30,
      productivityPct: 10,
    };

    expect(calculatePortValue(port, galaxy)).toBe(10000 + 100 * 24 + 200 * 35 + 300 * 50 + 400 + 10 + 20 + 30 + 350000);
  });

  it('parses legacy nullable values and nested player ships', () => {
    const player = parsePlayer({
      playerID: '7',
      currentShipID: 12,
      locationType: 1, currentSectorNumber: 55,
      corporationID: 9,
      corporation: {
        corporationID: 9,
        owningPlayerID: 7,
        corporationName: 'Test Corp',
      },
      ships: {
        '12': {
          shipID: 12,
          shipName: null,
          owningPlayerIsNpc: true,
          owningPlayerIsAlien: true,
          npcFaction: 2,
          sectorEntryStatus: 20,
          sectorEntryReport: 'BlockedS__33__E',
          inventory: [{ itemKey: 'itemGravityScanner', count: '1' }],
        },
      },
    });

    expect(player.playerID).toBe(7);
    expect(player.corporation?.owningPlayerID).toBe(7);
    expect(player.corporation?.corporationName).toBe('Test Corp');
    expect(currentShipFor(player)?.shipID).toBe(12);
    expect(hasInventory(currentShipFor(player), 'itemGravityScanner')).toBe(true);
    expect(currentShipFor(player)?.owningPlayerIsNpc).toBe(true);
    expect(currentShipFor(player)?.owningPlayerIsAlien).toBe(true);
    expect(currentShipFor(player)?.npcFaction).toBe(2);
    expect(currentShipFor(player)?.sectorEntryStatus).toBe(20);
    expect(currentShipFor(player)?.sectorEntryReport).toBe('Blocked!');
  });

  it('decodes strong-escaped commander names', () => {
    const player = parsePlayer({
      playerID: 8,
      userID: 12,
      galaxyID: 1,
      playerName: 'Jane S__40__EDoeS__41__E',
    });

    expect(player.playerName).toBe('Jane (Doe)');
  });

  it('parses the sector collections used by the beta screen', () => {
    const sector = parseSector({
      sectorID: 1,
      sectorNumber: 55,
      sectorName: 'Sol',
      safeZone: 'true',
      warps: [{ sectorNumberTo: 56 }],
      planets: [{
        planetID: 8,
        planetName: 'Terra',
        owningCorporationID: 42,
        owningCorporationName: 'Spaceballs',
      }],
      sectorItems: [{
        itemKey: 'itemMarkerBeacon',
        itemCount: 2,
        owningPlayerName: 'Alien S__40__EgorgonS__41__E',
        owningCorporationName: 'Spaceballs',
      }],
      ships: [],
      port: null,
      adventureType: 'blackhole',
      navHazExplored: '1',
    });

    expect(sector.sectorNumber).toBe(55);
    expect(sector.safeZone).toBe(true);
    expect(sector.warps[0].sectorNumberTo).toBe(56);
    expect(sector.planets[0].planetName).toBe('Terra');
    expect(sector.planets[0].owningCorporationName).toBe('Spaceballs');
    expect(sector.sectorItems[0].itemCount).toBe(2);
    expect(sector.sectorItems[0].owningPlayerName).toBe('Alien (gorgon)');
    expect(sector.adventureType).toBe('blackhole');
    expect(sector.navHazExplored).toBe(true);
  });

  it('parses PvE contract board data', async () => {
    const { parsePveContractBoardData } = await import('../models');
    const board = parsePveContractBoardData({
      available: [
        {
          contractID: 101,
          galaxyID: 1,
          portID: 5,
          issuingPortName: 'Alpha Base',
          issuingSectorNumber: 12,
          contractTitle: 'Pirate Hunt',
          contractDescription: 'Eliminate 3 pirate vessels.',
          rewardCredits: 50000,
          rewardXP: 500,
          state: 'Offered',
          generatedDate: '2026-08-21T00:00:00Z',
          expiryDate: '2026-08-22T00:00:00Z',
          objectives: [
            {
              objectiveID: 1,
              contractID: 101,
              objectiveType: 'PirateKill',
              targetID: 0,
              targetName: 'Corsair',
              targetSectorNumber: 15,
              requiredAmount: 3,
              currentAmount: 0,
            },
          ],
        },
      ],
      active: [
        {
          contractID: 102,
          galaxyID: 1,
          portID: 5,
          issuingPortName: 'Alpha Base',
          issuingSectorNumber: 12,
          playerID: 7,
          contractTitle: 'Alien Threat',
          contractDescription: 'Defeat 1 hostile alien.',
          rewardCredits: 100000,
          rewardXP: 1000,
          state: 'Accepted',
          generatedDate: '2026-08-21T00:00:00Z',
          acceptedDate: '2026-08-21T01:00:00Z',
          expiryDate: '2026-08-22T00:00:00Z',
          objectives: [
            {
              objectiveID: 2,
              contractID: 102,
              objectiveType: 'AlienKill',
              targetID: 99,
              targetName: 'Grendel Scout',
              targetSectorNumber: 22,
              requiredAmount: 1,
              currentAmount: 1,
            },
          ],
        },
      ],
    });

    expect(board.available).toHaveLength(1);
    expect(board.available[0].contractTitle).toBe('Pirate Hunt');
    expect(board.available[0].rewardCredits).toBe(50000);
    expect(board.available[0].objectives[0].requiredAmount).toBe(3);

    expect(board.active).toHaveLength(1);
    expect(board.active[0].contractTitle).toBe('Alien Threat');
    expect(board.active[0].playerID).toBe(7);
    expect(board.active[0].objectives[0].currentAmount).toBe(1);
  });
});
