import { create } from 'zustand';
import { sectorumApi, SectorumApiError } from '../api/client';
import { ProtocolCodes } from '../api/protocolCodes';
import { generateEconomicRequestId, parsePortTradeQuote, type Player, type PortTradeQuote, type ShipClass } from '../models';
import { useNoticeStore } from './noticeStore';
import { usePlayerStore, useSectorStore, useSessionStore, useGalaxyStore } from './stores';

interface PortState {
  docking: boolean;
  landedDockingPrompt: boolean;
  undocking: boolean;
  activeCommodity: 'fuel' | 'organics' | 'equipment' | 'hold' | 'shield' | 'fighter' | null;
  tradeDirection: 'BUY' | 'SELL';
  tradeQuantity: number;
  quoteLoading: boolean;
  quote: PortTradeQuote | null;
  quoteError: string;
  submittingTrade: boolean;

  dock: () => Promise<boolean>;
  clearLandedDockingPrompt: () => void;
  disembark: () => Promise<boolean>;
  setActiveCommodity: (commodity: 'fuel' | 'organics' | 'equipment' | 'hold' | 'shield' | 'fighter' | null, direction?: 'BUY' | 'SELL') => void;
  setTradeQuantity: (qty: number) => void;
  fetchQuote: (qty: number) => Promise<void>;
  submitTrade: () => Promise<boolean>;
  buyInventoryItem: (itemKey: string, amount: number) => Promise<boolean>;
  hireMercenary: (itemKey: string, mercenaryName: string, price: number) => Promise<boolean>;
  sellInventoryItem: (inventoryId: number, itemName: string, amount: number, unitPrice: number) => Promise<boolean>;

  buyingShip: boolean;
  sellingShip: boolean;
  repairingShip: boolean;

  buyShip: (shipClassKey: string, withTradeIn: boolean, newShipName: string, transferItems: boolean) => Promise<boolean>;
  sellShip: (shipIdToSell: number) => Promise<boolean>;
  repairShip: (shipIdToRepair: number) => Promise<boolean>;

  reset: () => void;
}

export function isShipPurchaseSuccess(result: string): boolean {
  if (result === ProtocolCodes.SUCCESS || result === 'SUCCESS') return true;

  try {
    const purchasedShip = JSON.parse(result) as { shipID?: unknown };
    return typeof purchasedShip.shipID === 'number' && purchasedShip.shipID > 0;
  } catch {
    return false;
  }
}

export function qualifiesForPityPulseExplorer(player: Player | null | undefined): boolean {
  if (!player) return false;
  const currentShip = player.ships[String(player.currentShipID)];
  if (!currentShip || currentShip.shipClassKey.toLowerCase() !== 'escapepod') return false;
  return Object.values(player.ships).every((candidate) => (
    candidate.shipID === currentShip.shipID
    || candidate.disabled
    || candidate.currentSectorNumber < 0
  ));
}

export interface ShipPurchasePreflightFailure {
  title: string;
  message: string;
}

export function getShipPurchasePreflightFailure({
  targetKey,
  purchasePrice,
  currentCredits,
  tradeInValue,
  withTradeIn,
  commissioned,
}: {
  targetKey: string;
  purchasePrice: number;
  currentCredits: number;
  tradeInValue: number;
  withTradeIn: boolean;
  commissioned: boolean;
}): ShipPurchasePreflightFailure | null {
  const availableCredits = currentCredits + (withTradeIn ? tradeInValue : 0);
  if (availableCredits < purchasePrice) {
    const tradeInDetail = withTradeIn
      ? ` The trade-in adds $${tradeInValue.toLocaleString()}, for $${availableCredits.toLocaleString()} available.`
      : '';
    return {
      title: 'INSUFFICIENT CREDITS',
      message: `You have $${currentCredits.toLocaleString()}, but this ship costs $${purchasePrice.toLocaleString()}.${tradeInDetail}`,
    };
  }

  if (targetKey.toLowerCase() === 'imperialsovereign' && !commissioned) {
    return {
      title: 'PURCHASE UNAVAILABLE',
      message: 'Only commissioned officers can purchase the Imperial Sovereign. Visit an Imperial Police station to qualify.',
    };
  }

  return null;
}

async function reloadPortState(galaxyId: number, sectorNumber: number): Promise<void> {
  await usePlayerStore.getState().load(galaxyId);
  await useSectorStore.getState().load(galaxyId, sectorNumber);
}

function handlePortActionError(error: unknown, title: string, fallbackMessage: string): void {
  if (error instanceof SectorumApiError && error.code === ProtocolCodes.SESSION_EXPIRED) {
    useSessionStore.getState().handleExpired();
  }
  useNoticeStore.getState().addNotice({
    type: 'danger',
    title,
    message: error instanceof Error ? error.message : fallbackMessage,
  });
}

export const usePortStore = create<PortState>((set, get) => ({
  docking: false,
  landedDockingPrompt: false,
  undocking: false,
  activeCommodity: null,
  tradeDirection: 'BUY',
  tradeQuantity: 0,
  quoteLoading: false,
  quote: null,
  quoteError: '',
  submittingTrade: false,
  buyingShip: false,
  sellingShip: false,
  repairingShip: false,

  clearLandedDockingPrompt: () => set({ landedDockingPrompt: false }),

  buyInventoryItem: async (itemKey, amount) => {
    if (get().submittingTrade) return false;

    const session = useSessionStore.getState();
    const galaxyId = useGalaxyStore.getState().activeGalaxyId;
    const player = usePlayerStore.getState().player;
    const sector = useSectorStore.getState().sector;
    const quantity = Math.max(0, Math.floor(amount));
    if (!session.sessionGuid || !galaxyId || !player || !sector?.port || quantity <= 0) return false;

    const ship = player.ships[String(player.currentShipID)];
    if (!ship || ship.currentPortID !== sector.port.portID) return false;

    set({ submittingTrade: true });
    try {
      const result = await sectorumApi.port.buyInventoryItem(
        galaxyId,
        ship.shipID,
        sector.sectorNumber,
        itemKey,
        quantity,
        session.sessionGuid,
      );
      const inventoryId = Number(result);
      if (Number.isInteger(inventoryId) && inventoryId > 0) {
        await usePlayerStore.getState().load(galaxyId);
        useNoticeStore.getState().addNotice({
          type: 'success',
          title: 'PURCHASE COMPLETE',
          message: `${quantity.toLocaleString()} hardware item${quantity === 1 ? '' : 's'} added to your ship.`,
        });
        return true;
      }

      useNoticeStore.getState().addNotice({
        type: 'danger',
        title: 'PURCHASE FAILED',
        message: result === ProtocolCodes.NOT_ENOUGH_CREDITS
          ? 'Insufficient ship credits for this purchase.'
          : result === 'MAXITEMSREACHED'
            ? 'This ship cannot carry any more of that item.'
            : 'Stardock rejected the hardware purchase.',
        raw: result,
      });
      return false;
    } catch (error) {
      if (error instanceof SectorumApiError && error.code === ProtocolCodes.SESSION_EXPIRED) {
        useSessionStore.getState().handleExpired();
      }
      useNoticeStore.getState().addNotice({
        type: 'danger',
        title: 'PURCHASE ERROR',
        message: error instanceof Error ? error.message : 'Hardware purchase could not be completed.',
      });
      return false;
    } finally {
      set({ submittingTrade: false });
    }
  },

  hireMercenary: async (itemKey, mercenaryName, price) => {
    if (get().submittingTrade) return false;

    const session = useSessionStore.getState();
    const galaxyId = useGalaxyStore.getState().activeGalaxyId;
    const player = usePlayerStore.getState().player;
    const sector = useSectorStore.getState().sector;
    if (!session.sessionGuid || !galaxyId || !player || !sector?.port) return false;

    const ship = player.ships[String(player.currentShipID)];
    if (!ship || ship.currentPortID !== sector.port.portID) return false;
    if (ship.credits < price) {
      useNoticeStore.getState().addNotice({
        type: 'warning',
        title: 'INSUFFICIENT CREDITS',
        message: `${mercenaryName} requires $${price.toLocaleString()}; your ship has $${ship.credits.toLocaleString()}.`,
      });
      return false;
    }

    set({ submittingTrade: true });
    try {
      const result = await sectorumApi.port.buyInventoryItem(
        galaxyId,
        ship.shipID,
        sector.sectorNumber,
        itemKey,
        1,
        session.sessionGuid,
      );
      const inventoryId = Number(result);
      if (Number.isInteger(inventoryId) && inventoryId > 0) {
        await reloadPortState(galaxyId, sector.sectorNumber);
        useNoticeStore.getState().addNotice({
          type: 'success',
          title: 'HIRE SUCCESSFUL',
          message: `${mercenaryName} has joined your crew for $${price.toLocaleString()}.`,
        });
        return true;
      }

      useNoticeStore.getState().addNotice({
        type: 'danger',
        title: 'HIRE FAILED',
        message: result === ProtocolCodes.NOT_ENOUGH_CREDITS
          ? 'Insufficient ship credits for this mercenary.'
          : 'That mercenary is no longer available. You may hire one crew member per day.',
        raw: result,
      });
      return false;
    } catch (error) {
      handlePortActionError(error, 'HIRE ERROR', 'Crew hiring could not be completed.');
      return false;
    } finally {
      set({ submittingTrade: false });
    }
  },

  sellInventoryItem: async (inventoryId, itemName, amount, unitPrice) => {
    if (get().submittingTrade) return false;

    const session = useSessionStore.getState();
    const galaxyId = useGalaxyStore.getState().activeGalaxyId;
    const player = usePlayerStore.getState().player;
    const sector = useSectorStore.getState().sector;
    const quantity = Math.max(0, Math.floor(amount));
    if (!session.sessionGuid || !galaxyId || !player || !sector?.port || inventoryId <= 0 || quantity <= 0) return false;

    const ship = player.ships[String(player.currentShipID)];
    if (!ship || ship.currentPortID !== sector.port.portID) return false;

    set({ submittingTrade: true });
    try {
      const result = await sectorumApi.port.sellInventoryItem(
        galaxyId,
        ship.shipID,
        sector.sectorNumber,
        sector.port.portID,
        inventoryId,
        quantity,
        session.sessionGuid,
        generateEconomicRequestId(),
      );

      if (result === ProtocolCodes.SUCCESS || result === 'SUCCESS') {
        await usePlayerStore.getState().load(galaxyId);
        useNoticeStore.getState().addNotice({
          type: 'success',
          title: 'ITEM SOLD',
          message: `${quantity.toLocaleString()} ${itemName} item${quantity === 1 ? '' : 's'} sold for $${(unitPrice * quantity).toLocaleString()}.`,
        });
        return true;
      }

      useNoticeStore.getState().addNotice({
        type: 'danger',
        title: 'SALE FAILED',
        message: result === ProtocolCodes.INVALID_ITEM
          ? 'That inventory item is no longer available on this ship.'
          : result === ProtocolCodes.INVALID_QUANTITY
            ? 'The requested sale quantity is not available.'
            : 'Stardock rejected the hardware sale.',
        raw: result,
      });
      return false;
    } catch (error) {
      handlePortActionError(error, 'SALE ERROR', 'Hardware sale could not be completed.');
      return false;
    } finally {
      set({ submittingTrade: false });
    }
  },

  buyShip: async (shipClassKey, withTradeIn, newShipName, transferItems) => {
    if (get().buyingShip) return false;
    const session = useSessionStore.getState();
    const galaxyId = useGalaxyStore.getState().activeGalaxyId;
    const player = usePlayerStore.getState().player;
    const sector = useSectorStore.getState().sector;
    if (!session.sessionGuid || !galaxyId || !player || !sector?.port) return false;

    const ship = player.ships[String(player.currentShipID)];
    if (!ship || ship.currentPortID !== sector.port.portID) return false;

    const targetShipClass: ShipClass | undefined = usePlayerStore.getState().shipClasses[shipClassKey.toLowerCase()];
    if (targetShipClass) {
      const currentShipClass = usePlayerStore.getState().shipClasses[ship.shipClassKey.toLowerCase()];
      const tradeInValue = currentShipClass ? Math.floor(currentShipClass.shipBaseCost * 0.5) : 0;
      const isPityPulseExplorer = targetShipClass.key.toLowerCase() === 'pulseexplorer'
        && qualifiesForPityPulseExplorer(player);
      const purchaseFailure = getShipPurchasePreflightFailure({
        targetKey: targetShipClass.key,
        purchasePrice: isPityPulseExplorer ? 0 : targetShipClass.shipBaseCost,
        currentCredits: ship.credits,
        tradeInValue,
        withTradeIn,
        commissioned: Boolean(player.commissioned),
      });

      if (purchaseFailure) {
        useNoticeStore.getState().addNotice({
          type: 'warning',
          title: purchaseFailure.title,
          message: purchaseFailure.message,
        });
        return false;
      }
    }

    set({ buyingShip: true });
    try {
      const result = await sectorumApi.port.buyShip(
        galaxyId,
        ship.shipID,
        sector.sectorNumber,
        shipClassKey,
        withTradeIn,
        newShipName,
        session.sessionGuid,
        transferItems,
      );

      if (isShipPurchaseSuccess(result)) {
        await reloadPortState(galaxyId, sector.sectorNumber);
        useNoticeStore.getState().addNotice({
          type: 'success',
          title: 'SHIP PURCHASE COMPLETE',
          message: withTradeIn
            ? 'Your new vessel is now commanded; the previous hull was traded in.'
            : 'Your new vessel is registered and waiting at the Stardock. Your current ship remains commanded.',
        });
        return true;
      }

      const purchaseFailure = result === ProtocolCodes.NOT_ENOUGH_CREDITS
        ? getShipPurchasePreflightFailure({
          targetKey: targetShipClass?.key || shipClassKey,
          purchasePrice: targetShipClass?.shipBaseCost || 0,
          currentCredits: ship.credits,
          tradeInValue: targetShipClass ? Math.floor((usePlayerStore.getState().shipClasses[ship.shipClassKey.toLowerCase()]?.shipBaseCost || 0) * 0.5) : 0,
          withTradeIn,
          commissioned: Boolean(player.commissioned),
        })
        : null;
      useNoticeStore.getState().addNotice({
        type: purchaseFailure ? 'warning' : 'danger',
        title: purchaseFailure?.title || 'PURCHASE FAILED',
        message: purchaseFailure?.message || 'Shipyard rejected the purchase request.',
        raw: result,
      });
      return false;
    } catch (error) {
      handlePortActionError(error, 'PURCHASE ERROR', 'Purchase transaction failed.');
      return false;
    } finally {
      set({ buyingShip: false });
    }
  },

  sellShip: async (shipIdToSell) => {
    if (get().sellingShip) return false;
    const session = useSessionStore.getState();
    const galaxyId = useGalaxyStore.getState().activeGalaxyId;
    const player = usePlayerStore.getState().player;
    const sector = useSectorStore.getState().sector;
    if (!session.sessionGuid || !galaxyId || !player || !sector?.port) return false;

    set({ sellingShip: true });
    try {
      const result = await sectorumApi.port.sellShip(
        galaxyId,
        shipIdToSell,
        sector.sectorNumber,
        session.sessionGuid,
      );

      if (result === ProtocolCodes.SUCCESS || result === 'SUCCESS') {
        await reloadPortState(galaxyId, sector.sectorNumber);
        useNoticeStore.getState().addNotice({
          type: 'success',
          title: 'SHIP SOLD',
          message: 'Vessel has been sold to the Shipyard.',
        });
        return true;
      }

      useNoticeStore.getState().addNotice({
        type: 'danger',
        title: 'SALE FAILED',
        message: 'Shipyard rejected the sale request.',
        raw: result,
      });
      return false;
    } catch (error) {
      handlePortActionError(error, 'SALE ERROR', 'Sale transaction failed.');
      return false;
    } finally {
      set({ sellingShip: false });
    }
  },

  repairShip: async (shipIdToRepair) => {
    if (get().repairingShip) return false;
    const session = useSessionStore.getState();
    const galaxyId = useGalaxyStore.getState().activeGalaxyId;
    const player = usePlayerStore.getState().player;
    const sector = useSectorStore.getState().sector;
    if (!session.sessionGuid || !galaxyId || !player || !sector?.port) return false;

    set({ repairingShip: true });
    try {
      const result = await sectorumApi.port.repairShip(
        galaxyId,
        shipIdToRepair,
        sector.sectorNumber,
        session.sessionGuid,
      );

      if (result === ProtocolCodes.SUCCESS || result === 'SUCCESS') {
        await reloadPortState(galaxyId, sector.sectorNumber);
        useNoticeStore.getState().addNotice({
          type: 'success',
          title: 'REPAIRS COMPLETE',
          message: 'Vessel operational status restored.',
        });
        return true;
      }

      useNoticeStore.getState().addNotice({
        type: 'danger',
        title: 'REPAIR FAILED',
        message: 'Repair request rejected.',
        raw: result,
      });
      return false;
    } catch (error) {
      handlePortActionError(error, 'REPAIR ERROR', 'Repair transaction failed.');
      return false;
    } finally {
      set({ repairingShip: false });
    }
  },

  dock: async () => {
    if (get().docking) return false;

    const session = useSessionStore.getState();
    const galaxyId = useGalaxyStore.getState().activeGalaxyId;
    const player = usePlayerStore.getState().player;
    const sector = useSectorStore.getState().sector;

    if (!session.sessionGuid || !galaxyId || !player || !sector?.port) return false;
    const ship = player.ships[String(player.currentShipID)];
    if (!ship) return false;

    if (ship.currentPlanetID > 0) {
      set({ landedDockingPrompt: true });
      return false;
    }

    set({ docking: true });

    try {
      const result = await sectorumApi.port.dockShip(
        galaxyId,
        ship.shipID,
        sector.sectorNumber,
        sector.port.portID,
        session.sessionGuid,
      );

      if (result.startsWith('DOCKSUCCESSFUL')) {
        await usePlayerStore.getState().load(galaxyId);

        useNoticeStore.getState().addNotice({
          type: 'success',
          title: 'DOCKING COMPLETE',
          message: `Successfully secured docking clamps at ${sector.port.portName}.`,
          raw: result,
        });

        set({ docking: false });
        return true;
      }

      if (result === ProtocolCodes.PORT_OCCUPIED) {
        useNoticeStore.getState().addNotice({
          type: 'warning',
          title: 'DOCKING REJECTED',
          message: 'Unable to dock: Starport berthing bays are currently occupied.',
          raw: result,
        });
      } else if (result === ProtocolCodes.IN_BATTLE) {
        useNoticeStore.getState().addNotice({
          type: 'danger',
          title: 'DOCKING REJECTED',
          message: 'Your ship is currently in battle. You cannot dock.',
          raw: result,
        });
      } else {
        useNoticeStore.getState().addNotice({
          type: 'danger',
          title: 'DOCKING FAILED',
          message: 'Orbital starport refused docking authorization.',
          raw: result,
        });
      }

      set({ docking: false });
      return false;
    } catch (error) {
      if (error instanceof SectorumApiError && error.code === ProtocolCodes.SESSION_EXPIRED) {
        useSessionStore.getState().handleExpired();
      }
      useNoticeStore.getState().addNotice({
        type: 'danger',
        title: 'DOCKING ERROR',
        message: error instanceof Error ? error.message : 'Docking command could not be completed.',
      });
      set({ docking: false });
      return false;
    }
  },

  async disembark() {
    if (get().undocking) return false;

    const session = useSessionStore.getState();
    const galaxyId = useGalaxyStore.getState().activeGalaxyId;
    const player = usePlayerStore.getState().player;

    if (!session.sessionGuid || !galaxyId || !player) return false;
    const ship = player.ships[String(player.currentShipID)];
    if (!ship || ship.currentPortID === 0) return false;

    set({ undocking: true });

    try {
      const result = await sectorumApi.port.disembarkShip(
        galaxyId,
        ship.shipID,
        player.currentSectorNumber,
        ship.currentPortID,
        session.sessionGuid,
      );

      const cleanResult = result.trim();
      if (cleanResult === ProtocolCodes.DISEMBARK_SUCCESSFUL || cleanResult.startsWith('1') || cleanResult === 'DISEMBARKSUCCESSFUL') {
        await usePlayerStore.getState().load(galaxyId);

        useNoticeStore.getState().addNotice({
          type: 'info',
          title: 'STARPORT CLEARED',
          message: `Disembarked from starport into open sector space.`,
        });

        set({ undocking: false, activeCommodity: null, quote: null });
        return true;
      }

      if (cleanResult === ProtocolCodes.NOT_ENOUGH_TURNS) {
        useNoticeStore.getState().addNotice({
          type: 'warning',
          title: 'DISEMBARK BLOCKED',
          message: 'Not enough turns remaining to clear port moorings.',
          raw: cleanResult,
        });
      } else {
        useNoticeStore.getState().addNotice({
          type: 'danger',
          title: 'DISEMBARK FAILED',
          message: 'Starport control rejected the departure request.',
          raw: cleanResult,
        });
      }

      set({ undocking: false });
      return false;
    } catch (error) {
      if (error instanceof SectorumApiError && error.code === ProtocolCodes.SESSION_EXPIRED) {
        useSessionStore.getState().handleExpired();
      }
      useNoticeStore.getState().addNotice({
        type: 'danger',
        title: 'DISEMBARK ERROR',
        message: error instanceof Error ? error.message : 'Undocking command could not be completed.',
      });
      set({ undocking: false });
      return false;
    }
  },

  setActiveCommodity(commodity, direction = 'BUY') {
    set({
      activeCommodity: commodity,
      tradeDirection: direction,
      tradeQuantity: 0,
      quote: null,
      quoteError: '',
    });
  },

  setTradeQuantity(qty) {
    const validQty = Number.isFinite(qty) ? Math.max(0, Math.floor(qty)) : 0;
    set({ tradeQuantity: validQty, quote: null, quoteError: '', quoteLoading: false });
  },

  async fetchQuote(qty) {
    const session = useSessionStore.getState();
    const galaxyId = useGalaxyStore.getState().activeGalaxyId;
    const player = usePlayerStore.getState().player;
    const sector = useSectorStore.getState().sector;
    const { activeCommodity, tradeDirection } = get();

    if (!session.sessionGuid || !galaxyId || !player || !sector?.port || !activeCommodity || qty <= 0) {
      set({ quoteLoading: false });
      return;
    }

    const ship = player.ships[String(player.currentShipID)];
    if (!ship) {
      set({ quoteLoading: false });
      return;
    }

    set({ quoteLoading: true, quoteError: '' });
    try {
      const response = await sectorumApi.port.getPortTradeQuote(
        galaxyId,
        ship.shipID,
        sector.port.portID,
        sector.sectorNumber,
        activeCommodity,
        qty,
        tradeDirection === 'BUY',
        session.sessionGuid,
      );

      // Ignore a response for a quantity the commander edited while the request was in flight.
      if (get().tradeQuantity !== qty) return;

      const parsedQuote = parsePortTradeQuote(response);

      if (parsedQuote.type === 'ERROR') {
        let errorMessage = 'Authoritative market quote is temporarily unavailable.';
        if (parsedQuote.raw === ProtocolCodes.INSUFFICIENT_ROOM || parsedQuote.raw === 'INSUFFICIENT_ROOM' || parsedQuote.raw === 'MAXITEMSREACHED') {
          errorMessage = 'Ship is already maxed out on this item.';
        } else if (parsedQuote.raw && !parsedQuote.raw.includes('|')) {
          errorMessage = parsedQuote.raw; // Show the raw error code if it's a simple string
        }
        
        set({
          quoteLoading: false,
          quote: null,
          quoteError: errorMessage,
        });
        return;
      }

      set(state => ({
        quoteLoading: false,
        quote: parsedQuote,
        quoteError: '',
        ...(parsedQuote.type === 'REDUCED_QUOTE' && state.tradeQuantity > parsedQuote.maximumQuantity 
          ? { tradeQuantity: parsedQuote.maximumQuantity } 
          : {})
      }));
    } catch (error) {
      if (error instanceof SectorumApiError && error.code === ProtocolCodes.SESSION_EXPIRED) {
        useSessionStore.getState().handleExpired();
      }
      set({
        quoteLoading: false,
        quote: null,
        quoteError: error instanceof Error ? error.message : 'Could not fetch quote.',
      });
    }
  },

  async submitTrade() {
    const { quote, activeCommodity, tradeDirection, tradeQuantity, submittingTrade } = get();
    if (submittingTrade || !quote || !activeCommodity || tradeQuantity <= 0) return false;

    // Quote must match the selected quantity or maximum permitted
    const validConsentQuantity = quote.type === 'FULL_QUOTE' ? tradeQuantity : quote.maximumQuantity;
    if (validConsentQuantity <= 0) return false;

    const session = useSessionStore.getState();
    const galaxyId = useGalaxyStore.getState().activeGalaxyId;
    const player = usePlayerStore.getState().player;
    const sector = useSectorStore.getState().sector;

    if (!session.sessionGuid || !galaxyId || !player || !sector?.port) return false;
    const ship = player.ships[String(player.currentShipID)];
    if (!ship) return false;

    set({ submittingTrade: true });

    try {
      let result = '';
      if (tradeDirection === 'BUY') {
        result = await sectorumApi.port.makeBuyFromPortOffer(
          galaxyId,
          ship.shipID,
          sector.port.portID,
          sector.sectorNumber,
          activeCommodity,
          validConsentQuantity,
          quote.totalPrice,
          session.sessionGuid,
          undefined,
          quote.quoteVersion,
        );
      } else {
        result = await sectorumApi.port.makeSellToPortOffer(
          galaxyId,
          ship.shipID,
          sector.port.portID,
          sector.sectorNumber,
          activeCommodity,
          validConsentQuantity,
          quote.totalPrice,
          session.sessionGuid,
          undefined,
          quote.quoteVersion,
        );
      }

      if (result.startsWith('OFFERACCEPTED')) {
        const parts = result.split('|');
        const settledQty = parts.length > 3 ? Number(parts[3]) || validConsentQuantity : validConsentQuantity;
        const settledTotal = parts.length > 4 ? Number(parts[4]) || quote.totalPrice : quote.totalPrice;

        await usePlayerStore.getState().load(galaxyId);

        useNoticeStore.getState().addNotice({
          type: 'success',
          title: 'TRADE SETTLED',
          message: `${tradeDirection === 'BUY' ? 'Purchased' : 'Sold'} ${settledQty.toLocaleString()} units of ${activeCommodity} for ${settledTotal.toLocaleString()} credits.`,
        });

        set({
          submittingTrade: false,
          activeCommodity: null,
          tradeQuantity: 0,
          quote: null,
          quoteError: '',
        });
        return true;
      }

      if (result.startsWith(ProtocolCodes.PRICE_CHANGED) || result.startsWith(ProtocolCodes.REDUCED_QUOTE)) {
        const refreshedQuote = parsePortTradeQuote(result);
        set({
          submittingTrade: false,
          quote: refreshedQuote,
          tradeQuantity: refreshedQuote.maximumQuantity,
        });
        useNoticeStore.getState().addNotice({
          type: 'warning',
          title: 'MARKET PRICE UPDATED',
          message: 'Market inventory shifted before execution. A refreshed quote is displayed for your consent.',
          raw: result,
        });
        return false;
      }

      if (result === ProtocolCodes.INSUFFICIENT_CREDITS) {
        useNoticeStore.getState().addNotice({
          type: 'danger',
          title: 'TRADE REJECTED',
          message: 'Insufficient ship credits to complete this transaction.',
          raw: result,
        });
      } else if (result === ProtocolCodes.INSUFFICIENT_ROOM) {
        useNoticeStore.getState().addNotice({
          type: 'danger',
          title: 'TRADE REJECTED',
          message: 'Ship cargo holds do not have enough empty capacity.',
          raw: result,
        });
      } else if (result === ProtocolCodes.INSUFFICIENT_PORT_ROOM) {
        useNoticeStore.getState().addNotice({
          type: 'danger',
          title: 'TRADE REJECTED',
          message: 'Port capacity reached for this commodity.',
          raw: result,
        });
      } else {
        useNoticeStore.getState().addNotice({
          type: 'danger',
          title: 'TRADE REJECTED',
          message: 'Commodity offer was rejected by starport economic ledger.',
          raw: result,
        });
      }

      set({ submittingTrade: false });
      return false;
    } catch (error) {
      if (error instanceof SectorumApiError && error.code === ProtocolCodes.SESSION_EXPIRED) {
        useSessionStore.getState().handleExpired();
      }
      set({ submittingTrade: false });
      useNoticeStore.getState().addNotice({
        type: 'danger',
        title: 'TRADE ERROR',
        message: error instanceof Error ? error.message : 'Trade transaction failed.',
      });
      return false;
    }
  },

  reset() {
    set({
      docking: false,
      undocking: false,
      activeCommodity: null,
      tradeDirection: 'BUY',
      tradeQuantity: 0,
      quoteLoading: false,
      quote: null,
      quoteError: '',
      submittingTrade: false,
      buyingShip: false,
      sellingShip: false,
      repairingShip: false,
      landedDockingPrompt: false,
    });
  },
}));
