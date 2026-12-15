import { create } from 'zustand';
import { sectorumApi } from '../api/client';
import { useSessionStore, usePlayerStore, useSectorStore } from './stores';
import { useNoticeStore } from './noticeStore';
import { parseJsonPayload } from '../api/protocol';
import { parseShipOwnershipApproval } from '../models';
import type { AccountLogoStatus, Corporation, CorporationDirectoryEntry, Planet, Player, ShipOwnershipApproval } from '../models';
import { isFailureResponse, isPositiveIntegerResponse, isSuccessResponse, ProtocolCodes } from '../api/protocolCodes';

interface CorporationState {
  directory: CorporationDirectoryEntry[];
  members: Player[];
  invites: Corporation[];
  planets: Planet[];
  sectorAssets: CorporationSectorAsset[];
  ownershipApprovals: ShipOwnershipApproval[];
  loadingDirectory: boolean;
  loadingMembers: boolean;
  loadingInvites: boolean;
  loadingAssets: boolean;
  directoryError: string | null;
  membersError: string | null;
  invitesError: string | null;
  assetsError: string | null;
  ownershipApprovalsError: string | null;
  loadingOwnershipApprovals: boolean;
  decidingOwnershipApprovalID: number | null;

  loadDirectory: () => Promise<void>;
  loadMembers: () => Promise<void>;
  loadInvites: () => Promise<void>;
  loadAssets: () => Promise<void>;
  loadOwnershipApprovals: () => Promise<void>;
  
  formCorporation: (name: string) => Promise<boolean>;
  sendInvite: (playerName: string) => Promise<boolean>;
  answerInvite: (corporationId: number, accept: boolean) => Promise<boolean>;
  clearInvite: (playerName: string) => Promise<boolean>;
  leaveCorporation: () => Promise<boolean>;
  removeMember: (playerId: number, playerName: string) => Promise<boolean>;
  dissolveCorporation: () => Promise<boolean>;
  electCeo: (newCeoPlayerId: number) => Promise<boolean>;
  decideOwnershipApproval: (approvalID: number, approve: boolean) => Promise<boolean>;
  cancelOwnershipApproval: (approvalID: number) => Promise<boolean>;

  logoStatus: AccountLogoStatus | null;
  logoBlobUrl: string | null;
  loadingLogo: boolean;
  logoError: string | null;
  loadLogoStatus: () => Promise<void>;
  loadUserLogoBlob: () => Promise<void>;
  uploadLogo: (file: File) => Promise<{ success: boolean; message?: string }>;
  applyLogo: () => Promise<boolean>;
  removeLogo: () => Promise<boolean>;
  deleteLogo: () => Promise<boolean>;
  reset: () => void;
}

export interface CorporationSectorAsset {
  sectorItemID: number;
  sectorNumber: number;
  itemKey: string;
  itemCount: number;
  itemData: string;
  owningPlayerName: string;
  owningCorporationName: string;
  deployDate?: string;
}

interface RawCorporationSectorAsset {
  SectorItemID?: number;
  sectorItemID?: number;
  SectorNumber?: number;
  sectorNumber?: number;
  ItemKey?: string;
  itemKey?: string;
  ItemCount?: number;
  itemCount?: number;
  ItemData?: string;
  itemData?: string;
  OwningPlayerName?: string;
  owningPlayerName?: string;
  OwningCorporationName?: string;
  owningCorporationName?: string;
  DeployDate?: string;
  deployDate?: string;
}

export const isCorporationCreationSuccess = (result: string): boolean =>
  isPositiveIntegerResponse(result);

export const useCorporationStore = create<CorporationState>((set, get) => ({
  directory: [],
  members: [],
  invites: [],
  planets: [],
  sectorAssets: [],
  ownershipApprovals: [],
  loadingDirectory: false,
  loadingMembers: false,
  loadingInvites: false,
  loadingAssets: false,
  directoryError: null,
  membersError: null,
  invitesError: null,
  assetsError: null,
  ownershipApprovalsError: null,
  loadingOwnershipApprovals: false,
  decidingOwnershipApprovalID: null,

  loadDirectory: async () => {
    const { sessionGuid } = useSessionStore.getState();
    const { player } = usePlayerStore.getState();
    if (!sessionGuid || !player) return;

    set({ loadingDirectory: true, directoryError: null });
    try {
      const response = await sectorumApi.corporation.getCorporationsList(player.galaxyID, sessionGuid);
      if (isFailureResponse(response)) {
        set({ directoryError: 'Failed to load corporation directory', loadingDirectory: false });
        return;
      }
      const data = parseJsonPayload<CorporationDirectoryEntry[]>(response);
      set({ directory: data || [], loadingDirectory: false });
    } catch {
      set({ directoryError: 'Failed to load corporation directory', loadingDirectory: false });
    }
  },

  loadMembers: async () => {
    const { sessionGuid } = useSessionStore.getState();
    const { player } = usePlayerStore.getState();
    if (!sessionGuid || !player || !player.corporationID) return;

    set({ loadingMembers: true, membersError: null });
    try {
      const response = await sectorumApi.corporation.getCorporationMembers(player.galaxyID, player.corporationID, sessionGuid);
      if (isFailureResponse(response)) {
        set({ membersError: 'Failed to load members', loadingMembers: false });
        return;
      }
      const data = parseJsonPayload<Player[]>(response);
      set({ members: data || [], loadingMembers: false });
    } catch {
      set({ membersError: 'Failed to load members', loadingMembers: false });
    }
  },

  loadInvites: async () => {
    const { sessionGuid } = useSessionStore.getState();
    const { player } = usePlayerStore.getState();
    if (!sessionGuid || !player) return;

    set({ loadingInvites: true, invitesError: null });
    try {
      const response = await sectorumApi.corporation.getPlayerShareholderInvites(player.galaxyID, sessionGuid);
      if (isFailureResponse(response)) {
        set({ invitesError: 'Failed to load invites', loadingInvites: false });
        return;
      }
      const data = parseJsonPayload<Corporation[]>(response);
      set({ invites: data || [], loadingInvites: false });
    } catch {
      set({ invitesError: 'Failed to load invites', loadingInvites: false });
    }
  },

  loadAssets: async () => {
    const { sessionGuid } = useSessionStore.getState();
    const { player } = usePlayerStore.getState();
    if (!sessionGuid || !player || !player.corporationID) return;

    set({ loadingAssets: true, assetsError: null });
    try {
      const [planetResponse, assetResponse] = await Promise.all([
        sectorumApi.corporation.getCorporationPlanets(player.galaxyID, player.corporationID, sessionGuid),
        sectorumApi.corporation.getCorporationSectorAssets(player.galaxyID, player.corporationID, sessionGuid),
      ]);
      if (isFailureResponse(planetResponse) || isFailureResponse(assetResponse)) {
        set({ assetsError: 'Failed to load corporate assets', loadingAssets: false });
        return;
      }
      const planets = parseJsonPayload<Planet[]>(planetResponse) || [];
      const rawAssets = parseJsonPayload<RawCorporationSectorAsset[]>(assetResponse) || [];
      const sectorAssets = rawAssets.map((asset) => ({
        sectorItemID: Number(asset.SectorItemID ?? asset.sectorItemID ?? 0),
        sectorNumber: Number(asset.SectorNumber ?? asset.sectorNumber ?? 0),
        itemKey: String(asset.ItemKey ?? asset.itemKey ?? ''),
        itemCount: Number(asset.ItemCount ?? asset.itemCount ?? 0),
        itemData: String(asset.ItemData ?? asset.itemData ?? ''),
        owningPlayerName: String(asset.OwningPlayerName ?? asset.owningPlayerName ?? ''),
        owningCorporationName: String(asset.OwningCorporationName ?? asset.owningCorporationName ?? ''),
        deployDate: asset.DeployDate ?? asset.deployDate,
      }));
      set({ planets, sectorAssets, loadingAssets: false });
    } catch {
      set({ assetsError: 'Failed to load corporate assets', loadingAssets: false });
    }
  },

  loadOwnershipApprovals: async () => {
    const { sessionGuid } = useSessionStore.getState();
    const { player } = usePlayerStore.getState();
    if (!sessionGuid || !player || !player.corporationID) {
      set({ ownershipApprovals: [], loadingOwnershipApprovals: false });
      return;
    }

    set({ loadingOwnershipApprovals: true, ownershipApprovalsError: null });
    try {
      const response = await sectorumApi.corporation.getShipOwnershipApprovals(player.galaxyID, sessionGuid);
      if (isFailureResponse(response)) {
        set({ ownershipApprovalsError: 'Failed to load ship ownership approvals', loadingOwnershipApprovals: false });
        return;
      }
      const data = parseJsonPayload<unknown[]>(response);
      set({
        ownershipApprovals: Array.isArray(data) ? data.map(parseShipOwnershipApproval) : [],
        loadingOwnershipApprovals: false,
      });
    } catch {
      set({ ownershipApprovalsError: 'Failed to load ship ownership approvals', loadingOwnershipApprovals: false });
    }
  },

  formCorporation: async (name: string) => {
    const { sessionGuid } = useSessionStore.getState();
    const { player } = usePlayerStore.getState();
    if (!sessionGuid || !player) return false;

    try {
      const result = await sectorumApi.corporation.formCorporation(player.galaxyID, name, sessionGuid);
      if (isCorporationCreationSuccess(result)) {
        useNoticeStore.getState().addNotice({
          type: 'success',
          title: 'CORPORATION FORMED',
          message: `${name} was registered successfully for 100 credits.`,
        });
        await usePlayerStore.getState().load(player.galaxyID);
        useSectorStore.getState().load(player.galaxyID, player.currentSectorNumber); // Own asset visuals may update
        return true;
      } else {
        const message = result === ProtocolCodes.NAME_ALREADY_USED
          ? 'That corporation name is already used in this galaxy.'
          : result === ProtocolCodes.FAILURE && player.corporationID > 0
            ? 'You are already a member of a corporation.'
            : result === ProtocolCodes.FAILURE && player.ships[String(player.currentShipID)]?.credits < 100
              ? 'Forming a corporation requires 100 ship credits.'
              : 'The server rejected the corporation registration.';
        useNoticeStore.getState().addNotice({
          type: 'danger',
          title: 'CORPORATION NOT FORMED',
          message,
          raw: result,
        });
        return false;
      }
    } catch {
      useNoticeStore.getState().addNotice({ type: 'danger', message: 'Failed to form corporation.' });
      return false;
    }
  },

  sendInvite: async (playerName: string) => {
    const { sessionGuid } = useSessionStore.getState();
    const { player } = usePlayerStore.getState();
    if (!sessionGuid || !player || !player.corporationID) return false;

    try {
      const result = await sectorumApi.corporation.sendShareholderInvite(player.galaxyID, player.corporationID, playerName, sessionGuid);
      if (isSuccessResponse(result)) {
        useNoticeStore.getState().addNotice({ type: 'success', message: `Invite sent to ${playerName}.` });
        return true;
      } else {
        useNoticeStore.getState().addNotice({ type: 'danger', message: 'Failed to send invite. Player may not exist or is already in a corporation.' });
        return false;
      }
    } catch {
      useNoticeStore.getState().addNotice({ type: 'danger', message: 'Failed to send invite.' });
      return false;
    }
  },

  answerInvite: async (corporationId: number, accept: boolean) => {
    const { sessionGuid } = useSessionStore.getState();
    const { player } = usePlayerStore.getState();
    if (!sessionGuid || !player) return false;

    try {
      const result = await sectorumApi.corporation.answerShareholderInvite(player.galaxyID, corporationId, accept, sessionGuid);
      if (isSuccessResponse(result)) {
        if (accept) {
          useNoticeStore.getState().addNotice({ type: 'success', message: 'Joined corporation successfully.' });
          await usePlayerStore.getState().load(player.galaxyID);
          useSectorStore.getState().load(player.galaxyID, player.currentSectorNumber);
        } else {
          useNoticeStore.getState().addNotice({ type: 'info', message: 'Invitation declined.' });
        }
        await get().loadInvites();
        return true;
      } else {
        useNoticeStore.getState().addNotice({ type: 'danger', message: 'Failed to answer invitation.' });
        return false;
      }
    } catch {
      useNoticeStore.getState().addNotice({ type: 'danger', message: 'Error answering invitation.' });
      return false;
    }
  },

  clearInvite: async (playerName: string) => {
    const { sessionGuid } = useSessionStore.getState();
    const { player } = usePlayerStore.getState();
    if (!sessionGuid || !player || !player.corporationID) return false;

    try {
      const result = await sectorumApi.corporation.clearShareholderInvite(player.galaxyID, player.corporationID, playerName, sessionGuid);
      if (isSuccessResponse(result)) {
        useNoticeStore.getState().addNotice({ type: 'info', message: `Invitation to ${playerName} cleared.` });
        return true;
      } else {
        useNoticeStore.getState().addNotice({ type: 'danger', message: 'Failed to clear invitation.' });
        return false;
      }
    } catch {
      useNoticeStore.getState().addNotice({ type: 'danger', message: 'Error clearing invitation.' });
      return false;
    }
  },

  leaveCorporation: async () => {
    const { sessionGuid } = useSessionStore.getState();
    const { player } = usePlayerStore.getState();
    if (!sessionGuid || !player || !player.corporationID) return false;

    try {
      const result = await sectorumApi.corporation.leaveCorporation(player.galaxyID, player.corporationID, player.playerID, sessionGuid);
      if (isSuccessResponse(result)) {
        useNoticeStore.getState().addNotice({ type: 'info', message: 'You have left the corporation.' });
        await usePlayerStore.getState().load(player.galaxyID);
        useSectorStore.getState().load(player.galaxyID, player.currentSectorNumber);
        set({ members: [] });
        return true;
      } else {
        useNoticeStore.getState().addNotice({ type: 'danger', message: 'Failed to leave corporation.' });
        return false;
      }
    } catch {
      useNoticeStore.getState().addNotice({ type: 'danger', message: 'Error leaving corporation.' });
      return false;
    }
  },

  removeMember: async (playerId: number, playerName: string) => {
    const { sessionGuid } = useSessionStore.getState();
    const { player } = usePlayerStore.getState();
    if (!sessionGuid || !player || !player.corporationID || playerId === player.playerID) return false;

    try {
      const result = await sectorumApi.corporation.leaveCorporation(
        player.galaxyID,
        player.corporationID,
        playerId,
        sessionGuid,
      );
      if (isSuccessResponse(result)) {
        set((state) => ({ members: state.members.filter((member) => member.playerID !== playerId) }));
        useNoticeStore.getState().addNotice({
          type: 'success',
          title: 'MEMBER REMOVED',
          message: `${playerName} was expelled from the corporation.`,
        });
        return true;
      }
      useNoticeStore.getState().addNotice({
        type: 'danger',
        title: 'EXPULSION FAILED',
        message: 'Only the corporation CEO can remove another member.',
        raw: result,
      });
      return false;
    } catch {
      useNoticeStore.getState().addNotice({ type: 'danger', message: `Failed to remove ${playerName}.` });
      return false;
    }
  },

  dissolveCorporation: async () => {
    const { sessionGuid } = useSessionStore.getState();
    const { player } = usePlayerStore.getState();
    if (!sessionGuid || !player || !player.corporationID) return false;

    try {
      const result = await sectorumApi.corporation.dissolveCorporation(player.galaxyID, player.corporationID, sessionGuid);
      if (isSuccessResponse(result)) {
        useNoticeStore.getState().addNotice({ type: 'warning', message: 'Corporation dissolved.' });
        await usePlayerStore.getState().load(player.galaxyID);
        useSectorStore.getState().load(player.galaxyID, player.currentSectorNumber);
        set({ members: [] });
        return true;
      } else {
        useNoticeStore.getState().addNotice({ type: 'danger', message: 'Failed to dissolve corporation.' });
        return false;
      }
    } catch {
      useNoticeStore.getState().addNotice({ type: 'danger', message: 'Error dissolving corporation.' });
      return false;
    }
  },

  electCeo: async (newCeoPlayerId: number) => {
    const { sessionGuid } = useSessionStore.getState();
    const { player } = usePlayerStore.getState();
    if (!sessionGuid || !player || !player.corporationID) return false;

    try {
      const result = await sectorumApi.corporation.electNewCeo(player.galaxyID, player.corporationID, newCeoPlayerId, sessionGuid);
      if (isSuccessResponse(result)) {
        useNoticeStore.getState().addNotice({ type: 'success', message: 'Leadership transferred successfully.' });
        await usePlayerStore.getState().load(player.galaxyID);
        get().loadMembers();
        return true;
      } else {
        useNoticeStore.getState().addNotice({ type: 'danger', message: 'Failed to transfer leadership.' });
        return false;
      }
    } catch {
      useNoticeStore.getState().addNotice({ type: 'danger', message: 'Error transferring leadership.' });
      return false;
    }
  },

  decideOwnershipApproval: async (approvalID: number, approve: boolean) => {
    const { sessionGuid } = useSessionStore.getState();
    const { player } = usePlayerStore.getState();
    if (!sessionGuid || !player || !player.corporationID || approvalID <= 0) return false;

    set({ decidingOwnershipApprovalID: approvalID });
    try {
      const result = await sectorumApi.corporation.decideShipOwnershipApproval(
        player.galaxyID,
        approvalID,
        approve,
        sessionGuid,
      );
      if (isSuccessResponse(result)) {
        useNoticeStore.getState().addNotice({
          type: approve ? 'success' : 'info',
          title: approve ? 'OWNERSHIP APPROVED' : 'OWNERSHIP REJECTED',
          message: approve
            ? 'The member may return to the ship and retry boarding.'
            : 'The ownership request was rejected.',
        });
        await get().loadOwnershipApprovals();
        return true;
      }

      const message = result === ProtocolCodes.SHIP_OWNERSHIP_APPROVAL_EXPIRED
        ? 'That request has expired.'
        : result === ProtocolCodes.SHIP_OWNERSHIP_APPROVAL_ALREADY_DECIDED
          ? 'That request has already been handled.'
          : 'The server rejected this ownership decision.';
      useNoticeStore.getState().addNotice({ type: 'danger', message, raw: result });
      await get().loadOwnershipApprovals();
      return false;
    } catch {
      useNoticeStore.getState().addNotice({ type: 'danger', message: 'Failed to update ownership approval.' });
      return false;
    } finally {
      set({ decidingOwnershipApprovalID: null });
    }
  },

  cancelOwnershipApproval: async (approvalID: number) => {
    const { sessionGuid } = useSessionStore.getState();
    const { player } = usePlayerStore.getState();
    if (!sessionGuid || !player || !player.corporationID || approvalID <= 0) return false;

    set({ decidingOwnershipApprovalID: approvalID });
    try {
      const result = await sectorumApi.corporation.cancelShipOwnershipApproval(player.galaxyID, approvalID, sessionGuid);
      if (isSuccessResponse(result)) {
        useNoticeStore.getState().addNotice({ type: 'info', message: 'Ownership request cancelled.' });
        await get().loadOwnershipApprovals();
        return true;
      }
      useNoticeStore.getState().addNotice({
        type: 'danger',
        message: result === ProtocolCodes.SHIP_OWNERSHIP_APPROVAL_ALREADY_DECIDED
          ? 'That request has already been handled.'
          : 'The server rejected the cancellation.',
        raw: result,
      });
      await get().loadOwnershipApprovals();
      return false;
    } catch {
      useNoticeStore.getState().addNotice({ type: 'danger', message: 'Failed to cancel ownership request.' });
      return false;
    } finally {
      set({ decidingOwnershipApprovalID: null });
    }
  },

  logoStatus: null,
  logoBlobUrl: null,
  loadingLogo: false,
  logoError: null,

  loadLogoStatus: async () => {
    const player = usePlayerStore.getState().player;
    const sessionGuid = useSessionStore.getState().sessionGuid;
    if (!player || !sessionGuid) return;

    const previousUrl = get().logoBlobUrl;
    if (previousUrl) URL.revokeObjectURL(previousUrl);
    set({ loadingLogo: true, logoError: null, logoStatus: null, logoBlobUrl: null });
    try {
      const status = await sectorumApi.corporation.getAccountLogoStatus(player.galaxyID, player.playerID, sessionGuid);
      const currentPlayer = usePlayerStore.getState().player;
      if (!currentPlayer || currentPlayer.galaxyID !== player.galaxyID || currentPlayer.playerID !== player.playerID) {
        set({ loadingLogo: false });
        return;
      }
      set({ logoStatus: status, loadingLogo: false });
      if (status.fileStatus === 'Stored') {
        const prevUrl = get().logoBlobUrl;
        if (prevUrl) URL.revokeObjectURL(prevUrl);
        set({ logoBlobUrl: null });
        void get().loadUserLogoBlob();
      } else {
        const prevUrl = get().logoBlobUrl;
        if (prevUrl) URL.revokeObjectURL(prevUrl);
        set({ logoBlobUrl: null });
      }
    } catch (e: any) {
      const currentPlayer = usePlayerStore.getState().player;
      if (currentPlayer?.galaxyID === player.galaxyID && currentPlayer.playerID === player.playerID) {
        set({ loadingLogo: false, logoError: e?.message || 'Failed to load logo status.' });
      }
    }
  },

  loadUserLogoBlob: async () => {
    const player = usePlayerStore.getState().player;
    const sessionGuid = useSessionStore.getState().sessionGuid;
    if (!player || !sessionGuid) return;

    try {
      const blob = await sectorumApi.corporation.getUserLogoBlob(player.galaxyID, sessionGuid);
      const currentPlayer = usePlayerStore.getState().player;
      if (!currentPlayer || currentPlayer.galaxyID !== player.galaxyID || currentPlayer.playerID !== player.playerID) return;
      const prevUrl = get().logoBlobUrl;
      if (prevUrl) URL.revokeObjectURL(prevUrl);
      if (blob) {
        const url = URL.createObjectURL(blob);
        set({ logoBlobUrl: url });
      } else {
        set({ logoBlobUrl: null });
      }
    } catch {
      const currentPlayer = usePlayerStore.getState().player;
      if (currentPlayer?.galaxyID === player.galaxyID && currentPlayer.playerID === player.playerID) {
        const prevUrl = get().logoBlobUrl;
        if (prevUrl) URL.revokeObjectURL(prevUrl);
        set({ logoBlobUrl: null });
      }
    }
  },

  uploadLogo: async (file: File) => {
    const player = usePlayerStore.getState().player;
    const sessionGuid = useSessionStore.getState().sessionGuid;
    if (!player || !sessionGuid) return { success: false, message: 'Not logged in.' };

    set({ loadingLogo: true, logoError: null });
    try {
      const res = await sectorumApi.corporation.uploadLogo(file, player.galaxyID, sessionGuid);
      if (res.success) {
        useNoticeStore.getState().addNotice({
          type: 'info',
          message: res.moderationStatus === 'Approved'
            ? 'Logo uploaded and automatically approved!'
            : 'Logo uploaded successfully and submitted for moderator approval.',
        });
        await get().loadLogoStatus();
        return { success: true };
      } else {
        const errorMsg = res.message || 'Logo upload failed.';
        set({ logoError: errorMsg });
        useNoticeStore.getState().addNotice({ type: 'danger', message: errorMsg });
        return { success: false, message: errorMsg };
      }
    } catch (e: any) {
      const errorMsg = e?.message || 'Logo upload failed.';
      set({ logoError: errorMsg });
      useNoticeStore.getState().addNotice({ type: 'danger', message: errorMsg });
      return { success: false, message: errorMsg };
    } finally {
      set({ loadingLogo: false });
    }
  },

  applyLogo: async () => {
    const player = usePlayerStore.getState().player;
    const sessionGuid = useSessionStore.getState().sessionGuid;
    if (!player || !sessionGuid || !player.corporationID) return false;

    set({ loadingLogo: true });
    try {
      const result = await sectorumApi.corporation.applyLogoToCorporation(player.galaxyID, player.corporationID, sessionGuid);
      if (isSuccessResponse(result)) {
        useNoticeStore.getState().addNotice({ type: 'info', message: 'Custom logo applied to corporation!' });
        await usePlayerStore.getState().load(player.galaxyID);
        await get().loadDirectory();
        await get().loadLogoStatus();
        return true;
      }
      useNoticeStore.getState().addNotice({ type: 'danger', message: 'Failed to apply custom logo.' });
      return false;
    } catch {
      useNoticeStore.getState().addNotice({ type: 'danger', message: 'Failed to apply custom logo.' });
      return false;
    } finally {
      set({ loadingLogo: false });
    }
  },

  removeLogo: async () => {
    const player = usePlayerStore.getState().player;
    const sessionGuid = useSessionStore.getState().sessionGuid;
    if (!player || !sessionGuid || !player.corporationID) return false;

    set({ loadingLogo: true });
    try {
      const result = await sectorumApi.corporation.removeLogoFromCorporation(player.galaxyID, player.corporationID, sessionGuid);
      if (isSuccessResponse(result)) {
        useNoticeStore.getState().addNotice({ type: 'info', message: 'Custom logo removed from corporation.' });
        await usePlayerStore.getState().load(player.galaxyID);
        await get().loadDirectory();
        await get().loadLogoStatus();
        return true;
      }
      useNoticeStore.getState().addNotice({ type: 'danger', message: 'Failed to remove custom logo.' });
      return false;
    } catch {
      useNoticeStore.getState().addNotice({ type: 'danger', message: 'Failed to remove custom logo.' });
      return false;
    } finally {
      set({ loadingLogo: false });
    }
  },

  deleteLogo: async () => {
    const player = usePlayerStore.getState().player;
    const sessionGuid = useSessionStore.getState().sessionGuid;
    if (!player || !sessionGuid) return false;

    set({ loadingLogo: true });
    try {
      const result = await sectorumApi.corporation.deleteAccountLogo(player.galaxyID, player.playerID, sessionGuid);
      if (isSuccessResponse(result)) {
        const prevUrl = get().logoBlobUrl;
        if (prevUrl) URL.revokeObjectURL(prevUrl);
        set({ logoBlobUrl: null });
        useNoticeStore.getState().addNotice({ type: 'info', message: 'Logo deleted.' });
        await usePlayerStore.getState().load(player.galaxyID);
        await get().loadDirectory();
        await get().loadLogoStatus();
        return true;
      }
      useNoticeStore.getState().addNotice({ type: 'danger', message: 'Failed to delete logo.' });
      return false;
    } catch {
      useNoticeStore.getState().addNotice({ type: 'danger', message: 'Failed to delete logo.' });
      return false;
    } finally {
      set({ loadingLogo: false });
    }
  },

  reset: () => {
    const prevUrl = get().logoBlobUrl;
    if (prevUrl) URL.revokeObjectURL(prevUrl);
    set({
      directory: [],
      members: [],
      invites: [],
      planets: [],
      sectorAssets: [],
      ownershipApprovals: [],
      loadingDirectory: false,
      loadingMembers: false,
      loadingInvites: false,
      loadingAssets: false,
      directoryError: null,
      membersError: null,
      invitesError: null,
      assetsError: null,
      ownershipApprovalsError: null,
      loadingOwnershipApprovals: false,
      decidingOwnershipApprovalID: null,
      logoStatus: null,
      logoBlobUrl: null,
      loadingLogo: false,
      logoError: null,
    });
  },
}));
