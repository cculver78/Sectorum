import { create } from 'zustand';
import { sectorumApi, SectorumApiError } from '../api/client';
import { isPositiveIntegerResponse, ProtocolCodes } from '../api/protocolCodes';
import { hasInventory, type Planet, type PlanetSummary, type Ship } from '../models';
import { useNoticeStore } from './noticeStore';
import { usePlayerStore, useSessionStore, useGalaxyStore, useSectorStore } from './stores';

export interface PlanetLandingWarning {
  planet: PlanetSummary;
  title: string;
  messages: string[];
}

async function ensureCitadelAccess(
  galaxyId: number,
  ship: Ship,
  sectorNumber: number,
  planetId: number,
  sessionGuid: string,
): Promise<boolean> {
  if (ship.inCitadelOnCurrentPlanet) return true;

  const result = await sectorumApi.planet.enterCitadel(
    galaxyId,
    ship.shipID,
    sectorNumber,
    planetId,
    sessionGuid,
  );
  if (result !== ProtocolCodes.SUCCESS) return false;

  usePlayerStore.setState((state) => {
    if (!state.player) return state;
    const currentShip = state.player.ships[String(state.player.currentShipID)];
    if (!currentShip || currentShip.shipID !== ship.shipID) return state;

    return {
      player: {
        ...state.player,
        ships: {
          ...state.player.ships,
          [String(state.player.currentShipID)]: {
            ...currentShip,
            inCitadelOnCurrentPlanet: true,
          },
        },
      },
    };
  });

  return true;
}

interface PlanetState {
  landing: boolean;
  launching: boolean;
  landingWarning: PlanetLandingWarning | null;
  landedPlanet: Planet | null;
  loadingLandedPlanet: boolean;

  checkLandingWarning: (planet: PlanetSummary) => boolean;
  land: (planet: PlanetSummary, bypassWarning?: boolean) => Promise<boolean>;
  launch: () => Promise<boolean>;
  loadLandedPlanet: (planetId: number) => Promise<void>;
  clearLandingWarning: () => void;
  reset: () => void;
  movingColonists: boolean;
  moveColonistsOnPlanet: (from: string, to: string, numberToMove: number) => Promise<boolean>;

  savingClaim: boolean;
  savePlanetClaim: (personal: boolean, corporate: boolean) => Promise<boolean>;

  movingGoods: boolean;
  moveGoodsOnPlanet: (from: string, to: string, numberToMove: number) => Promise<boolean>;
  transferringInventory: boolean;
  transferInventory: (itemKey: string, amount: number, shipSourceMode: boolean, sourceInventoryId: number) => Promise<boolean>;

  togglingFighters: boolean;
  setFighterProductionEnabled: (enabled: boolean) => Promise<boolean>;
  settingMedicalPopulationControl: boolean;
  setMedicalPopulationControlEnabled: (enabled: boolean) => Promise<boolean>;

  unlockedCitadels: Record<number, boolean>;
  unlockCitadel: (planetId: number) => void;
  buildingCitadel: boolean;
  buildOrUpgradeCitadel: () => Promise<string | boolean>;
  rushingCitadel: boolean;
  rushCitadelUpgrade: () => Promise<boolean>;
  validatingPassword: boolean;
  validateCitadelPassword: (password: string) => Promise<boolean>;
  enteringCitadel: boolean;
  enterCitadel: () => Promise<boolean>;

  transferringCredits: boolean;
  transferCredits: (from: string, to: string, amount: number) => Promise<boolean>;
  settingPassword: boolean;
  setCitadelPassword: (password: string) => Promise<boolean>;

  settingIonCannon: boolean;
  setIonCannonMode: (sectorPct: number, groundPct: number) => Promise<boolean>;
  settingCombatComputer: boolean;
  setCombatComputerPct: (pct: number) => Promise<boolean>;


  movingPlanet: boolean;
  movePlanetAndShips: (destinationSector: number) => Promise<boolean>;
  deployingRedMatter: boolean;
  deployRedMatterDevice: (deviceId: number) => Promise<boolean>;
  deactivatingRedMatter: boolean;
  deactivateRedMatterDevice: () => Promise<boolean>;

  refreshAfterMutation: (strategy: 'normal' | 'visible' | 'movement') => Promise<void>;

  updatingTradeAgreement: boolean;
  setTradeAgreementDetails: (
    planetId: number,
    fuelTradePct: number,
    organicsTradePct: number,
    equipmentTradePct: number,
    tradeAgreementActive: boolean,
    fuelBuyWeight: number,
    organicsBuyWeight: number,
    equipmentBuyWeight: number,
    importAllocationIsPercentage?: boolean,
  ) => Promise<boolean>;
}

export const usePlanetStore = create<PlanetState>((set, get) => ({
  landing: false,
  launching: false,
  landingWarning: null,
  landedPlanet: null,
  loadingLandedPlanet: false,
  movingColonists: false,
  savingClaim: false,
  movingGoods: false,
  transferringInventory: false,
  togglingFighters: false,
  settingMedicalPopulationControl: false,
  unlockedCitadels: {},
  buildingCitadel: false,
  rushingCitadel: false,
  validatingPassword: false,
  enteringCitadel: false,
  transferringCredits: false,
  settingPassword: false,
  settingIonCannon: false,
  settingCombatComputer: false,

  movingPlanet: false,
  deployingRedMatter: false,
  deactivatingRedMatter: false,
  updatingTradeAgreement: false,

  async transferInventory(itemKey, amount, shipSourceMode, sourceInventoryId) {
    if (get().transferringInventory || !Number.isInteger(amount) || amount <= 0 || amount > 100) return false;
    const session = useSessionStore.getState();
    const galaxyId = useGalaxyStore.getState().activeGalaxyId;
    const player = usePlayerStore.getState().player;
    if (!session.sessionGuid || !galaxyId || !player) return false;
    const ship = player.ships[String(player.currentShipID)];
    if (!ship || ship.currentPlanetID <= 0) return false;

    set({ transferringInventory: true });
    try {
      const result = await sectorumApi.planet.transferInventoryBetweenShipAndPlanet(
        galaxyId, ship.shipID, ship.currentSectorNumber, ship.currentPlanetID,
        itemKey, amount, shipSourceMode, sourceInventoryId, session.sessionGuid,
      );
      if (isPositiveIntegerResponse(result)) {
        await get().refreshAfterMutation('normal');
        useNoticeStore.getState().addNotice({
          type: 'success',
          title: 'PLANET INVENTORY UPDATED',
          message: `${amount.toLocaleString()} item${amount === 1 ? '' : 's'} transferred successfully.`,
        });
        set({ transferringInventory: false });
        return true;
      }
      useNoticeStore.getState().addNotice({ type: 'danger', title: 'TRANSFER FAILED', message: result, raw: result });
      set({ transferringInventory: false });
      return false;
    } catch (error) {
      useNoticeStore.getState().addNotice({
        type: 'danger', title: 'TRANSFER ERROR',
        message: error instanceof Error ? error.message : 'Planet inventory transfer failed.',
      });
      set({ transferringInventory: false });
      return false;
    }
  },

  checkLandingWarning(planet) {
    const player = usePlayerStore.getState().player;
    if (!player) return false;
    const ship = player.ships[String(player.currentShipID)];
    if (!ship) return false;

    const isTerra = player.currentSectorNumber === 1 && planet.planetName.toUpperCase() === 'TERRA';
    const isAuthorized =
      (planet.owningPlayerID > 0 && planet.owningPlayerID === player.playerID) ||
      (planet.owningCorporationID > 0 && planet.owningCorporationID === player.corporationID);

    if (isTerra || isAuthorized) return false;

    const unowned = planet.owningPlayerID === 0 && planet.owningCorporationID === 0;
    const hostileOwned = !unowned && !isAuthorized;
    const noviceUnowned = unowned && (player.currentLevel < 5 || (ship.landingCount ?? 0) === 0);
    const missingScanner = !hasInventory(ship, 'itemPlanetScanner');

    if (hostileOwned || noviceUnowned || missingScanner) {
      const messages: string[] = [];

      if (hostileOwned) {
        messages.push(
          `${planet.planetName.toUpperCase()} is controlled by ${
            planet.owningPlayerName ? planet.owningPlayerName.toUpperCase() : `CORP #${planet.owningCorporationID}`
          }. Planetary defenses may engage hostile landing craft.`,
        );
      } else {
        messages.push(
          `${planet.planetName.toUpperCase()} is unowned. Unexplored planets may conceal planetary hazards.`,
        );
      }

      if (missingScanner) {
        messages.push(
          'Your ship does not have a Planet Scanner equipped, so planetary defenses cannot be verified prior to touchdown.',
        );
      }

      messages.push('Acknowledge and proceed with touchdown?');

      set({
        landingWarning: {
          planet,
          title: hostileOwned ? 'PLANETARY DEFENSE WARNING' : 'UNEXPLORED PLANET WARNING',
          messages,
        },
      });
      return true;
    }

    return false;
  },

  async land(planet, bypassWarning = false) {
    if (get().landing) return false;

    if (!bypassWarning && get().checkLandingWarning(planet)) {
      return false;
    }

    const session = useSessionStore.getState();
    const galaxyId = useGalaxyStore.getState().activeGalaxyId;
    const player = usePlayerStore.getState().player;

    if (!session.sessionGuid || !galaxyId || !player) return false;
    const ship = player.ships[String(player.currentShipID)];
    if (!ship) return false;

    if (player.turnsLeft < 1) {
      useNoticeStore.getState().addNotice({
        type: 'warning',
        title: 'INSUFFICIENT TURNS',
        message: 'Not enough turns remaining to execute planetary descent.',
      });
      return false;
    }

    set({ landing: true, landingWarning: null });

    try {
      const result = await sectorumApi.planet.landShip(
        galaxyId,
        ship.shipID,
        player.currentSectorNumber,
        planet.planetID,
        session.sessionGuid,
      );

      if (result === ProtocolCodes.NOT_ENOUGH_TURNS) {
        useNoticeStore.getState().addNotice({
          type: 'danger',
          title: 'DESCENT ABORTED',
          message: 'Not enough turns remaining to land.',
          raw: result,
        });
        set({ landing: false });
        return false;
      }

      if (result === ProtocolCodes.IN_BATTLE) {
        useNoticeStore.getState().addNotice({
          type: 'danger',
          title: 'DESCENT ABORTED',
          message: 'Your ship is currently in battle. You cannot land.',
          raw: result,
        });
        set({ landing: false });
        return false;
      }

      if (result === ProtocolCodes.FAILURE) {
        useNoticeStore.getState().addNotice({
          type: 'danger',
          title: 'LANDING FAILED',
          message: 'Planetary descent coordinates rejected.',
          raw: result,
        });
        set({ landing: false });
        return false;
      }

      // Successful touchdown (or landed with report)
      await get().refreshAfterMutation('normal');

      useNoticeStore.getState().addNotice({
        type: 'success',
        title: 'TOUCHDOWN CONFIRMED',
        message: `Vessel secured on surface of ${planet.planetName}.`,
      });

      set({ landing: false });
      return true;
    } catch (error) {
      if (error instanceof SectorumApiError && error.code === ProtocolCodes.SESSION_EXPIRED) {
        useSessionStore.getState().handleExpired();
      }
      set({ landing: false });
      useNoticeStore.getState().addNotice({
        type: 'danger',
        title: 'DESCENT ERROR',
        message: error instanceof Error ? error.message : 'Landing command could not be completed.',
      });
      return false;
    }
  },

  async launch() {
    if (get().launching) return false;

    const session = useSessionStore.getState();
    const galaxyId = useGalaxyStore.getState().activeGalaxyId;
    const player = usePlayerStore.getState().player;

    if (!session.sessionGuid || !galaxyId || !player) return false;
    const ship = player.ships[String(player.currentShipID)];
    if (!ship || ship.currentPlanetID === 0) return false;

    set({ launching: true });

    try {
      const result = await sectorumApi.planet.launchShip(
        galaxyId,
        ship.shipID,
        player.currentSectorNumber,
        ship.currentPlanetID,
        session.sessionGuid,
      );

      if (result === ProtocolCodes.LAUNCH_SUCCESSFUL || result === 'LAUNCHSUCCESSFUL' || result.startsWith('1')) {
        await get().refreshAfterMutation('movement');

        useNoticeStore.getState().addNotice({
          type: 'info',
          title: 'ORBIT ACHIEVED',
          message: 'Atmospheric escape velocity reached. Vessel in sector orbit.',
        });

        set({ launching: false, landedPlanet: null });
        return true;
      }

      if (result === ProtocolCodes.NOT_ENOUGH_TURNS) {
        useNoticeStore.getState().addNotice({
          type: 'warning',
          title: 'LAUNCH ABORTED',
          message: 'Not enough turns remaining to fire orbital thrusters.',
          raw: result,
        });
      } else {
        useNoticeStore.getState().addNotice({
          type: 'danger',
          title: 'LAUNCH FAILED',
          message: 'Orbital ascent sequencing was rejected.',
          raw: result,
        });
      }

      set({ launching: false });
      return false;
    } catch (error) {
      if (error instanceof SectorumApiError && error.code === ProtocolCodes.SESSION_EXPIRED) {
        useSessionStore.getState().handleExpired();
      }
      set({ launching: false });
      useNoticeStore.getState().addNotice({
        type: 'danger',
        title: 'LAUNCH ERROR',
        message: error instanceof Error ? error.message : 'Launch command failed.',
      });
      return false;
    }
  },

  async moveColonistsOnPlanet(from: string, to: string, numberToMove: number) {
    if (get().movingColonists) return false;

    const session = useSessionStore.getState();
    const galaxyId = useGalaxyStore.getState().activeGalaxyId;
    const player = usePlayerStore.getState().player;

    if (!session.sessionGuid || !galaxyId || !player) return false;
    const ship = player.ships[String(player.currentShipID)];
    if (!ship || ship.currentPlanetID === 0) return false;

    set({ movingColonists: true });

    try {
      const result = await sectorumApi.planet.moveColonistsOnPlanet(
        galaxyId,
        ship.shipID,
        player.currentSectorNumber,
        ship.currentPlanetID,
        from,
        to,
        numberToMove,
        session.sessionGuid,
      );

      const numericResult = parseInt(result, 10);
      if (!isNaN(numericResult) && numericResult > 0) {
        await get().refreshAfterMutation('normal');

        useNoticeStore.getState().addNotice({
          type: 'success',
          title: 'TRANSFER COMPLETE',
          message: `Successfully transferred ${numericResult} colonists.`,
        });

        set({ movingColonists: false });
        return true;
      }

      useNoticeStore.getState().addNotice({
        type: 'danger',
        title: 'TRANSFER FAILED',
        message: 'Colonist transfer was rejected.',
        raw: result,
      });

      set({ movingColonists: false });
      return false;
    } catch (error) {
      if (error instanceof SectorumApiError && error.code === ProtocolCodes.SESSION_EXPIRED) {
        useSessionStore.getState().handleExpired();
      }
      set({ movingColonists: false });
      useNoticeStore.getState().addNotice({
        type: 'danger',
        title: 'TRANSFER ERROR',
        message: error instanceof Error ? error.message : 'Transfer command failed.',
      });
      return false;
    }
  },

  async savePlanetClaim(personal: boolean, corporate: boolean) {
    if (get().savingClaim) return false;

    const session = useSessionStore.getState();
    const galaxyId = useGalaxyStore.getState().activeGalaxyId;
    const player = usePlayerStore.getState().player;

    if (!session.sessionGuid || !galaxyId || !player) return false;
    const ship = player.ships[String(player.currentShipID)];
    if (!ship || ship.currentPlanetID === 0) return false;

    set({ savingClaim: true });

    try {
      const result = await sectorumApi.planet.savePlanetClaim(
        galaxyId,
        player.currentSectorNumber,
        ship.currentPlanetID,
        personal,
        corporate,
        session.sessionGuid,
      );

      if (result === ProtocolCodes.SUCCESS || result.startsWith(ProtocolCodes.SUCCESS + '|')) {
        // Reflect the accepted claim immediately. The authoritative reload below
        // will replace this snapshot, but a transient refresh failure must not
        // leave the successful action displayed as unclaimed.
        set((state) => state.landedPlanet ? {
          landedPlanet: {
            ...state.landedPlanet,
            owningPlayerID: personal ? player.playerID : 0,
            owningPlayerName: personal ? player.playerName : '',
            owningCorporationID: corporate ? player.corporationID : 0,
            owningCorporationName: corporate ? player.corporationName : '',
          },
        } : {});

        await get().refreshAfterMutation('visible'); 
        
        const action = (personal || corporate) ? 'Claimed' : 'Abandoned';
        useNoticeStore.getState().addNotice({
          type: 'success',
          title: 'PLANET ADMINISTRATION',
          message: `Successfully ${action.toLowerCase()} planet.`,
        });

        set({ savingClaim: false });
        return true;
      }

      useNoticeStore.getState().addNotice({
        type: 'danger',
        title: 'ADMINISTRATION FAILED',
        message: result && result !== ProtocolCodes.FAILURE && !result.startsWith('0')
          ? result
          : 'Planet claim/abandon was rejected.',
        raw: result,
      });

      set({ savingClaim: false });
      return false;
    } catch (error) {
      if (error instanceof SectorumApiError && error.code === ProtocolCodes.SESSION_EXPIRED) {
        useSessionStore.getState().handleExpired();
      }
      set({ savingClaim: false });
      useNoticeStore.getState().addNotice({
        type: 'danger',
        title: 'ADMINISTRATION ERROR',
        message: error instanceof Error ? error.message : 'Command failed.',
      });
      return false;
    }
  },

  async moveGoodsOnPlanet(from: string, to: string, numberToMove: number) {
    if (get().movingGoods) return false;

    const session = useSessionStore.getState();
    const galaxyId = useGalaxyStore.getState().activeGalaxyId;
    const player = usePlayerStore.getState().player;

    if (!session.sessionGuid || !galaxyId || !player) return false;
    const ship = player.ships[String(player.currentShipID)];
    if (!ship || ship.currentPlanetID === 0) return false;

    set({ movingGoods: true });

    try {
      const result = await sectorumApi.planet.moveGoodsOnPlanet(
        galaxyId,
        ship.shipID,
        player.currentSectorNumber,
        ship.currentPlanetID,
        from,
        to,
        numberToMove,
        session.sessionGuid,
      );

      const numericResult = parseInt(result, 10);
      if (!isNaN(numericResult) && numericResult > 0) {
        await get().refreshAfterMutation('normal');

        useNoticeStore.getState().addNotice({
          type: 'success',
          title: 'TRANSFER COMPLETE',
          message: `Successfully transferred ${numericResult} units.`,
        });

        set({ movingGoods: false });
        return true;
      }

      useNoticeStore.getState().addNotice({
        type: 'danger',
        title: 'TRANSFER FAILED',
        message: 'Commodity transfer was rejected.',
        raw: result,
      });

      set({ movingGoods: false });
      return false;
    } catch (error) {
      if (error instanceof SectorumApiError && error.code === ProtocolCodes.SESSION_EXPIRED) {
        useSessionStore.getState().handleExpired();
      }
      set({ movingGoods: false });
      useNoticeStore.getState().addNotice({
        type: 'danger',
        title: 'TRANSFER ERROR',
        message: error instanceof Error ? error.message : 'Transfer command failed.',
      });
      return false;
    }
  },

  async setFighterProductionEnabled(enabled: boolean) {
    if (get().togglingFighters) return false;

    const session = useSessionStore.getState();
    const galaxyId = useGalaxyStore.getState().activeGalaxyId;
    const player = usePlayerStore.getState().player;

    if (!session.sessionGuid || !galaxyId || !player) return false;
    const ship = player.ships[String(player.currentShipID)];
    if (!ship || ship.currentPlanetID === 0) return false;

    set({ togglingFighters: true });

    try {
      const result = await sectorumApi.planet.setFighterProductionEnabled(
        galaxyId,
        player.currentSectorNumber,
        ship.currentPlanetID,
        enabled,
        session.sessionGuid,
      );

      if (result === ProtocolCodes.SUCCESS) {
        set((state) => state.landedPlanet?.planetID === ship.currentPlanetID
          ? { landedPlanet: { ...state.landedPlanet, fighterProductionEnabled: enabled } }
          : {});
        await get().refreshAfterMutation('normal');

        useNoticeStore.getState().addNotice({
          type: 'success',
          title: 'PRODUCTION UPDATED',
          message: `Fighter production is now ${enabled ? 'enabled' : 'disabled'}.`,
        });

        set({ togglingFighters: false });
        return true;
      }

      useNoticeStore.getState().addNotice({
        type: 'danger',
        title: 'UPDATE FAILED',
        message: 'Command was rejected.',
        raw: result,
      });

      set({ togglingFighters: false });
      return false;
    } catch (error) {
      if (error instanceof SectorumApiError && error.code === ProtocolCodes.SESSION_EXPIRED) {
        useSessionStore.getState().handleExpired();
      }
      set({ togglingFighters: false });
      useNoticeStore.getState().addNotice({
        type: 'danger',
        title: 'UPDATE ERROR',
        message: error instanceof Error ? error.message : 'Command failed.',
      });
      return false;
    }
  },

  unlockCitadel: (planetId: number) => {
    set(state => ({
      unlockedCitadels: { ...state.unlockedCitadels, [planetId]: true }
    }));
  },

  async buildOrUpgradeCitadel() {
    if (get().buildingCitadel) return false;

    const session = useSessionStore.getState();
    const galaxyId = useGalaxyStore.getState().activeGalaxyId;
    const player = usePlayerStore.getState().player;

    if (!session.sessionGuid || !galaxyId || !player) return false;
    const ship = player.ships[String(player.currentShipID)];
    if (!ship || ship.currentPlanetID === 0) return false;

    set({ buildingCitadel: true });

    try {
      const result = await sectorumApi.planet.upgradeCitadel(
        galaxyId,
        player.currentSectorNumber,
        ship.currentPlanetID,
        session.sessionGuid,
      );

      if (result === ProtocolCodes.SUCCESS) {
        await get().refreshAfterMutation('normal');
        useNoticeStore.getState().addNotice({
          type: 'success',
          title: 'CONSTRUCTION INITIATED',
          message: 'Citadel construction/upgrade has begun.',
        });
        set({ buildingCitadel: false });
        return true;
      }

      // Return the raw error to the component to render inline instead of a generic toast
      set({ buildingCitadel: false });
      return result;
    } catch (error) {
      if (error instanceof SectorumApiError && error.code === ProtocolCodes.SESSION_EXPIRED) {
        useSessionStore.getState().handleExpired();
      }
      set({ buildingCitadel: false });
      return false;
    }
  },

  async rushCitadelUpgrade() {
    if (get().rushingCitadel) return false;

    const session = useSessionStore.getState();
    const galaxyId = useGalaxyStore.getState().activeGalaxyId;
    const player = usePlayerStore.getState().player;

    if (!session.sessionGuid || !galaxyId || !player) return false;
    const ship = player.ships[String(player.currentShipID)];
    if (!ship || ship.currentPlanetID === 0) return false;

    set({ rushingCitadel: true });

    try {
      const result = await sectorumApi.planet.rushCitadel(
        galaxyId,
        player.currentSectorNumber,
        ship.currentPlanetID,
        session.sessionGuid,
      );

      if (result === ProtocolCodes.SUCCESS) {
        const targetLevel = (get().landedPlanet?.citadelLevel ?? 0) + 1;
        const rushCosts: Record<number, number> = {
          1: 25_000,
          2: 75_000,
          3: 200_000,
          4: 500_000,
          5: 1_000_000,
          6: 2_500_000,
        };
        const chargedCredits = rushCosts[targetLevel];
        await get().refreshAfterMutation('normal');
        useNoticeStore.getState().addNotice({
          type: 'success',
          title: 'RUSH COMPLETE',
          message: chargedCredits
            ? `Citadel construction advanced by one day. $${chargedCredits.toLocaleString()} deducted from the active ship.`
            : 'Citadel construction advanced by one day and the rush cost was deducted from the active ship.',
        });
        set({ rushingCitadel: false });
        return true;
      }

      useNoticeStore.getState().addNotice({
        type: 'danger',
        title: 'RUSH FAILED',
        message: 'Could not rush Citadel.',
        raw: result,
      });
      set({ rushingCitadel: false });
      return false;
    } catch (error) {
      if (error instanceof SectorumApiError && error.code === ProtocolCodes.SESSION_EXPIRED) {
        useSessionStore.getState().handleExpired();
      }
      set({ rushingCitadel: false });
      return false;
    }
  },

  async enterCitadel() {
    if (get().enteringCitadel) return false;

    const session = useSessionStore.getState();
    const galaxyId = useGalaxyStore.getState().activeGalaxyId;
    const player = usePlayerStore.getState().player;

    if (!session.sessionGuid || !galaxyId || !player) return false;
    const ship = player.ships[String(player.currentShipID)];
    if (!ship || ship.currentPlanetID === 0) return false;

    set({ enteringCitadel: true });

    try {
      const result = await sectorumApi.planet.enterCitadel(
        galaxyId,
        ship.shipID,
        player.currentSectorNumber,
        ship.currentPlanetID,
        session.sessionGuid,
      );

      if (result === ProtocolCodes.SUCCESS) {
        await get().refreshAfterMutation('normal');
        
        // The backend uses [JsonIgnore] on inCitadelOnCurrentPlanet, so we preserve it automatically inside refreshAfterMutation.
        // However, on the initial entry, we must manually set it to true because the previous state was false.
        const playerState = usePlayerStore.getState().player;
        if (playerState) {
          const currentShipId = String(playerState.currentShipID);
          if (playerState.ships[currentShipId]) {
            usePlayerStore.setState((state) => {
              if (!state.player) return state;
              const updatedPlayer = { ...state.player };
              const updatedShip = { ...updatedPlayer.ships[currentShipId] };
              updatedShip.inCitadelOnCurrentPlanet = true;
              updatedPlayer.ships[currentShipId] = updatedShip;
              return { player: updatedPlayer };
            });
          }
        }
        
        set({ enteringCitadel: false });
        return true;
      }

      useNoticeStore.getState().addNotice({
        type: 'danger',
        title: 'ACCESS DENIED',
        message: 'Could not enter the citadel.',
      });

      set({ enteringCitadel: false });
      return false;
    } catch (err) {
      console.error(err);
      set({ enteringCitadel: false });
      return false;
    }
  },

  async transferCredits(from: string, to: string, amount: number) {
    if (get().transferringCredits) return false;
    if (amount <= 0) return false;

    const session = useSessionStore.getState();
    const galaxyId = useGalaxyStore.getState().activeGalaxyId;
    const player = usePlayerStore.getState().player;

    if (!session.sessionGuid || !galaxyId || !player) return false;
    const ship = player.ships[String(player.currentShipID)];
    if (!ship || ship.currentPlanetID === 0) return false;

    const planet = get().landedPlanet;
    const isPlanetOwnerOrCorporationMember = planet && (
      planet.owningPlayerID === player.playerID
      || (planet.owningCorporationID > 0 && planet.owningCorporationID === player.corporationID)
    );
    const hasOpenCitadel = Boolean(planet && !planet.citadelPassword);
    const hasUnlockedCitadel = Boolean(planet && get().unlockedCitadels[planet.planetID]);

    set({ transferringCredits: true });

    try {
      // Citadel presence is a server-side session flag rather than persisted ship
      // data. Re-establish owner access before an economic mutation in case a
      // player refresh rebuilt the cached ship and dropped that temporary flag.
      if (isPlanetOwnerOrCorporationMember || hasOpenCitadel || hasUnlockedCitadel) {
        if (!(await ensureCitadelAccess(galaxyId, ship, player.currentSectorNumber, ship.currentPlanetID, session.sessionGuid))) {
          useNoticeStore.getState().addNotice({
            type: 'danger',
            title: 'TRANSFER FAILED',
            message: 'Citadel access could not be confirmed. Re-enter the Citadel and try again.',
          });
          set({ transferringCredits: false });
          return false;
        }
      }

      const result = await sectorumApi.planet.transferCredits(
        galaxyId,
        ship.shipID,
        player.currentSectorNumber,
        ship.currentPlanetID,
        from,
        to,
        amount,
        session.sessionGuid,
      );

      if (result === 'NOSUPPLY') {
        useNoticeStore.getState().addNotice({
          type: 'danger',
          title: 'TRANSFER FAILED',
          message: 'Not enough credits.',
        });
      } else if (result === ProtocolCodes.INVALID_TRANSFER) {
        useNoticeStore.getState().addNotice({
          type: 'danger',
          title: 'TRANSFER FAILED',
          message: 'Invalid transfer.',
        });
      } else if (isPositiveIntegerResponse(result)) {
        useNoticeStore.getState().addNotice({
          type: 'success',
          title: 'TRANSFER COMPLETE',
          message: `${parseInt(result).toLocaleString()} credits transferred.`,
        });
        await get().refreshAfterMutation('normal');
        set({ transferringCredits: false });
        return true;
      } else {
        useNoticeStore.getState().addNotice({
          type: 'danger',
          title: 'TRANSFER FAILED',
          message: 'The server rejected the treasury transfer. Verify Citadel access and the requested amount.',
          raw: result,
        });
      }

      set({ transferringCredits: false });
      return false;
    } catch (err) {
      console.error(err);
      set({ transferringCredits: false });
      return false;
    }
  },

  async setCitadelPassword(password: string) {
    if (get().settingPassword) return false;

    const session = useSessionStore.getState();
    const galaxyId = useGalaxyStore.getState().activeGalaxyId;
    const player = usePlayerStore.getState().player;

    if (!session.sessionGuid || !galaxyId || !player) return false;
    const ship = player.ships[String(player.currentShipID)];
    if (!ship || ship.currentPlanetID === 0) return false;

    set({ settingPassword: true });

    try {
      const result = await sectorumApi.planet.setCitadelPassword(
        galaxyId,
        ship.shipID,
        player.currentSectorNumber,
        ship.currentPlanetID,
        password,
        session.sessionGuid,
      );

      if (result === ProtocolCodes.SUCCESS) {
        useNoticeStore.getState().addNotice({
          type: 'success',
          title: 'PASSWORD UPDATED',
          message: 'Citadel access code has been updated.',
        });
        set({ settingPassword: false });
        return true;
      }

      useNoticeStore.getState().addNotice({
        type: 'danger',
        title: 'UPDATE FAILED',
        message: 'Could not update citadel password.',
      });

      set({ settingPassword: false });
      return false;
    } catch (err) {
      console.error(err);
      set({ settingPassword: false });
      return false;
    }
  },

  async validateCitadelPassword(password: string) {
    if (get().validatingPassword) return false;

    const session = useSessionStore.getState();
    const galaxyId = useGalaxyStore.getState().activeGalaxyId;
    const player = usePlayerStore.getState().player;

    if (!session.sessionGuid || !galaxyId || !player) return false;
    const ship = player.ships[String(player.currentShipID)];
    if (!ship || ship.currentPlanetID === 0) return false;

    set({ validatingPassword: true });

    try {
      const result = await sectorumApi.planet.validateCitadelPassword(
        galaxyId,
        ship.shipID,
        player.currentSectorNumber,
        ship.currentPlanetID,
        password,
        session.sessionGuid,
      );

      if (result === ProtocolCodes.SUCCESS) {
        get().unlockCitadel(ship.currentPlanetID);
        await get().refreshAfterMutation('normal');
        
        // The backend uses [JsonIgnore] on inCitadelOnCurrentPlanet, so refreshAfterMutation
        // drops the flag. We set it manually here for the UI to reflect it.
        const playerState = usePlayerStore.getState().player;
        if (playerState) {
          const currentShipId = String(playerState.currentShipID);
          if (playerState.ships[currentShipId]) {
            usePlayerStore.setState((state) => {
              if (!state.player) return state;
              const updatedPlayer = { ...state.player };
              const updatedShip = { ...updatedPlayer.ships[currentShipId] };
              updatedShip.inCitadelOnCurrentPlanet = true;
              updatedPlayer.ships[currentShipId] = updatedShip;
              return { player: updatedPlayer };
            });
          }
        }
        
        set({ validatingPassword: false });
        return true;
      }

      useNoticeStore.getState().addNotice({
        type: 'danger',
        title: 'ACCESS DENIED',
        message: 'Incorrect password.',
      });
      set({ validatingPassword: false });
      return false;
    } catch (error) {
      if (error instanceof SectorumApiError && error.code === ProtocolCodes.SESSION_EXPIRED) {
        useSessionStore.getState().handleExpired();
      }
      set({ validatingPassword: false });
      return false;
    }
  },

  async setIonCannonMode(sectorPct: number, groundPct: number) {
    if (get().settingIonCannon) return false;

    const session = useSessionStore.getState();
    const galaxyId = useGalaxyStore.getState().activeGalaxyId;
    const player = usePlayerStore.getState().player;

    if (!session.sessionGuid || !galaxyId || !player) return false;
    const ship = player.ships[String(player.currentShipID)];
    if (!ship || ship.currentPlanetID === 0) return false;

    set({ settingIonCannon: true });

    try {
      if (!(await ensureCitadelAccess(galaxyId, ship, player.currentSectorNumber, ship.currentPlanetID, session.sessionGuid))) {
        useNoticeStore.getState().addNotice({
          type: 'danger',
          title: 'DEFENSE UPDATE FAILED',
          message: 'Citadel access could not be confirmed.',
        });
        set({ settingIonCannon: false });
        return false;
      }

      const result = await sectorumApi.planet.setIonCannonMode(
        galaxyId,
        player.currentSectorNumber,
        ship.currentPlanetID,
        sectorPct,
        groundPct,
        session.sessionGuid,
      );

      if (result === ProtocolCodes.SUCCESS) {
        await get().refreshAfterMutation('normal');
        set({ settingIonCannon: false });
        return true;
      }

      useNoticeStore.getState().addNotice({
        type: 'danger',
        title: 'UPDATE ERROR',
        message: 'Could not update Ion Cannon configuration.',
        raw: result,
      });
      set({ settingIonCannon: false });
      return false;
    } catch (error) {
      if (error instanceof SectorumApiError && error.code === ProtocolCodes.SESSION_EXPIRED) {
        useSessionStore.getState().handleExpired();
      }
      set({ settingIonCannon: false });
      return false;
    }
  },

  async setCombatComputerPct(pct: number) {
    if (get().settingCombatComputer) return false;

    const session = useSessionStore.getState();
    const galaxyId = useGalaxyStore.getState().activeGalaxyId;
    const player = usePlayerStore.getState().player;

    if (!session.sessionGuid || !galaxyId || !player) return false;
    const ship = player.ships[String(player.currentShipID)];
    if (!ship || ship.currentPlanetID === 0) return false;

    set({ settingCombatComputer: true });

    try {
      if (!(await ensureCitadelAccess(galaxyId, ship, player.currentSectorNumber, ship.currentPlanetID, session.sessionGuid))) {
        useNoticeStore.getState().addNotice({
          type: 'danger',
          title: 'DEFENSE UPDATE FAILED',
          message: 'Citadel access could not be confirmed.',
        });
        set({ settingCombatComputer: false });
        return false;
      }

      const result = await sectorumApi.planet.setCombatComputerPct(
        galaxyId,
        player.currentSectorNumber,
        ship.currentPlanetID,
        pct,
        session.sessionGuid,
      );

      if (result === ProtocolCodes.SUCCESS) {
        await get().refreshAfterMutation('normal');
        set({ settingCombatComputer: false });
        return true;
      }

      useNoticeStore.getState().addNotice({
        type: 'danger',
        title: 'UPDATE ERROR',
        message: 'Could not update Combat Computer.',
        raw: result,
      });
      set({ settingCombatComputer: false });
      return false;
    } catch (error) {
      if (error instanceof SectorumApiError && error.code === ProtocolCodes.SESSION_EXPIRED) {
        useSessionStore.getState().handleExpired();
      }
      set({ settingCombatComputer: false });
      return false;
    }
  },



  async movePlanetAndShips(destinationSector: number) {
    if (get().movingPlanet) return false;

    if ((get().landedPlanet?.citadelLevel ?? 0) < 4) {
      useNoticeStore.getState().addNotice({
        type: 'warning',
        title: 'WORM DRIVE UNAVAILABLE',
        message: 'Planetary relocation requires a Level 4 Citadel.',
      });
      return false;
    }

    const session = useSessionStore.getState();
    const galaxyId = useGalaxyStore.getState().activeGalaxyId;
    const player = usePlayerStore.getState().player;

    if (!session.sessionGuid || !galaxyId || !player) return false;
    const ship = player.ships[String(player.currentShipID)];
    if (!ship || ship.currentPlanetID === 0) return false;

    set({ movingPlanet: true });

    try {
      const result = await sectorumApi.planet.movePlanet(
        galaxyId,
        ship.currentPlanetID,
        player.currentSectorNumber,
        destinationSector,
        0, // fuelCost
        0, // turnsNeeded
        session.sessionGuid,
      );

      if (result === ProtocolCodes.SUCCESS) {
        await get().refreshAfterMutation('movement');
        useNoticeStore.getState().addNotice({
          type: 'success',
          title: 'WORM DRIVE ENGAGED',
          message: 'The planet and all landed ships have been moved.',
        });
        set({ movingPlanet: false });
        return true;
      }

      useNoticeStore.getState().addNotice({
        type: 'danger',
        title: 'WORM DRIVE ERROR',
        message: 'Could not move planet.',
        raw: result,
      });
      set({ movingPlanet: false });
      return false;
    } catch (error) {
      if (error instanceof SectorumApiError && error.code === ProtocolCodes.SESSION_EXPIRED) {
        useSessionStore.getState().handleExpired();
      }
      set({ movingPlanet: false });
      return false;
    }
  },

  async deployRedMatterDevice(deviceId: number) {
    if (get().deployingRedMatter) return false;

    const session = useSessionStore.getState();
    const galaxyId = useGalaxyStore.getState().activeGalaxyId;
    const player = usePlayerStore.getState().player;

    if (!session.sessionGuid || !galaxyId || !player) return false;
    const ship = player.ships[String(player.currentShipID)];
    if (!ship || ship.currentPlanetID === 0) return false;

    set({ deployingRedMatter: true });

    try {
      const result = await sectorumApi.planet.deployRedMatter(
        galaxyId,
        ship.shipID,
        player.currentSectorNumber,
        ship.currentPlanetID,
        deviceId,
        session.sessionGuid,
      );

      if (result === ProtocolCodes.SUCCESS || result.includes(':')) {
        // Red matter might return a date string like "2026-08-18 21:00:00" on success
        await get().refreshAfterMutation('normal');
        useNoticeStore.getState().addNotice({
          type: 'success',
          title: 'DEVICE DEPLOYED',
          message: 'Red Matter Device deployed successfully.',
        });
        set({ deployingRedMatter: false });
        return true;
      }

      useNoticeStore.getState().addNotice({
        type: 'danger',
        title: 'DEPLOYMENT ERROR',
        message: 'Could not deploy Red Matter Device.',
        raw: result,
      });
      set({ deployingRedMatter: false });
      return false;
    } catch (error) {
      if (error instanceof SectorumApiError && error.code === ProtocolCodes.SESSION_EXPIRED) {
        useSessionStore.getState().handleExpired();
      }
      set({ deployingRedMatter: false });
      return false;
    }
  },

  async deactivateRedMatterDevice() {
    if (get().deactivatingRedMatter) return false;

    const session = useSessionStore.getState();
    const galaxyId = useGalaxyStore.getState().activeGalaxyId;
    const player = usePlayerStore.getState().player;

    if (!session.sessionGuid || !galaxyId || !player) return false;
    const ship = player.ships[String(player.currentShipID)];
    if (!ship || ship.currentPlanetID === 0) return false;

    set({ deactivatingRedMatter: true });

    try {
      const result = await sectorumApi.planet.deactivateRedMatter(
        galaxyId,
        ship.shipID,
        player.currentSectorNumber,
        ship.currentPlanetID,
        session.sessionGuid,
      );

      if (result === ProtocolCodes.SUCCESS) {
        await get().refreshAfterMutation('normal');
        useNoticeStore.getState().addNotice({
          type: 'success',
          title: 'DEVICE DEACTIVATED',
          message: 'Red Matter Device has been deactivated.',
        });
        set({ deactivatingRedMatter: false });
        return true;
      }

      useNoticeStore.getState().addNotice({
        type: 'danger',
        title: 'DEACTIVATION ERROR',
        message: 'Could not deactivate Red Matter Device.',
        raw: result,
      });
      set({ deactivatingRedMatter: false });
      return false;
    } catch (error) {
      if (error instanceof SectorumApiError && error.code === ProtocolCodes.SESSION_EXPIRED) {
        useSessionStore.getState().handleExpired();
      }
      set({ deactivatingRedMatter: false });
      return false;
    }
  },

  async setTradeAgreementDetails(
    planetId,
    fuelTradePct,
    organicsTradePct,
    equipmentTradePct,
    tradeAgreementActive,
    fuelBuyWeight,
    organicsBuyWeight,
    equipmentBuyWeight,
    importAllocationIsPercentage = false,
  ) {
    if (get().updatingTradeAgreement) return false;
    const session = useSessionStore.getState();
    const galaxyId = useGalaxyStore.getState().activeGalaxyId;
    const player = usePlayerStore.getState().player;
    if (!session.sessionGuid || !galaxyId || !player) return false;
    const ship = player.ships[String(player.currentShipID)];
    if (!ship) return false;

    set({ updatingTradeAgreement: true });
    try {
      const result = await sectorumApi.planet.setTradeAgreementDetails(
        galaxyId,
        ship.shipID,
        ship.currentSectorNumber,
        planetId,
        fuelTradePct,
        organicsTradePct,
        equipmentTradePct,
        tradeAgreementActive,
        fuelBuyWeight,
        organicsBuyWeight,
        equipmentBuyWeight,
        session.sessionGuid,
        importAllocationIsPercentage,
      );

      if (result === ProtocolCodes.SUCCESS) {
        await get().refreshAfterMutation('visible');
        useNoticeStore.getState().addNotice({
          type: 'success',
          title: 'TRADE AGREEMENT UPDATED',
          message: 'Planetary trade agreement settings have been saved.',
        });
        set({ updatingTradeAgreement: false });
        return true;
      }

      useNoticeStore.getState().addNotice({
        type: 'danger',
        title: 'UPDATE FAILED',
        message: 'Could not update trade agreement.',
        raw: result,
      });
      set({ updatingTradeAgreement: false });
      return false;
    } catch (error) {
      if (error instanceof SectorumApiError && error.code === ProtocolCodes.SESSION_EXPIRED) {
        useSessionStore.getState().handleExpired();
      }
      set({ updatingTradeAgreement: false });
      return false;
    }
  },

  async setMedicalPopulationControlEnabled(enabled) {
    if (get().settingMedicalPopulationControl) return false;
    const session = useSessionStore.getState();
    const galaxyId = useGalaxyStore.getState().activeGalaxyId;
    const player = usePlayerStore.getState().player;
    if (!session.sessionGuid || !galaxyId || !player) return false;
    const ship = player.ships[String(player.currentShipID)];
    if (!ship || ship.currentPlanetID <= 0) return false;

    set({ settingMedicalPopulationControl: true });
    try {
      const result = await sectorumApi.planet.setMedicalPopulationControlEnabled(
        galaxyId,
        ship.currentSectorNumber,
        ship.currentPlanetID,
        enabled,
        session.sessionGuid,
      );

      if (result === ProtocolCodes.SUCCESS) {
        await get().refreshAfterMutation('normal');
        useNoticeStore.getState().addNotice({
          type: 'success',
          title: enabled ? 'POPULATION CONTROL ACTIVE' : 'POPULATION CONTROL SUSPENDED',
          message: enabled
            ? 'The Medical Officer effect is active on this planet.'
            : 'The Medical Officer effect is suspended until you reactivate it.',
        });
        set({ settingMedicalPopulationControl: false });
        return true;
      }

      useNoticeStore.getState().addNotice({
        type: 'danger',
        title: 'POPULATION CONTROL UPDATE FAILED',
        message: 'Could not update the Medical Officer setting.',
        raw: result,
      });
      set({ settingMedicalPopulationControl: false });
      return false;
    } catch (error) {
      if (error instanceof SectorumApiError && error.code === ProtocolCodes.SESSION_EXPIRED) {
        useSessionStore.getState().handleExpired();
      }
      set({ settingMedicalPopulationControl: false });
      return false;
    }
  },

  async loadLandedPlanet(planetId) {
    const session = useSessionStore.getState();
    const galaxyId = useGalaxyStore.getState().activeGalaxyId;
    const player = usePlayerStore.getState().player;

    if (!session.sessionGuid || !galaxyId || !player) return;

    set({ loadingLandedPlanet: true });
    try {
      const planet = await sectorumApi.planet.getPlanetFromSector(
        galaxyId,
        player.currentSectorNumber,
        planetId,
        session.sessionGuid,
      );
      set({ landedPlanet: planet, loadingLandedPlanet: false });
    } catch {
      set({ loadingLandedPlanet: false });
    }
  },

  clearLandingWarning() {
    set({ landingWarning: null });
  },

  reset() {
    set({
      landing: false,
      launching: false,
      settingMedicalPopulationControl: false,
      landingWarning: null,
      landedPlanet: null,
      loadingLandedPlanet: false,
      movingColonists: false,
      transferringInventory: false,
      unlockedCitadels: {},
    });
  },

  async refreshAfterMutation(strategy) {
    const session = useSessionStore.getState();
    const galaxyId = useGalaxyStore.getState().activeGalaxyId;
    const playerStore = usePlayerStore.getState();
    const player = playerStore.player;

    if (!session.sessionGuid || !galaxyId || !player) return;

    if (strategy === 'normal') {
      await playerStore.load(galaxyId);
      const updatedPlayer = usePlayerStore.getState().player;
      if (updatedPlayer) {
        const ship = updatedPlayer.ships[String(updatedPlayer.currentShipID)];
        if (ship && ship.currentPlanetID > 0) {
          await get().loadLandedPlanet(ship.currentPlanetID);
        }
      }
    } else if (strategy === 'visible') {
      await playerStore.load(galaxyId);
      const updatedPlayer = usePlayerStore.getState().player;
      if (updatedPlayer) {
        const ship = updatedPlayer.ships[String(updatedPlayer.currentShipID)];
        if (ship && ship.currentPlanetID > 0) {
          await get().loadLandedPlanet(ship.currentPlanetID);
        }
        await useSectorStore.getState().load(galaxyId, updatedPlayer.currentSectorNumber);
      }
    } else if (strategy === 'movement') {
      await playerStore.load(galaxyId);
      const updatedPlayer = usePlayerStore.getState().player;
      if (updatedPlayer) {
        await useSectorStore.getState().load(galaxyId, updatedPlayer.currentSectorNumber);
        const ship = updatedPlayer.ships[String(updatedPlayer.currentShipID)];
        if (ship && ship.currentPlanetID > 0) {
          await get().loadLandedPlanet(ship.currentPlanetID);
        } else {
          set({ landedPlanet: null });
        }
      }
    }
  },
}));
