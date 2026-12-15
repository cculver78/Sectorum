import { create } from 'zustand';
import { Email, HailMessage, CompactContact, RadioMessage, TavernPost, strongUnescape } from '../models';
import { sectorumApi } from '../api/client';
import { useSessionStore, usePlayerStore } from './stores';
import { parseJsonPayload } from '../api/protocol';
import { useNoticeStore } from './noticeStore';
import { isFailureResponse, ProtocolCodes } from '../api/protocolCodes';

export const HAIL_REPLY_TIMEOUT_MS = 25_000;
export const MAILBOX_POLL_INTERVAL_MS = 30_000;
const MAX_HAIL_MESSAGES_PER_CONTACT = 50;
const MAX_RETAINED_HAIL_CONTACTS = 20;

interface IncomingHail {
  id: string;
  fromShipID: number;
  fromPlayerID: number;
  senderName: string;
  text: string;
  timestamp: number;
}

interface HailRouteResult {
  routed: boolean;
  contactKey?: string;
  wasActive: boolean;
}

let nextHailRequestToken = 0;
const hailReplyTimers = new Map<string, { token: number; timeoutId: ReturnType<typeof setTimeout> }>();
const possibleLateHailReplies = new Map<string, number>();

function cancelHailReplyTimer(contactKey: string, expectedToken?: number): void {
  const pending = hailReplyTimers.get(contactKey);
  if (!pending || (expectedToken !== undefined && pending.token !== expectedToken)) return;
  clearTimeout(pending.timeoutId);
  hailReplyTimers.delete(contactKey);
}

function normalizeContactName(value: string): string {
  return value.trim().replace(/\s+/g, ' ').toLowerCase();
}

export function hailSendFailureMessage(result: string): string {
  switch (result) {
    case ProtocolCodes.AI_HAIL_UNAVAILABLE:
      return 'NPC hail service is currently unavailable.';
    case ProtocolCodes.AI_HAIL_RATE_LIMITED:
      return 'Hail frequency is recharging. Try again shortly.';
    case ProtocolCodes.AI_HAIL_BUSY:
      return 'Subspace network is busy. Try again shortly.';
    default:
      return 'Unable to send hail. Verify the target is still in this sector.';
  }
}

export interface IncomingHailData {
  sourceName: string;
  text: string;
  contactKey: string;
}

export interface CommunicationsState {
  // Mailbox
  emails: Email[];
  unreadCount: number;
  isMailboxStale: boolean;
  isLoadingMailbox: boolean;
  mailMonitorTimeoutId: number | null;
  mailMonitorPrimed: boolean;

  // Active Hails
  activeHailContact: CompactContact | null;
  hailTranscript: HailMessage[];
  hailTranscripts: Record<string, HailMessage[]>;
  hailContacts: Record<string, CompactContact>;
  hailTranscriptOrder: string[];
  waitingForResponse: Record<string, boolean>; // Keyed by shipID
  composeContext: { toPlayerName?: string } | null;
  incomingHailModal: IncomingHailData | null;

  // Subspace Radio
  globalRadioMessages: RadioMessage[];
  privateRadioMessages: RadioMessage[];
  lastChatMessageSeenId: number;
  radioMode: 'global' | 'private';
  selectedPrivateRecipient: { playerId: number; playerName: string } | null;
  isLoadingRadio: boolean;

  // Tavern Wall
  tavernPosts: TavernPost[];
  isLoadingTavern: boolean;
  activeTavernPortId: number | null;

  // Actions - Mail
  markMailboxStale: () => void;
  incrementUnreadCount: () => void;
  loadMailbox: () => Promise<boolean>;
  startMailboxMonitor: () => void;
  stopMailboxMonitor: () => void;
  pollMailbox: () => Promise<void>;
  markEmailRead: (emailId: number) => Promise<void>;
  deleteEmail: (emailId: number) => Promise<void>;
  sendEmail: (toPlayerName: string, subject: string, text: string) => Promise<boolean>;
  openComposer: (context?: { toPlayerName?: string }) => void;
  closeComposer: () => void;

  // Actions - Hail
  openHailContact: (contact: CompactContact, explicitKey?: string) => void;
  closeHailContact: () => void;
  sendHail: (text: string) => Promise<boolean>;
  appendHailMessage: (msg: HailMessage, contactKey?: string, newContact?: CompactContact) => void;
  receiveHailMessage: (hail: IncomingHail) => HailRouteResult;
  clearWaitingForResponse: (shipId: string, expectedToken?: number) => void;
  setIncomingHailModal: (modal: IncomingHailData | null) => void;

  // Actions - Radio
  setRadioMode: (mode: 'global' | 'private') => void;
  setSelectedPrivateRecipient: (recipient: { playerId: number; playerName: string } | null) => void;
  loadRadioMessages: () => Promise<void>;
  sendRadioMessage: (text: string, toPlayerId?: number, toPlayerName?: string) => Promise<boolean>;

  // Actions - Tavern
  loadTavernPosts: (portId: number, source?: number) => Promise<void>;
  postTavernMessage: (portId: number, message: string, source?: number) => Promise<boolean>;
  deleteTavernMessage: (messageId: number) => Promise<boolean>;

  reset: () => void;
}

export const useCommunicationsStore = create<CommunicationsState>((set, get) => ({
  emails: [],
  unreadCount: 0,
  isMailboxStale: true,
  isLoadingMailbox: false,
  mailMonitorTimeoutId: null,
  mailMonitorPrimed: false,

  composeContext: null,
  incomingHailModal: null,
  activeHailContact: null,
  hailTranscript: [],
  hailTranscripts: {},
  hailContacts: {},
  hailTranscriptOrder: [],
  waitingForResponse: {},

  setIncomingHailModal: (modal) => set({ incomingHailModal: modal }),
  
  globalRadioMessages: [],
  privateRadioMessages: [],
  lastChatMessageSeenId: 0,
  radioMode: 'global',
  selectedPrivateRecipient: null,
  isLoadingRadio: false,

  tavernPosts: [],
  isLoadingTavern: false,
  activeTavernPortId: null,

  markMailboxStale: () => set({ isMailboxStale: true }),

  incrementUnreadCount: () => set((state) => ({ unreadCount: state.unreadCount + 1 })),

  loadMailbox: async () => {
    const { sessionGuid } = useSessionStore.getState();
    const { player } = usePlayerStore.getState();
    if (!sessionGuid || !player?.galaxyID) return false;

    set({ isLoadingMailbox: true });
    try {
      const result = await sectorumApi.communications.getEmailForPlayer(player.galaxyID, sessionGuid);
      if (result && !isFailureResponse(result)) {
        const parsed = parseJsonPayload<any[]>(result) || [];
        const emails: Email[] = parsed.map((e) => ({
          emailID: e.emailID,
          galaxyID: e.galaxyID,
          currentInboxID: e.currentInboxID,
          folder: e.folder,
          fromPlayerID: e.fromPlayerID,
          toPlayerID: e.toPlayerID,
          toCorporationID: e.toCorporationID,
          subject: strongUnescape(String(e.subject || '')),
          text: strongUnescape(String(e.text || '')),
          opened: e.opened,
          sendDate: e.sendDate,
          openedDate: e.openedDate,
          fromPlayerName: e.fromPlayerName,
          toPlayerName: e.toPlayerName,
          toCorporationName: e.toCorporationName,
        }));
        
        const unreadCount = emails.filter((e) => !e.opened && e.folder === 'inbox' && e.toPlayerID === player.playerID).length;
        
        set({ emails, unreadCount, isMailboxStale: false });
        return true;
      }
    } catch (e) {
      console.error('Failed to load mailbox', e);
    } finally {
      set({ isLoadingMailbox: false });
    }
    return false;
  },

  startMailboxMonitor: () => {
    if (get().mailMonitorTimeoutId !== null) return;

    const runMonitor = async () => {
      await get().pollMailbox();

      if (get().mailMonitorTimeoutId === null) return;
      const nextTimeoutId = window.setTimeout(runMonitor, MAILBOX_POLL_INTERVAL_MS);
      set({ mailMonitorTimeoutId: nextTimeoutId });
    };

    const initialTimeoutId = window.setTimeout(runMonitor, 0);
    set({ mailMonitorTimeoutId: initialTimeoutId });
  },

  stopMailboxMonitor: () => {
    const { mailMonitorTimeoutId } = get();
    if (mailMonitorTimeoutId !== null) {
      window.clearTimeout(mailMonitorTimeoutId);
      set({ mailMonitorTimeoutId: null });
    }
  },

  pollMailbox: async () => {
    const { sessionGuid } = useSessionStore.getState();
    const { player } = usePlayerStore.getState();
    if (!sessionGuid || !player?.galaxyID) return;

    const previousUnreadCount = get().unreadCount;
    const wasPrimed = get().mailMonitorPrimed;
    const loaded = await get().loadMailbox();
    if (!loaded) return;

    const unreadCount = get().unreadCount;
    set({ mailMonitorPrimed: true });

    // Live newemail messages already show their own notice and increment the
    // local count. Only announce the initial database state when it was not
    // already populated by a live event, then announce later count increases
    // discovered by polling.
    const initialUnread = !wasPrimed && previousUnreadCount === 0 ? unreadCount : 0;
    const newUnread = wasPrimed ? unreadCount - previousUnreadCount : 0;
    const noticeCount = initialUnread > 0 ? initialUnread : newUnread;
    if (noticeCount > 0) {
      const noun = noticeCount === 1 ? 'message' : 'messages';
      useNoticeStore.getState().addNotice({
        type: 'success',
        title: 'NEW SUBSPACE MAIL',
        message: initialUnread > 0
          ? `You have ${noticeCount} unread subspace mail ${noun}.`
          : `You have ${noticeCount} new unread subspace mail ${noun}.`,
      });
    }
  },

  markEmailRead: async (emailId: number) => {
    const { sessionGuid } = useSessionStore.getState();
    const { player } = usePlayerStore.getState();
    if (!sessionGuid || !player?.galaxyID) return;

    const { emails } = get();
    const emailIndex = emails.findIndex((e) => e.emailID === emailId);
    if (emailIndex >= 0 && !emails[emailIndex].opened) {
      try {
        await sectorumApi.communications.setEmailOpenStatus(player.galaxyID, emailId, true, sessionGuid);
        const newEmails = [...emails];
        newEmails[emailIndex] = { ...newEmails[emailIndex], opened: true };
        set((state) => ({
          emails: newEmails,
          unreadCount: Math.max(0, state.unreadCount - 1),
        }));
      } catch (e) {
        console.error('Failed to mark email read', e);
      }
    }
  },

  deleteEmail: async (emailId: number) => {
    const { sessionGuid } = useSessionStore.getState();
    const { player } = usePlayerStore.getState();
    if (!sessionGuid || !player?.galaxyID) return;

    try {
      await sectorumApi.communications.deleteEmail(player.galaxyID, emailId, sessionGuid);
      set((state) => {
        const email = state.emails.find(e => e.emailID === emailId);
        const wasUnread = email && !email.opened && email.folder === 'inbox' && email.toPlayerID === player.playerID;
        return {
          emails: state.emails.filter((e) => e.emailID !== emailId),
          unreadCount: wasUnread ? Math.max(0, state.unreadCount - 1) : state.unreadCount
        };
      });
    } catch (e) {
      console.error('Failed to delete email', e);
    }
  },

  sendEmail: async (toPlayerName: string, subject: string, text: string) => {
    const { sessionGuid } = useSessionStore.getState();
    const { player } = usePlayerStore.getState();
    if (!sessionGuid || !player?.galaxyID) return false;

    try {
      const result = await sectorumApi.communications.sendEmail(player.galaxyID, toPlayerName, '', subject, text, sessionGuid);
      if (result && !isFailureResponse(result)) {
        get().markMailboxStale();
        return true;
      }
    } catch (e) {
      console.error('Failed to send email', e);
    }
    return false;
  },

  openComposer: (context = {}) => set({ composeContext: context }),
  closeComposer: () => set({ composeContext: null }),

  openHailContact: (contact: CompactContact, explicitKey?: string) => {
    const contactKey = explicitKey ?? String(contact.shipID);
    set((state) => {
      const order = [...state.hailTranscriptOrder.filter((key) => key !== contactKey), contactKey];
      const hailTranscripts = { ...state.hailTranscripts };
      const hailContacts = { ...state.hailContacts, [contactKey]: contact };
      const waitingForResponse = { ...state.waitingForResponse };

      while (order.length > MAX_RETAINED_HAIL_CONTACTS) {
        const evictedKey = order.shift();
        if (!evictedKey) break;
        delete hailTranscripts[evictedKey];
        delete hailContacts[evictedKey];
        delete waitingForResponse[evictedKey];
        cancelHailReplyTimer(evictedKey);
      }

      return {
        activeHailContact: contact,
        hailTranscript: hailTranscripts[contactKey] ?? [],
        hailTranscripts,
        hailContacts,
        hailTranscriptOrder: order,
        waitingForResponse,
      };
    });
  },

  closeHailContact: () => {
    set({ activeHailContact: null });
  },

  sendHail: async (text: string) => {
    const { sessionGuid } = useSessionStore.getState();
    const { player } = usePlayerStore.getState();
    const { activeHailContact, waitingForResponse, appendHailMessage } = get();
    const trimmedText = text.trim();

    if (
      !sessionGuid ||
      !player?.galaxyID ||
      !player.currentShipID ||
      !activeHailContact ||
      !trimmedText ||
      trimmedText.length > 100
    ) return false;

    const shipIdStr = activeHailContact.shipID.toString();
    if (waitingForResponse[shipIdStr]) return false;
    const previousTimeoutAt = possibleLateHailReplies.get(shipIdStr);
    if (previousTimeoutAt !== undefined && Date.now() - previousTimeoutAt > HAIL_REPLY_TIMEOUT_MS) {
      possibleLateHailReplies.delete(shipIdStr);
    }

    const requestToken = ++nextHailRequestToken;

    appendHailMessage({
      id: Math.random().toString(36).substring(7),
      direction: 'outgoing',
      senderPlayerID: player.playerID,
      senderName: player.playerName,
      text: trimmedText,
      timestamp: Date.now()
    }, shipIdStr);

    set((state) => ({
      waitingForResponse: { ...state.waitingForResponse, [shipIdStr]: true }
    }));

    cancelHailReplyTimer(shipIdStr);
    const timeoutId = setTimeout(() => {
      const pending = hailReplyTimers.get(shipIdStr);
      if (!pending || pending.token !== requestToken) return;
      hailReplyTimers.delete(shipIdStr);
      possibleLateHailReplies.set(shipIdStr, Date.now());
      get().clearWaitingForResponse(shipIdStr, requestToken);
      useNoticeStore.getState().addNotice({
        type: 'info',
        title: 'HAIL CHANNEL',
        message: 'No response received. The channel is available again.',
      });
    }, HAIL_REPLY_TIMEOUT_MS);
    hailReplyTimers.set(shipIdStr, { token: requestToken, timeoutId });

    let accepted = false;
    try {
      const result = await sectorumApi.communications.sendHail(
        player.galaxyID,
        player.currentShipID,
        activeHailContact.shipID,
        trimmedText,
        sessionGuid
      );

      if (result === ProtocolCodes.SUCCESS) {
        accepted = true;
        return true;
      } else {
        appendHailMessage({
          id: Math.random().toString(36).substring(7),
          direction: 'system',
          senderName: 'SYSTEM',
          text: hailSendFailureMessage(result),
          timestamp: Date.now()
        }, shipIdStr);
      }
    } catch (e) {
      console.error('Failed to send hail', e);
      appendHailMessage({
        id: Math.random().toString(36).substring(7),
        direction: 'system',
        senderName: 'SYSTEM',
        text: 'ERROR COMMUNICATING WITH TARGET.',
        timestamp: Date.now()
      }, shipIdStr);
    } finally {
      if (!accepted) get().clearWaitingForResponse(shipIdStr, requestToken);
    }
    return false;
  },

  appendHailMessage: (msg: HailMessage, requestedContactKey?: string, newContact?: CompactContact) => {
    set((state) => {
      const contactKey = requestedContactKey ?? (
        state.activeHailContact ? String(state.activeHailContact.shipID) : undefined
      );
      if (!contactKey) return state;

      const existingTranscript = state.hailTranscripts[contactKey] ?? [];
      if (existingTranscript.some((entry) => entry.id === msg.id)) return state;

      const transcript = [...existingTranscript, msg].slice(-MAX_HAIL_MESSAGES_PER_CONTACT);
      const hailTranscripts = { ...state.hailTranscripts, [contactKey]: transcript };
      const order = [...state.hailTranscriptOrder.filter((key) => key !== contactKey), contactKey];
      const hailContacts = { ...state.hailContacts };
      if (newContact) {
        hailContacts[contactKey] = newContact;
      }
      const waitingForResponse = { ...state.waitingForResponse };

      while (order.length > MAX_RETAINED_HAIL_CONTACTS) {
        const evictedKey = order.shift();
        if (!evictedKey) break;
        delete hailTranscripts[evictedKey];
        delete hailContacts[evictedKey];
        delete waitingForResponse[evictedKey];
        cancelHailReplyTimer(evictedKey);
      }

      const isActive = String(state.activeHailContact?.shipID ?? '') === contactKey;
      return {
        hailTranscript: isActive ? transcript : state.hailTranscript,
        hailTranscripts,
        hailContacts,
        hailTranscriptOrder: order,
        waitingForResponse,
      };
    });
  },

  receiveHailMessage: (hail: IncomingHail) => {
    const state = get();
    const contactEntries = Object.entries(state.hailContacts);
    let contactKey: string | undefined;

    if (hail.fromShipID > 0) {
      contactKey = String(hail.fromShipID);
    } else if (hail.fromPlayerID > 0) {
      const ownerMatches = contactEntries.filter(([, contact]) => contact.ownerID === hail.fromPlayerID);
      if (ownerMatches.length === 1) contactKey = ownerMatches[0][0];
    } else {
      const sourceName = normalizeContactName(hail.senderName);
      const nameMatches = contactEntries.filter(([, contact]) => {
        const contactName = normalizeContactName(contact.name);
        return sourceName === contactName || sourceName.includes(`(${contactName})`);
      });
      if (nameMatches.length === 1) contactKey = nameMatches[0][0];
    }

    let newContact: CompactContact | undefined;
    if (!contactKey || !state.hailContacts[contactKey]) {
      // A name alone is not a stable identifier. Do not create or append to a
      // conversation when it could belong to more than one known contact.
      if (!contactKey && hail.fromShipID <= 0 && hail.fromPlayerID <= 0) {
        return { routed: false, wasActive: false };
      }

      if (!contactKey) {
        contactKey = String(hail.fromShipID || `npc-${Date.now()}`);
      }
      
      newContact = {
        shipID: hail.fromShipID || 0,
        ownerID: hail.fromPlayerID || 0,
        name: hail.senderName,
        isAlien: hail.fromPlayerID <= 0,
        isNpc: hail.fromPlayerID <= 0,
      };
    }

    const wasActive = String(state.activeHailContact?.shipID ?? '') === contactKey;
    get().appendHailMessage({
      id: hail.id,
      direction: 'incoming',
      senderShipID: hail.fromShipID || undefined,
      senderPlayerID: hail.fromPlayerID || undefined,
      senderName: hail.senderName,
      text: strongUnescape(hail.text),
      timestamp: hail.timestamp,
    }, contactKey, newContact);

    const possibleLateReplyAt = possibleLateHailReplies.get(contactKey);
    const couldBeLateReply = possibleLateReplyAt !== undefined
      && Date.now() - possibleLateReplyAt <= HAIL_REPLY_TIMEOUT_MS;
    if (possibleLateReplyAt !== undefined) possibleLateHailReplies.delete(contactKey);
    if (!couldBeLateReply) get().clearWaitingForResponse(contactKey);
    return { routed: true, contactKey, wasActive };
  },

  clearWaitingForResponse: (shipId: string, expectedToken?: number) => {
    const pending = hailReplyTimers.get(shipId);
    if (expectedToken !== undefined && pending && pending.token !== expectedToken) return;
    cancelHailReplyTimer(shipId, expectedToken);
    set((state) => {
      const newWaiting = { ...state.waitingForResponse };
      delete newWaiting[shipId];
      return { waitingForResponse: newWaiting };
    });
  },

  // --- Subspace Radio Actions ---

  setRadioMode: (mode: 'global' | 'private') => set({ radioMode: mode }),

  setSelectedPrivateRecipient: (recipient) => set({ selectedPrivateRecipient: recipient }),

  loadRadioMessages: async () => {
    const { sessionGuid } = useSessionStore.getState();
    const { player } = usePlayerStore.getState();
    if (!sessionGuid || !player?.galaxyID) return;

    set({ isLoadingRadio: true });
    try {
      const { lastChatMessageSeenId, globalRadioMessages, privateRadioMessages } = get();
      const result = await sectorumApi.communications.getChatMessages(player.galaxyID, lastChatMessageSeenId, sessionGuid);
      if (result && !isFailureResponse(result)) {
        const list = parseJsonPayload<any[]>(result) || [];
        if (Array.isArray(list) && list.length > 0) {
          let maxSeen = lastChatMessageSeenId;
          const newGlobals = [...globalRadioMessages];
          const newPrivates = [...privateRadioMessages];

          for (const item of list) {
            const cm: RadioMessage = {
              msgID: Number(item.msgID) || 0,
              fromPlayerID: Number(item.fromPlayerID) || 0,
              toPlayerID: Number(item.toPlayerID) || 0,
              fromPlayerName: String(item.fromPlayerName || 'Unknown'),
              toPlayerName: String(item.toPlayerName || 'ALL'),
              text: strongUnescape(String(item.text || '')),
              createDateString: String(item.createDateString || ''),
            };

            if (cm.msgID > maxSeen) {
              maxSeen = cm.msgID;
            }

            if (cm.toPlayerID === -1) {
              if (!newGlobals.some((m) => m.msgID === cm.msgID)) {
                newGlobals.push(cm);
              }
            } else {
              if (!newPrivates.some((m) => m.msgID === cm.msgID)) {
                newPrivates.push(cm);
              }
            }
          }

          // Bounding to 100 entries
          const boundedGlobals = newGlobals.slice(-100);
          const boundedPrivates = newPrivates.slice(-100);

          set({
            globalRadioMessages: boundedGlobals,
            privateRadioMessages: boundedPrivates,
            lastChatMessageSeenId: maxSeen,
          });
        }
      }
    } catch (e) {
      console.error('Failed to load radio messages', e);
    } finally {
      set({ isLoadingRadio: false });
    }
  },

  sendRadioMessage: async (text: string, toPlayerId?: number, toPlayerName?: string) => {
    const { sessionGuid } = useSessionStore.getState();
    const { player } = usePlayerStore.getState();
    if (!sessionGuid || !player?.galaxyID || !player.playerID || !text.trim()) return false;

    const { radioMode, selectedPrivateRecipient, lastChatMessageSeenId, globalRadioMessages, privateRadioMessages } = get();
    let targetPlayerId = -1;
    if (toPlayerId !== undefined) {
      targetPlayerId = toPlayerId;
    } else if (radioMode === 'global') {
      targetPlayerId = -1;
    } else if (selectedPrivateRecipient) {
      targetPlayerId = selectedPrivateRecipient.playerId;
    }

    let targetPlayerName = 'Recipient';
    if (toPlayerName) {
      targetPlayerName = toPlayerName;
    } else if (targetPlayerId === -1) {
      targetPlayerName = 'ALL';
    } else if (selectedPrivateRecipient) {
      targetPlayerName = selectedPrivateRecipient.playerName;
    }

    if (radioMode === 'private' && targetPlayerId <= 0) {
      return false;
    }

    try {
      const result = await sectorumApi.communications.sendChatMessage(
        player.galaxyID,
        player.playerID,
        targetPlayerId,
        text.trim(),
        sessionGuid,
      );

      const msgId = Number(result) || (lastChatMessageSeenId + 1);
      const newMsg: RadioMessage = {
        msgID: msgId,
        fromPlayerID: player.playerID,
        toPlayerID: targetPlayerId,
        fromPlayerName: player.playerName,
        toPlayerName: targetPlayerName,
        text: text.trim(),
        createDateString: new Date().toLocaleTimeString(),
      };

      if (targetPlayerId === -1) {
        set({
          globalRadioMessages: [...globalRadioMessages, newMsg].slice(-100),
          lastChatMessageSeenId: Math.max(lastChatMessageSeenId, msgId),
        });
      } else {
        set({
          privateRadioMessages: [...privateRadioMessages, newMsg].slice(-100),
          lastChatMessageSeenId: Math.max(lastChatMessageSeenId, msgId),
        });
      }

      return true;
    } catch (e) {
      console.error('Failed to send radio message', e);
      return false;
    }
  },

  // --- Tavern Wall Actions ---

  loadTavernPosts: async (portId: number, source = 1) => {
    const { sessionGuid } = useSessionStore.getState();
    const { player } = usePlayerStore.getState();
    if (!sessionGuid || !player?.galaxyID || !portId) return;

    set({ isLoadingTavern: true, activeTavernPortId: portId });
    try {
      const result = await sectorumApi.communications.getTavernWallMessages(player.galaxyID, portId, source, sessionGuid);
      if (result && !isFailureResponse(result)) {
        const list = parseJsonPayload<any[]>(result) || [];
        const posts: TavernPost[] = list.map((item) => ({
          tavernWallMessageID: Number(item.tavernWallMessageID || item.TavernWallMessageID) || 0,
          tavernPortID: Number(item.tavernPortID || item.TavernPortID) || portId,
          tavernSource: Number(item.tavernSource || item.TavernSource) || source,
          authorPlayerID: Number(item.authorPlayerID || item.AuthorPlayerID) || 0,
          authorPlayerName: String(item.authorPlayerName || item.AuthorPlayerName || 'Unknown'),
          message: strongUnescape(String(item.message || item.Message || '')),
          postDate: item.postDate || item.PostDate ? String(item.postDate || item.PostDate) : undefined,
        }));
        // Display latest posts first
        set({ tavernPosts: posts.reverse() });
      }
    } catch (e) {
      console.error('Failed to load tavern posts', e);
    } finally {
      set({ isLoadingTavern: false });
    }
  },

  postTavernMessage: async (portId: number, message: string, source = 1) => {
    const { sessionGuid } = useSessionStore.getState();
    const { player } = usePlayerStore.getState();
    if (!sessionGuid || !player?.galaxyID || !portId || !message.trim()) return false;

    try {
      const result = await sectorumApi.communications.postTavernWallMessage(
        player.galaxyID,
        portId,
        source,
        message.trim(),
        sessionGuid,
      );
      if (result && !isFailureResponse(result)) {
        await get().loadTavernPosts(portId, source);
        return true;
      }
    } catch (e) {
      console.error('Failed to post tavern message', e);
    }
    return false;
  },

  deleteTavernMessage: async (messageId: number) => {
    const { sessionGuid } = useSessionStore.getState();
    const { player } = usePlayerStore.getState();
    if (!sessionGuid || !player?.galaxyID || !messageId) return false;

    try {
      const result = await sectorumApi.communications.deleteTavernWallMessage(
        player.galaxyID,
        messageId,
        sessionGuid,
      );
      if (result && !isFailureResponse(result)) {
        set((state) => ({
          tavernPosts: state.tavernPosts.filter((p) => p.tavernWallMessageID !== messageId),
        }));
        return true;
      }
    } catch (e) {
      console.error('Failed to delete tavern message', e);
    }
    return false;
  },

  reset: () => {
    get().stopMailboxMonitor();
    for (const { timeoutId } of hailReplyTimers.values()) clearTimeout(timeoutId);
    hailReplyTimers.clear();
    possibleLateHailReplies.clear();
    set({
      emails: [],
      unreadCount: 0,
      isMailboxStale: true,
      isLoadingMailbox: false,
      mailMonitorTimeoutId: null,
      mailMonitorPrimed: false,
      activeHailContact: null,
      hailTranscript: [],
      hailTranscripts: {},
      hailContacts: {},
      hailTranscriptOrder: [],
      waitingForResponse: {},
      composeContext: null,
      globalRadioMessages: [],
      privateRadioMessages: [],
      lastChatMessageSeenId: 0,
      radioMode: 'global',
      selectedPrivateRecipient: null,
      isLoadingRadio: false,
      tavernPosts: [],
      isLoadingTavern: false,
      activeTavernPortId: null,
    });
  },
}));
