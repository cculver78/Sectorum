import React from 'react';
import { act, cleanup, fireEvent, render, screen } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { sectorumApi } from '../api/client';
import { ProtocolCodes } from '../api/protocolCodes';
import { HailConversation } from '../features/communications/hail/HailConversation';
import {
  createHailContact,
  hasFullAlienTranslation,
  scrambleAlienMessage,
} from '../features/communications/hail/hailPresentation';
import type { CompactContact, Player, ServerMessage, Ship } from '../models';
import { useMessageStore } from '../state/messageStore';
import { useNoticeStore } from '../state/noticeStore';
import {
  HAIL_REPLY_TIMEOUT_MS,
  hailSendFailureMessage,
  useCommunicationsStore,
} from '../state/useCommunicationsStore';
import { usePlayerStore, useSectorStore, useSessionStore } from '../state/stores';

const playerShip = {
  shipID: 101,
  galaxyID: 1,
  owningPlayerID: 10,
  shipClassKey: 'cruiser',
  shipName: 'ENTERPRISE',
  locationType: 1, currentSectorNumber: 1,
  currentPortID: 0,
  currentPlanetID: 0,
  totalHolds: 50,
  fuelHolds: 10,
  organicsHolds: 10,
  equipmentHolds: 10,
  colonistHolds: 0,
  fighters: 50,
  shields: 50,
  credits: 1000,
  disabled: false,
  piloted: true,
  inventory: [],
  owningCorporationID: 0,
  owningCorporationName: '',
  owningPlayerName: 'Kirk',
} satisfies Ship;

const player = {
  playerID: 10,
    userID: 1, npc: false, isAlien: false, enemyAliens: '',
  galaxyID: 1,
  playerName: 'Kirk',
  currentShipID: 101,
  locationType: 1, currentSectorNumber: 1,
  turnsLeft: 100,
  bankCredits: 5000,
  alignment: 0,
  experience: 0,
  currentLevel: 1,
  dead: false, outstandingLoanBalance: 0,
  corporationID: 0,
  corporationName: '',
  activeCasinoGame: '',
  casinoGameData: '',
  casinoGameStarted: '',
  ships: { '101': playerShip },
} satisfies Player;

const alienContact: CompactContact = {
  shipID: 201,
  ownerID: 20,
  name: 'GORGON SCOUT',
  isNpc: true,
  isAlien: true,
  alienClassKey: 'gorgon',
};

const pirateContact: CompactContact = {
  shipID: 202,
  ownerID: 21,
  name: 'BLACK FLAG',
  isNpc: true,
  isAlien: false,
};

function incomingMessage(overrides: Partial<ServerMessage> = {}): ServerMessage {
  return {
    galaxyID: 1,
    messageID: 'hail-1',
    messageType: 0,
    fromPlayerID: 20,
    toPlayerID: 10,
    toPlayerIDs: [],
    corporationID: 0,
    key: 'newhailmessage',
    text: 'We acknowledge your transmission.',
    data: 'GORGON SCOUT',
    sectorNumber: 1,
    fromSectorNumber: 0,
    toSectorNumber: 0,
    playerID: 0,
    shipID: 0,
    fromShipID: 201,
    toShipID: 101,
    quantity: 0,
    price: 0,
    portID: 0,
    planetID: 0,
    shipName: 'GORGON SCOUT',
    playerName: 'Alien (Gorgon)',
    corporationName: '',
    ...overrides,
  };
}

function appendIncoming(contactKey: string, id: string, text = id): void {
  useCommunicationsStore.getState().appendHailMessage({
    id,
    direction: 'incoming',
    senderName: 'CONTACT',
    text,
    timestamp: Date.now(),
  }, contactKey);
}

describe('AI/NPC hail state', () => {
  beforeEach(() => {
    vi.useFakeTimers();
    useCommunicationsStore.getState().reset();
    useNoticeStore.setState({ notices: [] });
    useSessionStore.setState({ sessionGuid: 'test-session' });
    usePlayerStore.setState({ player });
    useSectorStore.setState({
      sector: { sectorNumber: 1, ships: [{ shipID: 201 }, { shipID: 202 }] } as never,
    });
    useCommunicationsStore.getState().openHailContact(alienContact);
  });

  afterEach(() => {
    cleanup();
    useCommunicationsStore.getState().reset();
    vi.clearAllTimers();
    vi.useRealTimers();
    vi.restoreAllMocks();
  });

  it('sets waiting after a successful send', async () => {
    vi.spyOn(sectorumApi.communications, 'sendHail').mockResolvedValue(ProtocolCodes.SUCCESS);

    await expect(useCommunicationsStore.getState().sendHail('Hello')).resolves.toBe(true);

    expect(useCommunicationsStore.getState().waitingForResponse['201']).toBe(true);
  });

  it('clears waiting after thrown and non-success API failures', async () => {
    const send = vi.spyOn(sectorumApi.communications, 'sendHail');
    const consoleError = vi.spyOn(console, 'error').mockImplementation(() => undefined);
    send.mockRejectedValueOnce(new Error('network'));

    await expect(useCommunicationsStore.getState().sendHail('First')).resolves.toBe(false);
    expect(useCommunicationsStore.getState().waitingForResponse['201']).toBeUndefined();

    send.mockResolvedValueOnce(ProtocolCodes.FAILURE);
    await expect(useCommunicationsStore.getState().sendHail('Second')).resolves.toBe(false);
    expect(useCommunicationsStore.getState().waitingForResponse['201']).toBeUndefined();
    expect(consoleError).toHaveBeenCalledOnce();
  });

  it('clears only the replying contact waiting state', async () => {
    vi.spyOn(sectorumApi.communications, 'sendHail').mockResolvedValue(ProtocolCodes.SUCCESS);
    await useCommunicationsStore.getState().sendHail('Alien hail');
    useCommunicationsStore.getState().openHailContact(pirateContact);
    await useCommunicationsStore.getState().sendHail('Pirate hail');

    await useMessageStore.getState().processMessage(incomingMessage());

    const waiting = useCommunicationsStore.getState().waitingForResponse;
    expect(waiting['201']).toBeUndefined();
    expect(waiting['202']).toBe(true);
  });

  it('times out waiting without fabricating an NPC message', async () => {
    vi.spyOn(sectorumApi.communications, 'sendHail').mockResolvedValue(ProtocolCodes.SUCCESS);
    await useCommunicationsStore.getState().sendHail('Are you there?');

    act(() => vi.advanceTimersByTime(HAIL_REPLY_TIMEOUT_MS));

    const state = useCommunicationsStore.getState();
    expect(state.waitingForResponse['201']).toBeUndefined();
    expect(state.hailTranscripts['201'].filter((message) => message.direction === 'incoming')).toHaveLength(0);
    expect(useNoticeStore.getState().notices[0]?.message).toBe(
      'No response received. The channel is available again.',
    );
  });

  it('retains a late reply after timeout', async () => {
    vi.spyOn(sectorumApi.communications, 'sendHail').mockResolvedValue(ProtocolCodes.SUCCESS);
    await useCommunicationsStore.getState().sendHail('Delayed hail');
    act(() => vi.advanceTimersByTime(HAIL_REPLY_TIMEOUT_MS));

    await useMessageStore.getState().processMessage(incomingMessage());

    expect(useCommunicationsStore.getState().hailTranscripts['201']).toEqual(
      expect.arrayContaining([expect.objectContaining({ id: 'hail-1', direction: 'incoming' })]),
    );
  });

  it('does not let a possible late reply clear a newer wait for the same contact', async () => {
    vi.spyOn(sectorumApi.communications, 'sendHail').mockResolvedValue(ProtocolCodes.SUCCESS);
    await useCommunicationsStore.getState().sendHail('First hail');
    act(() => vi.advanceTimersByTime(HAIL_REPLY_TIMEOUT_MS));

    await useCommunicationsStore.getState().sendHail('Newer hail');
    await useMessageStore.getState().processMessage(incomingMessage({ messageID: 'possible-late' }));

    expect(useCommunicationsStore.getState().waitingForResponse['201']).toBe(true);
    expect(useCommunicationsStore.getState().hailTranscripts['201']).toEqual(
      expect.arrayContaining([expect.objectContaining({ id: 'possible-late' })]),
    );
  });

  it('buffers a closed reply and restores it without erasing or duplicating the transcript', async () => {
    appendIncoming('201', 'earlier', 'Earlier message');
    useCommunicationsStore.getState().closeHailContact();

    await useMessageStore.getState().processMessage(incomingMessage());
    expect(useCommunicationsStore.getState().hailTranscript).toHaveLength(1);
    expect(useCommunicationsStore.getState().hailTranscripts['201']).toHaveLength(2);
    expect(useNoticeStore.getState().notices[0]?.message).toContain('reply is waiting');

    useCommunicationsStore.getState().openHailContact(alienContact);
    expect(useCommunicationsStore.getState().hailTranscript.map((message) => message.id)).toEqual([
      'earlier',
      'hail-1',
    ]);
  });

  it('keeps transcripts separate and bounds each contact to 50 messages', () => {
    for (let index = 0; index < 55; index += 1) {
      appendIncoming('201', `alien-${index}`);
    }
    appendIncoming('202', 'pirate-only');

    const transcripts = useCommunicationsStore.getState().hailTranscripts;
    expect(transcripts['201']).toHaveLength(50);
    expect(transcripts['201'][0].id).toBe('alien-5');
    expect(transcripts['202'].map((message) => message.id)).toEqual(['pirate-only']);
  });

  it('prefers fromShipID over conflicting owner and name identifiers', () => {
    useCommunicationsStore.getState().openHailContact(pirateContact);
    useCommunicationsStore.getState().openHailContact(alienContact);

    const route = useCommunicationsStore.getState().receiveHailMessage({
      id: 'stable-id',
      fromShipID: 201,
      fromPlayerID: pirateContact.ownerID,
      senderName: pirateContact.name,
      text: 'Ship ID is authoritative.',
      timestamp: Date.now(),
    });

    expect(route.contactKey).toBe('201');
    expect(useCommunicationsStore.getState().hailTranscripts['202']).toBeUndefined();
  });

  it('does not route an ambiguous name-only payload', () => {
    useCommunicationsStore.getState().openHailContact({ ...alienContact, name: 'SCOUT' });
    useCommunicationsStore.getState().openHailContact({ ...pirateContact, name: 'SCOUT' });

    const route = useCommunicationsStore.getState().receiveHailMessage({
      id: 'ambiguous',
      fromShipID: 0,
      fromPlayerID: 0,
      senderName: 'SCOUT',
      text: 'Unknown source',
      timestamp: Date.now(),
    });

    expect(route.routed).toBe(false);
    expect(useCommunicationsStore.getState().hailTranscripts['201']).toBeUndefined();
    expect(useCommunicationsStore.getState().hailTranscripts['202']).toBeUndefined();
  });

  it('uses available destination identifiers to reject another player ship payload', async () => {
    await useMessageStore.getState().processMessage(incomingMessage({ toShipID: 999 }));

    expect(useCommunicationsStore.getState().hailTranscripts['201']).toBeUndefined();
  });

  it('rejects whitespace and over-limit store submissions before the API call', async () => {
    const send = vi.spyOn(sectorumApi.communications, 'sendHail').mockResolvedValue(ProtocolCodes.SUCCESS);

    await expect(useCommunicationsStore.getState().sendHail('   ')).resolves.toBe(false);
    await expect(useCommunicationsStore.getState().sendHail('x'.repeat(101))).resolves.toBe(false);
    expect(send).not.toHaveBeenCalled();
    expect(useCommunicationsStore.getState().waitingForResponse).toEqual({});
  });

  it('maps backend AI admission outcomes to matching client messages', () => {
    expect(hailSendFailureMessage(ProtocolCodes.AI_HAIL_UNAVAILABLE)).toBe(
      'NPC hail service is currently unavailable.',
    );
    expect(hailSendFailureMessage(ProtocolCodes.AI_HAIL_RATE_LIMITED)).toBe(
      'Hail frequency is recharging. Try again shortly.',
    );
    expect(hailSendFailureMessage(ProtocolCodes.AI_HAIL_BUSY)).toBe(
      'Subspace network is busy. Try again shortly.',
    );
  });

  it('clears waiting and records the backend admission reason', async () => {
    vi.spyOn(sectorumApi.communications, 'sendHail').mockResolvedValue(
      ProtocolCodes.AI_HAIL_RATE_LIMITED,
    );

    await expect(useCommunicationsStore.getState().sendHail('Too soon')).resolves.toBe(false);

    const state = useCommunicationsStore.getState();
    expect(state.waitingForResponse['201']).toBeUndefined();
    expect(state.hailTranscripts['201']).toEqual(expect.arrayContaining([
      expect.objectContaining({
        direction: 'system',
        text: 'Hail frequency is recharging. Try again shortly.',
      }),
    ]));
  });
});

describe('hail presentation parity', () => {
  beforeEach(() => {
    useCommunicationsStore.getState().reset();
    useSessionStore.setState({ sessionGuid: 'test-session' });
    usePlayerStore.setState({ player });
    useSectorStore.setState({
      sector: { sectorNumber: 1, ships: [{ shipID: 201 }] } as never,
    });
    useCommunicationsStore.getState().openHailContact(alienContact);
  });

  afterEach(() => {
    cleanup();
    useCommunicationsStore.getState().reset();
    vi.restoreAllMocks();
  });

  it('enforces the 100-character input and shows a counter', async () => {
    const send = vi.spyOn(sectorumApi.communications, 'sendHail').mockResolvedValue(ProtocolCodes.SUCCESS);
    render(<HailConversation />);
    const input = screen.getByPlaceholderText('Enter transmission...') as HTMLInputElement;

    expect(input.maxLength).toBe(100);
    fireEvent.change(input, { target: { value: 'x'.repeat(100) } });
    expect(screen.getByLabelText('Hail character count').textContent).toBe('100/100');
    await act(async () => {
      fireEvent.click(screen.getByRole('button', { name: 'Send' }));
    });
    expect(send).toHaveBeenCalledWith(1, 101, 201, 'x'.repeat(100), 'test-session');
  });

  it('does not submit 101 characters or whitespace-only text', async () => {
    const send = vi.spyOn(sectorumApi.communications, 'sendHail').mockResolvedValue(ProtocolCodes.SUCCESS);
    render(<HailConversation />);
    const input = screen.getByPlaceholderText('Enter transmission...');

    await act(async () => {
      fireEvent.change(input, { target: { value: 'x'.repeat(101) } });
      fireEvent.click(screen.getByRole('button', { name: 'Send' }));
      fireEvent.change(input, { target: { value: '   ' } });
    });
    expect(screen.getByRole('button', { name: 'Send' })).toBeDisabled();
    expect(send).not.toHaveBeenCalled();
  });

  it('trims server-bound text and scrambles only displayed alien replies', async () => {
    const send = vi.spyOn(sectorumApi.communications, 'sendHail').mockResolvedValue(ProtocolCodes.SUCCESS);
    vi.spyOn(Math, 'random').mockReturnValue(0);
    appendIncoming('201', 'reply', 'HELLO');
    render(<HailConversation />);

    expect(screen.queryByText('HELLO')).toBeNull();
    expect(screen.getByText('aaaaaaaaaaaaaaa')).toBeDefined();

    const input = screen.getByPlaceholderText('Enter transmission...');
    fireEvent.change(input, { target: { value: '  Keep punctuation!  ' } });
    await act(async () => {
      fireEvent.click(screen.getByRole('button', { name: 'Send' }));
    });

    expect(send).toHaveBeenCalledWith(1, 101, 201, 'Keep punctuation!', 'test-session');
    expect(useCommunicationsStore.getState().hailTranscripts['201']).toEqual(
      expect.arrayContaining([expect.objectContaining({ text: 'Keep punctuation!' })]),
    );
  });

  it('matches Flutter alien-onboard translation eligibility', () => {
    const shipWithAlien = {
      ...playerShip,
      inventory: [{
        inventoryID: 1,
        itemKey: 'crewAlienPassenger',
        itemDetails: 'Passenger|Diplomat|gorgon',
        count: 1,
        damagedCount: 0,
        totalCount: 1,
      }],
    };

    expect(hasFullAlienTranslation(alienContact, shipWithAlien)).toBe(true);
    expect(hasFullAlienTranslation(alienContact, playerShip)).toBe(false);
  });

  it('ports Flutter scrambling without changing the source string', () => {
    const source = 'Hi';
    expect(scrambleAlienMessage(source, 0.6, () => 0)).toBe('aaaaaa');
    expect(source).toBe('Hi');
  });

  it('treats a player-owned captured former NPC hull as a normal player contact', () => {
    const capturedHull = {
      ...playerShip,
      shipID: 301,
      owningPlayerID: 44,
      owningPlayerName: 'CAPTOR',
      shipClassKey: 'shipAlienRaider',
      npcFaction: 2,
      owningPlayerIsNpc: false,
      owningPlayerIsAlien: false,
    };

    expect(createHailContact(capturedHull)).toEqual(expect.objectContaining({
      shipID: 301,
      ownerID: 44,
      isNpc: false,
      isAlien: false,
    }));
  });
});
