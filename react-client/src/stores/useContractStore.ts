import { create } from 'zustand';
import { sectorumApi, SectorumApiError } from '../api/client';
import { ProtocolCodes } from '../api/protocolCodes';
import { generateEconomicRequestId, type PveContract, type PveContractBoardData } from '../models';
import { useNoticeStore } from '../state/noticeStore';
import { usePlayerStore, useSessionStore, useGalaxyStore } from '../state/stores';

interface ContractState {
  available: PveContract[];
  active: PveContract[];
  loading: boolean;
  mutating: boolean;
  error: string | null;

  loadContracts: () => Promise<void>;
  acceptContract: (contractId: number) => Promise<boolean>;
  claimContract: (contractId: number) => Promise<boolean>;
  cancelContract: (contractId: number) => Promise<boolean>;
  reset: () => void;
}

export const useContractStore = create<ContractState>((set, get) => ({
  available: [],
  active: [],
  loading: false,
  mutating: false,
  error: null,

  async loadContracts() {
    if (get().loading) return;

    const session = useSessionStore.getState();
    const galaxyId = useGalaxyStore.getState().activeGalaxyId;
    const player = usePlayerStore.getState().player;
    if (!session.sessionGuid || !galaxyId || !player) return;

    const ship = player.ships[String(player.currentShipID)];
    if (!ship || ship.currentPortID <= 0) return;

    set({ loading: true, error: null });
    try {
      const data: PveContractBoardData = await sectorumApi.port.pveContractGetData(
        galaxyId,
        ship.shipID,
        ship.currentPortID,
        session.sessionGuid,
      );
      set({ available: data.available, active: data.active, loading: false });
    } catch (err) {
      if (err instanceof SectorumApiError && err.code === ProtocolCodes.SESSION_EXPIRED) {
        useSessionStore.getState().handleExpired();
      }
      set({
        error: err instanceof Error ? err.message : 'Failed to load contract board.',
        loading: false,
      });
    }
  },

  async acceptContract(contractId: number) {
    if (get().mutating) return false;

    const session = useSessionStore.getState();
    const galaxyId = useGalaxyStore.getState().activeGalaxyId;
    const player = usePlayerStore.getState().player;
    if (!session.sessionGuid || !galaxyId || !player) return false;

    const ship = player.ships[String(player.currentShipID)];
    if (!ship) return false;

    set({ mutating: true });
    try {
      const requestId = generateEconomicRequestId();
      const result = await sectorumApi.port.pveContractAccept(
        galaxyId,
        ship.shipID,
        contractId,
        session.sessionGuid,
        requestId,
      );

      if (result === 'LIMIT_REACHED') {
        useNoticeStore.getState().addNotice({
          type: 'warning',
          title: 'CONTRACT LIMIT',
          message: 'You have reached the maximum number of active contracts (5).',
        });
        set({ mutating: false });
        return false;
      }

      if (result === 'DUPLICATE_OBJECTIVE') {
        useNoticeStore.getState().addNotice({
          type: 'warning',
          title: 'DUPLICATE OBJECTIVE',
          message: 'You already have an active contract with the same objective.',
        });
        set({ mutating: false });
        return false;
      }

      if (result !== ProtocolCodes.SUCCESS) {
        useNoticeStore.getState().addNotice({
          type: 'danger',
          title: 'CONTRACT FAILED',
          message: 'Could not accept this contract.',
        });
        set({ mutating: false });
        return false;
      }

      useNoticeStore.getState().addNotice({
        type: 'success',
        title: 'CONTRACT ACCEPTED',
        message: 'Contract has been added to your active missions.',
      });

      set({ mutating: false });
      await get().loadContracts();
      return true;
    } catch (err) {
      if (err instanceof SectorumApiError && err.code === ProtocolCodes.SESSION_EXPIRED) {
        useSessionStore.getState().handleExpired();
      }
      set({ mutating: false });
      return false;
    }
  },

  async claimContract(contractId: number) {
    if (get().mutating) return false;

    const session = useSessionStore.getState();
    const galaxyId = useGalaxyStore.getState().activeGalaxyId;
    const player = usePlayerStore.getState().player;
    if (!session.sessionGuid || !galaxyId || !player) return false;

    const ship = player.ships[String(player.currentShipID)];
    if (!ship) return false;

    set({ mutating: true });
    try {
      const requestId = generateEconomicRequestId();
      const result = await sectorumApi.port.pveContractClaim(
        galaxyId,
        ship.shipID,
        contractId,
        session.sessionGuid,
        requestId,
      );

      if (result === ProtocolCodes.RETURN_TO_ISSUING_PORT) {
        useNoticeStore.getState().addNotice({
          type: 'warning',
          title: 'WRONG PORT',
          message: 'You must return to the issuing port to claim this contract reward.',
        });
        set({ mutating: false });
        return false;
      }

      if (result !== ProtocolCodes.SUCCESS) {
        useNoticeStore.getState().addNotice({
          type: 'danger',
          title: 'CLAIM FAILED',
          message: 'Could not claim contract reward.',
        });
        set({ mutating: false });
        return false;
      }

      useNoticeStore.getState().addNotice({
        type: 'success',
        title: 'CONTRACT CLAIMED',
        message: 'Contract reward has been credited to your account.',
      });

      set({ mutating: false });
      // Reload contracts and player to reflect updated credits/XP
      await Promise.all([
        get().loadContracts(),
        usePlayerStore.getState().load(galaxyId),
      ]);
      return true;
    } catch (err) {
      if (err instanceof SectorumApiError && err.code === ProtocolCodes.SESSION_EXPIRED) {
        useSessionStore.getState().handleExpired();
      }
      set({ mutating: false });
      return false;
    }
  },

  async cancelContract(contractId: number) {
    if (get().mutating) return false;

    const session = useSessionStore.getState();
    const galaxyId = useGalaxyStore.getState().activeGalaxyId;
    const player = usePlayerStore.getState().player;
    if (!session.sessionGuid || !galaxyId || !player) return false;

    const ship = player.ships[String(player.currentShipID)];
    if (!ship) return false;

    set({ mutating: true });
    try {
      const requestId = generateEconomicRequestId();
      const result = await sectorumApi.port.pveContractCancel(
        galaxyId,
        ship.shipID,
        contractId,
        session.sessionGuid,
        requestId,
      );

      if (result === ProtocolCodes.RETURN_TO_ISSUING_PORT) {
        useNoticeStore.getState().addNotice({
          type: 'warning',
          title: 'WRONG PORT',
          message: 'You must return to the issuing port to cancel this contract.',
        });
        set({ mutating: false });
        return false;
      }

      if (result !== ProtocolCodes.SUCCESS) {
        useNoticeStore.getState().addNotice({
          type: 'danger',
          title: 'CANCEL FAILED',
          message: 'Could not cancel this contract.',
        });
        set({ mutating: false });
        return false;
      }

      useNoticeStore.getState().addNotice({
        type: 'info',
        title: 'CONTRACT CANCELLED',
        message: 'Contract has been removed from your active missions.',
      });

      set({ mutating: false });
      await get().loadContracts();
      return true;
    } catch (err) {
      if (err instanceof SectorumApiError && err.code === ProtocolCodes.SESSION_EXPIRED) {
        useSessionStore.getState().handleExpired();
      }
      set({ mutating: false });
      return false;
    }
  },

  reset() {
    set({ available: [], active: [], loading: false, mutating: false, error: null });
  },
}));
