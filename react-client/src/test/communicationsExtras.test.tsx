import { describe, expect, it, vi, beforeEach, afterEach } from 'vitest';
import React from 'react';
import { render, screen, fireEvent, waitFor } from '@testing-library/react';
import { RadioView } from '../features/communications/radio/RadioView';
import { PersonalNewsView } from '../features/communications/newsfeed/PersonalNewsView';
import { MailComposer } from '../features/communications/mail/MailComposer';
import { TavernWallView } from '../features/communications/tavern/TavernWallView';
import { MAILBOX_POLL_INTERVAL_MS, useCommunicationsStore } from '../state/useCommunicationsStore';
import { useGalaxyStore, usePlayerStore, useSessionStore, useSectorStore } from '../state/stores';
import { useNoticeStore } from '../state/noticeStore';
import { sectorumApi } from '../api/client';
import { parsePlayer, type Player, type Sector, type Ship } from '../models';

vi.mock('../api/client', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../api/client')>();
  return {
    ...actual,
    sectorumApi: {
      ...actual.sectorumApi,
      getPlayerList: vi.fn(),
      getPersonalNews: vi.fn(),
      communications: {
      ...actual.sectorumApi.communications,
        sendChatMessage: vi.fn(),
        getChatMessages: vi.fn(),
        getTavernWallMessages: vi.fn(),
        postTavernWallMessage: vi.fn(),
        deleteTavernWallMessage: vi.fn(),
        getEmailForPlayer: vi.fn(),
        sendEmail: vi.fn(),
        deleteEmail: vi.fn(),
        setEmailOpenStatus: vi.fn(),
        sendHail: vi.fn(),
      },
      port: {
        ...actual.sectorumApi.port,
        buyInventoryItem: vi.fn(),
      },
      message: {
        ...actual.sectorumApi.message,
        getPlayerMessages: vi.fn(),
      },
    },
  };
});


describe('Communications Extras', () => {
  const mockPlayer: Player = {
    playerID: 10,
    userID: 1, npc: false, isAlien: false, enemyAliens: '',
    galaxyID: 1,
    playerName: 'Kirk',
    currentShipID: 101,
    locationType: 1, currentSectorNumber: 1,
    alignment: 500,
    turnsLeft: 100,
    bankCredits: 50000,
    experience: 2000,
    currentLevel: 5,
    dead: false, outstandingLoanBalance: 0,
    corporationID: 0,
    corporationName: '',
    activeCasinoGame: '', casinoGameData: '', casinoGameStarted: '',
    ships: {
      '101': {
        shipID: 101,
        galaxyID: 1,
        owningPlayerID: 10,
        shipClassKey: 'cruiser',
        shipName: 'ENTERPRISE',
        locationType: 1, currentSectorNumber: 1,
        currentPortID: 1,
        currentPlanetID: 0,
        totalHolds: 50,
        fuelHolds: 10,
        organicsHolds: 10,
        equipmentHolds: 10,
        colonistHolds: 0,
        fighters: 50,
        shields: 50,
        credits: 100000,
        disabled: false,
        piloted: true,
        owningCorporationID: 0,
        owningCorporationName: '',
        owningPlayerName: 'Kirk',
        inventory: [],
      } as Ship,
    },
  };

  beforeEach(() => {
    vi.clearAllMocks();
    useSessionStore.setState({ sessionGuid: 'test-session-guid' });
    useGalaxyStore.setState({ activeGalaxyId: 1 });
    usePlayerStore.setState({ player: mockPlayer });
    useCommunicationsStore.getState().reset();
    useNoticeStore.getState().clearNotices();
  });

  afterEach(() => {
    useCommunicationsStore.getState().stopMailboxMonitor();
    vi.useRealTimers();
  });

  it('loads unread mail after login and announces it', async () => {
    vi.mocked(sectorumApi.communications.getEmailForPlayer).mockResolvedValue(JSON.stringify([
      {
        emailID: 701,
        galaxyID: 1,
        folder: 'inbox',
        fromPlayerID: 22,
        toPlayerID: 10,
        subject: 'REPO NOTICE: Time\'s up!',
        text: 'Your ship has been reclaimed.',
        opened: false,
        sendDate: '2026-08-26T12:00:00Z',
        fromPlayerName: 'Lenny',
        toPlayerName: 'Kirk',
      },
    ]));

    await useCommunicationsStore.getState().pollMailbox();

    expect(useCommunicationsStore.getState().unreadCount).toBe(1);
    expect(useNoticeStore.getState().notices).toContainEqual(expect.objectContaining({
      type: 'success',
      title: 'NEW SUBSPACE MAIL',
      message: 'You have 1 unread subspace mail message.',
    }));
  });

  it('polls for later unread mail while the cockpit is open', async () => {
    vi.useFakeTimers();
    const email = {
      emailID: 702,
      galaxyID: 1,
      folder: 'inbox',
      fromPlayerID: 23,
      toPlayerID: 10,
      subject: 'Status update',
      text: 'New transmission.',
      opened: false,
      sendDate: '2026-08-26T12:01:00Z',
      fromPlayerName: 'Spock',
      toPlayerName: 'Kirk',
    };
    vi.mocked(sectorumApi.communications.getEmailForPlayer)
      .mockResolvedValueOnce(JSON.stringify([]))
      .mockResolvedValueOnce(JSON.stringify([email]));

    useCommunicationsStore.getState().startMailboxMonitor();
    await vi.advanceTimersByTimeAsync(0);
    expect(sectorumApi.communications.getEmailForPlayer).toHaveBeenCalledTimes(1);

    await vi.advanceTimersByTimeAsync(MAILBOX_POLL_INTERVAL_MS);

    expect(sectorumApi.communications.getEmailForPlayer).toHaveBeenCalledTimes(2);
    expect(useCommunicationsStore.getState().unreadCount).toBe(1);
    expect(useNoticeStore.getState().notices).toContainEqual(expect.objectContaining({
      message: 'You have 1 new unread subspace mail message.',
    }));
  });

  it('loads retained personal news and changes the history window', async () => {
    vi.mocked(sectorumApi.getPersonalNews).mockResolvedValue([
      {
        galaxyLogID: 801,
        galaxyID: 1,
        galaxyName: 'Test Galaxy',
        playerID: 10,
        logDate: '2026-08-26T12:00:00Z',
        message: 'A player damaged your mine.',
      },
    ]);

    render(<PersonalNewsView />);

    await waitFor(() => {
      expect(screen.getByText(/A player damaged your mine/)).toBeInTheDocument();
      expect(sectorumApi.getPersonalNews).toHaveBeenCalledWith(1, 30, 'test-session-guid');
    });

    fireEvent.click(screen.getByRole('button', { name: '15 DAYS' }));

    await waitFor(() => {
      expect(sectorumApi.getPersonalNews).toHaveBeenCalledWith(1, 15, 'test-session-guid');
    });
  });

  describe('Subspace Radio', () => {
    it('loads and displays global messages and allows transmitting', async () => {
      const mockChatMessages = [
        {
          msgID: 1001,
          fromPlayerID: 22,
          toPlayerID: -1,
          fromPlayerName: 'Spock',
          toPlayerName: 'ALL',
          text: 'Fascinating anomaly detected.',
          createDateString: '14:02:00',
        },
      ];

      vi.mocked(sectorumApi.communications.getChatMessages).mockResolvedValue(JSON.stringify(mockChatMessages));
      vi.mocked(sectorumApi.communications.sendChatMessage).mockResolvedValue('1002');

      render(<RadioView />);

      await waitFor(() => {
        expect(screen.getByText('Spock')).toBeDefined();
        expect(screen.getByText('Fascinating anomaly detected.')).toBeDefined();
      });

      const input = screen.getByPlaceholderText(/Transmit to all captains/i);
      fireEvent.change(input, { target: { value: 'Understood, Mr. Spock.' } });

      const transmitBtn = screen.getByRole('button', { name: /Transmit/i });
      fireEvent.click(transmitBtn);

      await waitFor(() => {
        expect(sectorumApi.communications.sendChatMessage).toHaveBeenCalledWith(
          1,
          10,
          -1,
          'Understood, Mr. Spock.',
          'test-session-guid',
        );
      });
    });

    it('bounds message history array to 100 entries', async () => {
      const manyMessages = Array.from({ length: 120 }, (_, i) => ({
        msgID: i + 1,
        fromPlayerID: 20,
        toPlayerID: -1,
        fromPlayerName: `Pilot${i}`,
        toPlayerName: 'ALL',
        text: `Message ${i}`,
        createDateString: '12:00:00',
      }));

      vi.mocked(sectorumApi.communications.getChatMessages).mockResolvedValue(JSON.stringify(manyMessages));

      await useCommunicationsStore.getState().loadRadioMessages();

      const globals = useCommunicationsStore.getState().globalRadioMessages;
      expect(globals.length).toBe(100);
      expect(globals[globals.length - 1].msgID).toBe(120);
    });

    it('switches to direct subspace private frequency when clicking on a sender', async () => {
      const mockChatMessages = [
        {
          msgID: 201,
          fromPlayerID: 44,
          toPlayerID: -1,
          fromPlayerName: 'Bones',
          toPlayerName: 'ALL',
          text: "I'm a doctor, not an engineer!",
          createDateString: '15:30:00',
        },
      ];

      vi.mocked(sectorumApi.communications.getChatMessages).mockResolvedValue(JSON.stringify(mockChatMessages));

      render(<RadioView />);

      await waitFor(() => {
        expect(screen.getByText('Bones')).toBeDefined();
      });

      // Click sender to initiate PM
      const senderBtn = screen.getByRole('button', { name: /Bones/i });
      fireEvent.click(senderBtn);

      await waitFor(() => {
        expect(useCommunicationsStore.getState().radioMode).toBe('private');
        expect(useCommunicationsStore.getState().selectedPrivateRecipient?.playerName).toBe('Bones');
      });
    });

  });

  describe('Subspace Mail', () => {
    it('shows the galaxy commander directory and filters recipients case-insensitively', async () => {
      vi.mocked(sectorumApi.getPlayerList).mockResolvedValue([
        mockPlayer,
        { ...mockPlayer, playerID: 22, playerName: 'Spock' },
        { ...mockPlayer, playerID: 23, playerName: 'Bones' },
        { ...mockPlayer, playerID: 24, playerName: 'Pirate (Spacewraith)', npc: true },
        { ...mockPlayer, playerID: 25, playerName: 'Alien (Gorgon)', isAlien: true },
        { ...mockPlayer, playerID: 26, playerName: 'Other Galaxy', galaxyID: 2 },
        parsePlayer({
          playerID: 27,
          userID: 27,
          galaxyID: 1,
          playerName: 'Jane S__40__EDoeS__41__E',
          npc: false,
          isAlien: false,
        }),
      ]);

      render(<MailComposer replyTo={null} onClose={vi.fn()} />);

      const recipientInput = screen.getByPlaceholderText('Commander Name');
      fireEvent.focus(recipientInput);

      await waitFor(() => {
        expect(screen.getByText('Spock')).toBeInTheDocument();
        expect(screen.getByText('Bones')).toBeInTheDocument();
        expect(screen.getByText('Jane (Doe)')).toBeInTheDocument();
      });
      expect(screen.queryByText('Kirk')).not.toBeInTheDocument();
      expect(screen.queryByText('Pirate (Spacewraith)')).not.toBeInTheDocument();
      expect(screen.queryByText('Alien (Gorgon)')).not.toBeInTheDocument();
      expect(screen.queryByText('Other Galaxy')).not.toBeInTheDocument();

      fireEvent.change(recipientInput, { target: { value: 'bOn' } });

      expect(screen.getByText('Bones')).toBeInTheDocument();
      expect(screen.queryByText('Spock')).not.toBeInTheDocument();

      fireEvent.mouseDown(screen.getByText('Bones'));
      expect(recipientInput).toHaveValue('Bones');
    });
  });

  describe('Tavern Wall', () => {
    it('shows restricted message when player is not docked', () => {
      const undockedShip = { ...mockPlayer.ships['101'], currentPortID: 0 };
      usePlayerStore.setState({
        player: {
          ...mockPlayer,
          ships: { '101': undockedShip },
        },
      });

      render(<TavernWallView />);

      expect(screen.getByText('TAVERN WALL ACCESS RESTRICTED')).toBeDefined();
    });

    it('loads and posts messages when docked at a port', async () => {
      const mockSector: Sector = {
        sectorID: 1,
        galaxyID: 1,
        sectorNumber: 1,
        sectorName: 'SOL',
        sectorType: 1,
        territoryID: 1,
        homeSector: true,
        hasPort: true,
        portType: 3,
        portClassification: 'SPECIAL',
        navHaz: 0,
        safeZone: true,
        ring: 1,
        warps: [],
        planets: [],
        sectorItems: [],
        ships: [],
        port: {
          portID: 1,
          portName: 'STARDOCK CENTRAL',
          portType: 3,
          portClassification: 'SPECIAL',
          owningPlayerName: '',
          fuelOnPort: 0,
          organicsOnPort: 0,
          equipmentOnPort: 0,
          fuelMaxHolds: 0,
          organicsMaxHolds: 0,
          equipmentMaxHolds: 0,
        },
        adventureType: '',
        navHazExplored: false,
      };

      useSectorStore.setState({ sector: mockSector });

      const mockTavernPosts = [
        {
          TavernWallMessageID: 701,
          TavernPortID: 1,
          TavernSource: 1,
          AuthorPlayerID: 30,
          AuthorPlayerName: 'Scotty',
          Message: 'Warp engines at 100%.',
          PostDate: '2026-08-16',
        },
      ];

      vi.mocked(sectorumApi.communications.getTavernWallMessages).mockResolvedValue(JSON.stringify(mockTavernPosts));
      vi.mocked(sectorumApi.communications.postTavernWallMessage).mockResolvedValue('702');

      render(<TavernWallView />);

      await waitFor(() => {
        expect(screen.getByText(/Scotty/i)).toBeDefined();
        expect(screen.getByText(/"Warp engines at 100%."/i)).toBeDefined();
      });

      const input = screen.getByPlaceholderText(/Scrawl a message or rumor/i);
      fireEvent.change(input, { target: { value: 'Meet me at the lounge.' } });

      const postBtn = screen.getByRole('button', { name: /Post Scrawl/i });
      fireEvent.click(postBtn);

      await waitFor(() => {
        expect(sectorumApi.communications.postTavernWallMessage).toHaveBeenCalledWith(
          1,
          1,
          1,
          'Meet me at the lounge.',
          'test-session-guid',
        );
      });
    });

    it('shows the Stardock mercenary roster and confirms a hire', async () => {
      const mockSector: Sector = {
        sectorID: 1,
        galaxyID: 1,
        sectorNumber: 1,
        sectorName: 'SOL',
        sectorType: 1,
        territoryID: 1,
        homeSector: true,
        hasPort: true,
        portType: 3,
        portClassification: 'SPECIAL',
        navHaz: 0,
        safeZone: true,
        ring: 1,
        warps: [],
        planets: [],
        sectorItems: [],
        ships: [],
        port: {
          portID: 1,
          portName: 'STARDOCK CENTRAL',
          portType: 3,
          portClassification: 'SPECIAL',
          owningPlayerName: '',
          fuelOnPort: 0,
          organicsOnPort: 0,
          equipmentOnPort: 0,
          fuelMaxHolds: 0,
          organicsMaxHolds: 0,
          equipmentMaxHolds: 0,
          mercs: [
            'Vexa|crewCaptain|Veteran pilot|craw|75000|0',
            'Rho|crewNavigator|Wormwayfinder|nyx|90000|0',
          ].join('___TW___'),
        },
        adventureType: '',
        navHazExplored: false,
      };

      useSectorStore.setState({ sector: mockSector });
      vi.mocked(sectorumApi.communications.getTavernWallMessages).mockResolvedValue('[]');
      vi.mocked(sectorumApi.port.buyInventoryItem).mockResolvedValue('801');
      const originalLoad = usePlayerStore.getState().load;
      const originalLoadSector = useSectorStore.getState().load;
      const reloadPlayer = vi.fn().mockResolvedValue(undefined);
      const reloadSector = vi.fn().mockResolvedValue(undefined);
      usePlayerStore.setState({ load: reloadPlayer });
      useSectorStore.setState({ load: reloadSector });

      render(<TavernWallView />);

      await waitFor(() => {
        expect(screen.getByRole('heading', { name: 'MERCENARIES FOR HIRE' })).toBeDefined();
        expect(screen.getByText('Vexa')).toBeDefined();
        expect(screen.getByText('Rho')).toBeDefined();
      });

      fireEvent.click(screen.getAllByRole('button', { name: 'Hire' })[0]);
      expect(screen.getByRole('heading', { name: 'CONFIRM CREW HIRE' })).toBeDefined();
      fireEvent.click(screen.getByRole('button', { name: 'HIRE MERCENARY' }));

      await waitFor(() => {
        expect(sectorumApi.port.buyInventoryItem).toHaveBeenCalledWith(1, 101, 1, 'crewCaptain', 1, 'test-session-guid');
        expect(reloadPlayer).toHaveBeenCalledWith(1);
        expect(reloadSector).toHaveBeenCalledWith(1, 1);
      });

      usePlayerStore.setState({ load: originalLoad });
      useSectorStore.setState({ load: originalLoadSector });
    });
  });
});
