import { create } from 'zustand';
import { SectorumApi } from '../api/client';
import { usePlayerStore, useSectorStore, useSessionStore } from '../state/stores';
import { useNoticeStore } from '../state/noticeStore';
import { hashPassword } from '../api/crypto';
import { isSuccessResponse, parseShipOwnershipApprovalRequired, ProtocolCodes } from '../api/protocolCodes';

function shipOperationFailure(action: 'BOARDING' | 'TOW', result: string): string {
  const normalized = result.trim().toUpperCase();
  if (normalized === ProtocolCodes.INVALID_PASSWORD) {
    return 'INVALID ACCESS CODE';
  }
  if (normalized === ProtocolCodes.FAILURE || normalized === 'FAILURE' || normalized.startsWith('0|')) {
    return action === 'BOARDING'
      ? 'TARGET MUST BE AN UNPILOTED SHIP IN YOUR CURRENT LOCATION'
      : 'TARGET MUST BE CO-LOCATED AND AVAILABLE FOR TOWING';
  }
  return result;
}

interface ShipOpsState {
  working: boolean;
  boardShip: (api: SectorumApi, shipId: number, passwordToAttempt: string, claimAsCorporate: number) => Promise<boolean>;
  towShip: (api: SectorumApi, shipId: number, password: string) => Promise<boolean>;
  releaseTow: (api: SectorumApi, shipId: number) => Promise<boolean>;
  setShipPassword: (api: SectorumApi, password: string) => Promise<boolean>;
}

export const useShipOpsStore = create<ShipOpsState>((set, get) => ({
  working: false,

  boardShip: async (api, shipId, passwordToAttempt, claimAsCorporate) => {
    if (get().working) return false;
    const { player } = usePlayerStore.getState();
    const { sector } = useSectorStore.getState();
    const { sessionGuid } = useSessionStore.getState();
    if (!player || !sector || !sessionGuid) return false;
    set({ working: true });

    try {
      const ship = sector.ships.find(s => s.shipID === shipId);
      let hashedPassword = '';
      const trimmedPassword = passwordToAttempt.trim();
      if (trimmedPassword && ship) {
        // Ship access codes use the legacy SHA-1(password + owner ID) format.
        hashedPassword = await hashPassword(trimmedPassword, ship.owningPlayerID.toString());
      }

      const result = await api.ship.boardShip(
        player.galaxyID,
        shipId,
        sector.sectorNumber,
        hashedPassword,
        '',
        claimAsCorporate,
        sessionGuid,
      );
      const approvalID = parseShipOwnershipApprovalRequired(result);

      if (isSuccessResponse(result)) {
        useNoticeStore.getState().addNotice({ type: 'info', message: 'BOARDING SUCCESSFUL' });
        // reload
        await Promise.all([
          usePlayerStore.getState().load(player.galaxyID),
          useSectorStore.getState().load(player.galaxyID, sector.sectorNumber)
        ]);
        return true;
      } else if (approvalID !== null) {
        useNoticeStore.getState().addNotice({
          type: 'warning',
          title: 'CEO APPROVAL REQUIRED',
          message: `Ownership request #${approvalID} is waiting in Corporation → Management. Retry boarding after the CEO approves it.`,
          raw: result,
        });
        return false;
      } else {
        useNoticeStore.getState().addNotice({ type: 'info', message: 'BOARDING FAILED: ' + shipOperationFailure('BOARDING', result) });
        return false;
      }
    } catch (e) {
      console.error(e);
      useNoticeStore.getState().addNotice({ type: 'info', message: 'BOARDING ERROR' });
      return false;
    } finally {
      set({ working: false });
    }
  },

  towShip: async (api, shipId, passwordToAttempt) => {
    if (get().working) return false;
    const { player } = usePlayerStore.getState();
    const { sector } = useSectorStore.getState();
    const { sessionGuid } = useSessionStore.getState();
    if (!player || !sector || !sessionGuid) return false;
    set({ working: true });

    try {
      const ship = sector.ships.find(s => s.shipID === shipId);
      let hashedPassword = '';
      const trimmedPassword = passwordToAttempt.trim();
      if (trimmedPassword && ship) {
        hashedPassword = await hashPassword(trimmedPassword, ship.owningPlayerID.toString());
      }

      const result = await api.ship.towShip(player.galaxyID, shipId, sector.sectorNumber, hashedPassword, sessionGuid);
      if (isSuccessResponse(result)) {
        useNoticeStore.getState().addNotice({ type: 'info', message: 'TOW CABLE SECURED' });
        await Promise.all([
          usePlayerStore.getState().load(player.galaxyID),
          useSectorStore.getState().load(player.galaxyID, sector.sectorNumber)
        ]);
        return true;
      } else {
        useNoticeStore.getState().addNotice({ type: 'info', message: 'TOW FAILED: ' + shipOperationFailure('TOW', result) });
        return false;
      }
    } catch (e) {
      console.error(e);
      useNoticeStore.getState().addNotice({ type: 'info', message: 'TOW ERROR' });
      return false;
    } finally {
      set({ working: false });
    }
  },

  releaseTow: async (api, shipId) => {
    if (get().working) return false;
    const { player } = usePlayerStore.getState();
    const { sector } = useSectorStore.getState();
    const { sessionGuid } = useSessionStore.getState();
    if (!player || !sector || !sessionGuid) return false;
    set({ working: true });

    try {
      const result = await api.ship.releaseTow(player.galaxyID, shipId, sessionGuid);
      if (isSuccessResponse(result)) {
        useNoticeStore.getState().addNotice({ type: 'info', message: 'TOW CABLE RELEASED' });
        await Promise.all([
          usePlayerStore.getState().load(player.galaxyID),
          useSectorStore.getState().load(player.galaxyID, sector.sectorNumber)
        ]);
        return true;
      } else {
        useNoticeStore.getState().addNotice({ type: 'info', message: 'RELEASE FAILED: ' + result });
        return false;
      }
    } catch (e) {
      console.error(e);
      return false;
    } finally {
      set({ working: false });
    }
  },

  setShipPassword: async (api, password) => {
    if (get().working) return false;
    const { player } = usePlayerStore.getState();
    const { sessionGuid } = useSessionStore.getState();
    if (!player || !sessionGuid) return false;

    const normalizedPassword = password.trim();
    if (normalizedPassword && normalizedPassword.length > 10) {
      useNoticeStore.getState().addNotice({
        type: 'danger',
        message: 'SHIP PASSWORDS MAY NOT EXCEED 10 CHARACTERS',
      });
      return false;
    }

    set({ working: true });
    try {
      const storedPassword = normalizedPassword
        ? await hashPassword(normalizedPassword, player.playerID.toString())
        : 'CLEAR';
      const result = await api.ship.setShipPassword(
        player.galaxyID,
        player.currentShipID,
        storedPassword,
        sessionGuid,
      );

      if (isSuccessResponse(result)) {
        await usePlayerStore.getState().load(player.galaxyID);
        useNoticeStore.getState().addNotice({
          type: 'success',
          message: normalizedPassword ? 'SHIP PASSWORD UPDATED' : 'SHIP PASSWORD CLEARED',
        });
        return true;
      }

      useNoticeStore.getState().addNotice({
        type: 'danger',
        message: 'UNABLE TO UPDATE SHIP PASSWORD',
      });
      return false;
    } catch (e) {
      console.error(e);
      useNoticeStore.getState().addNotice({
        type: 'danger',
        message: 'SHIP PASSWORD UPDATE FAILED',
      });
      return false;
    } finally {
      set({ working: false });
    }
  }
}));
