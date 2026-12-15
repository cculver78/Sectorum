import { afterEach, describe, expect, it, vi } from 'vitest';
import { act, cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import React from 'react';
import { ProcyonGame } from '../features/casino/games/ProcyonGame';
import { createPracticeProcyonState, type ProcyonState } from '../features/casino/games/procyonPractice';
import { useCasinoStore } from '../stores/useCasinoStore';

interface TestCard {
  InstanceId: number;
  Type: number;
  Value: number;
  Owner: number;
  ValidTargets: number[];
}

function emptyStacks(): Record<string, TestCard[]> {
  return Object.fromEntries(
    [...Array.from({ length: 9 }, (_, index) => index + 1), -99].map(stackId => [stackId, []]),
  );
}

function makeState(overrides: Partial<Record<string, unknown>> = {}): ProcyonState {
  return {
    Phase: 'PLAYING',
    Revision: 1,
    Wager: 100,
    Payout: 0,
    PlayerTurn: 2,
    CommanderOwner: 0,
    SupernovasPlayed: 0,
    PlayerHand: [
      { InstanceId: 20001, Type: 1, Value: 1, Owner: 2, ValidTargets: [0] },
      { InstanceId: 20002, Type: 3, Value: 1, Owner: 2, ValidTargets: [2, 8] },
    ],
    PlayerScorePile: [],
    PlayerDeckCount: 45,
    HouseScorePile: [],
    HouseHandCount: 5,
    HouseDeckCount: 45,
    BoardStacks: emptyStacks(),
    ...overrides,
  };
}

function renderGame(
  state: ProcyonState = makeState(),
  sendCommand = vi.fn().mockResolvedValue(null),
  settleGame = vi.fn().mockResolvedValue(true),
) {
  useCasinoStore.setState({
    phase: 'playing',
    activeGame: 'procyon',
    gameData: JSON.stringify(state),
    wager: 100,
    loading: false,
    error: null,
    sendCommand,
    settleGame,
  });

  return render(<ProcyonGame />);
}

describe('ProcyonGame', () => {
  afterEach(() => {
    cleanup();
    useCasinoStore.getState().reset();
    vi.restoreAllMocks();
  });

  it('renders the authoritative red, blue, and white asset variants', () => {
    const state = makeState({
      BoardStacks: {
        ...emptyStacks(),
        3: [{ InstanceId: 10001, Type: 3, Value: 2, Owner: 1, ValidTargets: [] }],
      },
    });
    const { container } = renderGame(state);

    const houseDeck = screen.getByAltText('House Deck');
    expect(houseDeck).toHaveAttribute(
      'src',
      '/assets/images/casino/procyon/cardbackred.png',
    );
    expect(houseDeck.parentElement).toHaveTextContent('45');
    expect(screen.getByAltText('Player Deck')).toHaveAttribute(
      'src',
      '/assets/images/casino/procyon/cardbackblue.png',
    );
    expect(screen.getByRole('button', { name: 'Select card 20001' }).querySelector('.player-card-art')).toHaveAttribute(
      'src',
      '/assets/images/casino/procyon/ninjablue.png',
    );
    expect(container.querySelector('img[src$="enforcerred.png"]')).toBeInTheDocument();
    expect(screen.getAllByAltText('')[0]).toHaveAttribute(
      'src',
      '/assets/images/casino/procyon/ninjawhite.png',
    );
    expect(screen.getAllByAltText('')[0]).toHaveClass('procyon-white-silhouette');
  });

  it('shows card counts and point totals for occupied board stacks', () => {
    const state = makeState({
      BoardStacks: {
        ...emptyStacks(),
        2: [
          { InstanceId: 30001, Type: 2, Value: 1, Owner: 1, ValidTargets: [] },
          { InstanceId: 30002, Type: 2, Value: 4, Owner: 2, ValidTargets: [] },
        ],
      },
    });
    renderGame(state);

    const crateStack = screen.getByRole('button', { name: 'IC Crate' });
    expect(crateStack).toHaveTextContent('2 CARDS');
    expect(crateStack).toHaveTextContent('5 PTS');
  });

  it('shows the played card on its array before animating a capture away', async () => {
    const user = userEvent.setup();
    const state = createPracticeProcyonState(() => 0.5);
    const playedCardId = state.PlayerHand[0].InstanceId;
    state.PlayerHand[0] = { ...state.PlayerHand[0], Type: 3, Value: 1, ValidTargets: [2] };
    state.BoardStacks['2'] = [{ InstanceId: 31002, Type: 2, Value: 4, Owner: 1, ValidTargets: [] }];
    state.PracticeData!.HouseHand = [];
    state.PracticeData!.HouseDeck = [];
    renderGame(state);
    act(() => useCasinoStore.setState({ practiceMode: true }));

    await user.click(screen.getByRole('button', { name: `Select card ${playedCardId}` }));
    await user.click(screen.getByRole('button', { name: 'Enforcer' }));

    expect(screen.getByAltText('Player card in play')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Enforcer' })).toHaveTextContent('1 CARDS');
    await act(async () => {
      await new Promise(resolve => setTimeout(resolve, 450));
    });
    await user.click(screen.getByRole('button', { name: 'IC Crate' }));
    await act(async () => {
      await new Promise(resolve => setTimeout(resolve, 50));
    });
    expect(screen.getByAltText('Captured card in transit')).toBeInTheDocument();
  });

  it('keeps Supernova and holding-pile values attached to their own stacks', () => {
    const state = makeState({
      BoardStacks: {
        ...emptyStacks(),
        9: [{ InstanceId: 32009, Type: 9, Value: 0, Owner: 1, ValidTargets: [] }],
        '-99': [
          { InstanceId: 32001, Type: 1, Value: 1, Owner: 2, ValidTargets: [] },
          { InstanceId: 32002, Type: 1, Value: 2, Owner: 2, ValidTargets: [] },
        ],
      },
    });
    renderGame(state);

    expect(screen.getByRole('button', { name: 'Supernova' })).toHaveTextContent('1 CARDS');
    expect(screen.getByRole('button', { name: 'Supernova' })).toHaveTextContent('0 PTS');
    expect(screen.getByLabelText('Supernova holding pile')).toHaveTextContent('2 HOLDING');
    expect(screen.getByLabelText('Supernova holding pile')).toHaveTextContent('3 PTS');
  });

  it('animates the newly played House card instead of an older scored card', async () => {
    const before = makeState({
      HouseScorePile: [{ InstanceId: 33002, Type: 2, Value: 1, Owner: 1, ValidTargets: [] }],
    });
    const after = makeState({
      Revision: 2,
      HouseScorePile: [{ InstanceId: 33002, Type: 2, Value: 1, Owner: 1, ValidTargets: [] }],
      BoardStacks: {
        ...emptyStacks(),
        3: [{ InstanceId: 33003, Type: 3, Value: 2, Owner: 1, ValidTargets: [] }],
      },
    });
    renderGame(before);

    act(() => useCasinoStore.setState({ gameData: JSON.stringify(after) }));

    await waitFor(() => {
      expect(screen.getByAltText('House card in play')).toHaveAttribute(
        'src',
        expect.stringContaining('enforcerred.png'),
      );
    });
  });

  it('deals the new player card with its face asset instead of a card back', async () => {
    const before = makeState();
    const after = makeState({
      Revision: 2,
      PlayerHand: [
        ...before.PlayerHand,
        { InstanceId: 33303, Type: 2, Value: 3, Owner: 2, ValidTargets: [] },
      ],
    });
    renderGame(before);

    act(() => useCasinoStore.setState({ gameData: JSON.stringify(after) }));

    await waitFor(() => {
      expect(screen.getByAltText('Player card being dealt')).toHaveAttribute(
        'src',
        expect.stringContaining('iccrateblue.png'),
      );
    });
  });

  it('animates an opponent Assassin into the holding pile as a complete stack', async () => {
    const before = makeState({
      BoardStacks: {
        ...emptyStacks(),
        1: [{ InstanceId: 33101, Type: 1, Value: 1, Owner: 1, ValidTargets: [] }],
      },
    });
    const after = makeState({
      Revision: 2,
      BoardStacks: {
        ...emptyStacks(),
        '-99': [
          { InstanceId: 33102, Type: 1, Value: 2, Owner: 1, ValidTargets: [] },
          { InstanceId: 33101, Type: 1, Value: 1, Owner: 1, ValidTargets: [] },
        ],
      },
    });
    renderGame(before);

    act(() => useCasinoStore.setState({ gameData: JSON.stringify(after) }));

    await waitFor(() => {
      expect(screen.getByAltText('House card in play')).toBeInTheDocument();
    });
    await act(async () => {
      await new Promise(resolve => setTimeout(resolve, 540));
    });
    expect(screen.getByAltText('Captured card stack in transit')).toBeInTheDocument();
    expect(screen.getByText('2')).toBeInTheDocument();
  });

  it('animates the House card after a local player move', async () => {
    const user = userEvent.setup();
    const state = createPracticeProcyonState(() => 0.5);
    const firstCardId = state.PlayerHand[0].InstanceId;
    renderGame(state);
    act(() => useCasinoStore.setState({ practiceMode: true }));

    await user.click(screen.getByRole('button', { name: `Select card ${firstCardId}` }));
    await user.click(screen.getByRole('button', { name: 'PLAY CARD' }));

    expect(screen.getByAltText('Player card in play')).toHaveAttribute('src', expect.stringContaining('blue.png'));
    await act(async () => {
      await new Promise(resolve => setTimeout(resolve, 500));
    });
    expect(screen.getByAltText('House card in play')).toHaveAttribute('src', expect.stringContaining('red.png'));
    await act(async () => {
      await new Promise(resolve => setTimeout(resolve, 550));
    });
  });

  it('selects and deselects a hand card with the original border asset', async () => {
    const user = userEvent.setup();
    renderGame();
    const card = screen.getByRole('button', { name: 'Select card 20001' });

    await user.click(card);
    expect(screen.getByAltText('selected')).toHaveAttribute(
      'src',
      '/assets/images/casino/procyon/cardwhiteborder.png',
    );

    await user.click(card);
    expect(screen.queryByAltText('selected')).not.toBeInTheDocument();
  });

  it('uses click mode and explains it in Chromium-based browsers', async () => {
    const user = userEvent.setup();
    const sendCommand = vi.fn().mockResolvedValue('{}');
    const originalUserAgent = navigator.userAgent;
    Object.defineProperty(window.navigator, 'userAgent', {
      configurable: true,
      value: 'Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 Chrome/140.0.0.0 Safari/537.36',
    });

    try {
      renderGame(undefined, sendCommand);

      expect(screen.getByRole('status')).toHaveTextContent(/drag-and-drop is disabled/i);
      expect(screen.getByRole('button', { name: 'Select card 20001' })).not.toHaveAttribute('draggable', 'true');

      await user.click(screen.getByRole('button', { name: 'Select card 20001' }));
      await user.click(screen.getByRole('button', { name: 'PLAY CARD' }));

      expect(sendCommand).toHaveBeenCalledWith('PLAY', '20001', '0', '1');
    } finally {
      Object.defineProperty(window.navigator, 'userAgent', {
        configurable: true,
        value: originalUserAgent,
      });
    }
  });

  it('shows the dedicated no-target play action and submits the revision', async () => {
    const user = userEvent.setup();
    const sendCommand = vi.fn().mockResolvedValue('{}');
    renderGame(undefined, sendCommand);

    await user.click(screen.getByRole('button', { name: 'Select card 20001' }));
    await user.click(screen.getByRole('button', { name: 'PLAY CARD' }));

    expect(sendCommand).toHaveBeenCalledWith('PLAY', '20001', '0', '1');
  });

  it('keeps the Play Card control slot stable while selecting different cards', async () => {
    const user = userEvent.setup();
    const { container } = renderGame();
    const slot = container.querySelector('.procyon-play-card-slot');

    expect(slot).toBeInTheDocument();
    expect(slot).toHaveClass('procyon-play-card-slot');
    expect(slot?.querySelector('.procyon-play-card-placeholder')).toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: 'Select card 20001' }));
    expect(slot?.querySelector('.sectorum-btn')).toHaveTextContent('PLAY CARD');

    await user.click(screen.getByRole('button', { name: 'Select card 20002' }));
    expect(slot?.querySelector('.procyon-play-card-placeholder')).toBeInTheDocument();
  });

  it('highlights capture targets and submits a selected target', async () => {
    const user = userEvent.setup();
    const sendCommand = vi.fn().mockResolvedValue('{}');
    renderGame(undefined, sendCommand);

    await user.click(screen.getByRole('button', { name: 'Select card 20002' }));
    expect(screen.getByRole('button', { name: 'Enforcer' })).toHaveClass('procyon-target-pulse');
    expect(screen.getByRole('button', { name: 'IC Crate' })).not.toHaveClass('procyon-target-pulse');
    expect(screen.getByRole('button', { name: 'Commander' })).not.toHaveClass('procyon-target-pulse');

    await user.click(screen.getByRole('button', { name: 'Enforcer' }));
    await act(async () => {
      await new Promise(resolve => setTimeout(resolve, 450));
    });
    expect(screen.getByRole('button', { name: 'IC Crate' })).toHaveClass('procyon-target-pulse');
    expect(screen.getByRole('button', { name: 'Commander' })).toHaveClass('procyon-target-pulse');
    await user.click(screen.getByRole('button', { name: 'IC Crate' }));
    expect(sendCommand).toHaveBeenCalledWith('PLAY', '20002', '2', '1');
  });

  it('drops a no-target card onto its own array using target zero', async () => {
    const sendCommand = vi.fn().mockResolvedValue('{}');
    renderGame(undefined, sendCommand);
    const card = screen.getByRole('button', { name: 'Select card 20001' });
    const dataTransfer = {
      dropEffect: 'none',
      effectAllowed: 'none',
      setData: vi.fn(),
      getData: vi.fn().mockReturnValue('20001'),
    };

    fireEvent.dragStart(card, { dataTransfer });
    const assassinArray = screen.getByRole('button', { name: 'Assassin' });
    fireEvent.dragOver(assassinArray, { dataTransfer });
    expect(assassinArray).toHaveClass('drag-over');
    fireEvent.drop(assassinArray, { dataTransfer });

    expect(sendCommand).toHaveBeenCalledWith('PLAY', '20001', '0', '1');
  });

  it('requires a capture card to be placed on its own array before choosing a target', async () => {
    const sendCommand = vi.fn().mockResolvedValue('{}');
    renderGame(undefined, sendCommand);
    const card = screen.getByRole('button', { name: 'Select card 20002' });
    const dataTransfer = {
      dropEffect: 'none',
      effectAllowed: 'none',
      setData: vi.fn(),
      getData: vi.fn().mockReturnValue('20002'),
    };

    fireEvent.dragStart(card, { dataTransfer });
    const crateArray = screen.getByRole('button', { name: 'IC Crate' });
    fireEvent.drop(crateArray, { dataTransfer });
    expect(sendCommand).not.toHaveBeenCalled();

    const enforcerArray = screen.getByRole('button', { name: 'Enforcer' });
    fireEvent.drop(enforcerArray, { dataTransfer });
    await act(async () => {
      await new Promise(resolve => setTimeout(resolve, 450));
    });
    fireEvent.click(crateArray);

    expect(sendCommand).toHaveBeenCalledWith('PLAY', '20002', '2', '1');
  });

  it('shows Commander advantage for either owner with the board marker', () => {
    renderGame(makeState({ CommanderOwner: 1 }));

    expect(screen.getByText('HOUSE HAS ADVANTAGE')).toBeInTheDocument();
    expect(screen.getByLabelText('House has Commander advantage')).toBeInTheDocument();
    expect(screen.getByLabelText('House has Commander advantage').querySelector('img')).toHaveAttribute(
      'src',
      '/assets/images/casino/procyon/commanderbadge.png',
    );
  });

  it('shows the Supernova burst and sends the holding pile to player points', async () => {
    const user = userEvent.setup();
    const state = createPracticeProcyonState(() => 0.5);
    const supernovaId = state.PlayerHand[0].InstanceId;
    state.PlayerHand[0] = { ...state.PlayerHand[0], Type: 9, Value: 0, ValidTargets: [0] };
    state.PracticeData!.HouseHand = [];
    state.PracticeData!.HouseDeck = [];
    state.SupernovasPlayed = 2;
    state.BoardStacks['9'] = [
      { InstanceId: 33201, Type: 9, Value: 0, Owner: 1, ValidTargets: [] },
      { InstanceId: 33202, Type: 9, Value: 0, Owner: 2, ValidTargets: [] },
    ];
    state.BoardStacks['-99'] = [{ InstanceId: 33203, Type: 5, Value: 2, Owner: 1, ValidTargets: [] }];
    renderGame(state);
    act(() => useCasinoStore.setState({ practiceMode: true }));

    await user.click(screen.getByRole('button', { name: `Select card ${supernovaId}` }));
    await user.click(screen.getByRole('button', { name: 'PLAY CARD' }));
    await act(async () => {
      await new Promise(resolve => setTimeout(resolve, 450));
    });
    expect(screen.getByAltText('Supernova explosion')).toBeInTheDocument();
    await act(async () => {
      await new Promise(resolve => setTimeout(resolve, 380));
    });
    expect(screen.getByAltText('Captured card in transit')).toBeInTheDocument();
  });

  it('supports keyboard selection and Enter submission', async () => {
    const user = userEvent.setup();
    const sendCommand = vi.fn().mockResolvedValue('{}');
    renderGame(undefined, sendCommand);
    const card = screen.getByRole('button', { name: 'Select card 20001' });

    card.focus();
    await user.keyboard('{Enter}');
    await user.click(screen.getByRole('button', { name: 'PLAY CARD' }));

    expect(sendCommand).toHaveBeenCalledWith('PLAY', '20001', '0', '1');
  });

  it('blocks duplicate submissions while a command is pending', async () => {
    const user = userEvent.setup();
    let resolveCommand!: (value: string) => void;
    const sendCommand = vi.fn().mockReturnValue(new Promise<string>(resolve => {
      resolveCommand = resolve;
    }));
    renderGame(undefined, sendCommand);

    await user.click(screen.getByRole('button', { name: 'Select card 20001' }));
    const playButton = screen.getByRole('button', { name: 'PLAY CARD' });
    const firstSubmission = user.click(playButton);
    await user.click(playButton);
    expect(sendCommand).toHaveBeenCalledTimes(1);

    resolveCommand('{}');
    await firstSubmission;
  });

  it('requires confirmation before forfeiting', async () => {
    const user = userEvent.setup();
    const sendCommand = vi.fn().mockResolvedValue('{}');
    renderGame(undefined, sendCommand);

    await user.click(screen.getByRole('button', { name: 'FORFEIT' }));
    expect(screen.getByText('Forfeit Game?')).toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: 'CANCEL' }));
    expect(sendCommand).not.toHaveBeenCalled();

    await user.click(screen.getByRole('button', { name: 'FORFEIT' }));
    await user.click(screen.getByRole('button', { name: 'CONFIRM FORFEIT' }));
    expect(sendCommand).toHaveBeenCalledWith('FORFEIT', '1');
  });

  it('plays practice moves locally without sending or settling a wager', async () => {
    const user = userEvent.setup();
    const sendCommand = vi.fn().mockResolvedValue('{}');
    const settleGame = vi.fn().mockResolvedValue(true);
    const practiceState = createPracticeProcyonState(() => 0.5);
    const playedCardId = practiceState.PlayerHand[0].InstanceId;
    renderGame(practiceState, sendCommand, settleGame);
    useCasinoStore.setState({ practiceMode: true });

    await user.click(screen.getByRole('button', { name: `Select card ${playedCardId}` }));
    await user.click(screen.getByRole('button', { name: 'PLAY CARD' }));

    expect(sendCommand).not.toHaveBeenCalled();
    expect(settleGame).not.toHaveBeenCalled();
    expect(screen.queryByRole('button', { name: `Select card ${playedCardId}` })).not.toBeInTheDocument();
    await act(async () => {
      await new Promise(resolve => setTimeout(resolve, 950));
    });
    expect(screen.getByAltText('Player Deck').parentElement).toHaveTextContent('44');
    expect(screen.getByAltText('House Deck').parentElement).toHaveTextContent('44');
    expect(screen.getByRole('button', { name: 'EXIT PRACTICE' })).toBeInTheDocument();
  });

  it('renders a house win for an equal final score and settles once', async () => {
    const settleGame = vi.fn().mockResolvedValue(true);
    renderGame(makeState({
      Phase: 'GAME_OVER',
      PlayerScorePile: [{ InstanceId: 1, Type: 2, Value: 5, Owner: 2, ValidTargets: [] }],
      HouseScorePile: [{ InstanceId: 2, Type: 2, Value: 5, Owner: 1, ValidTargets: [] }],
    }), vi.fn(), settleGame);

    const resultOverlay = screen.getByRole('alert');
    expect(resultOverlay).toHaveClass('procyon-result-overlay');
    expect(resultOverlay.querySelector('.procyon-result-card')).toBeInTheDocument();
    expect(resultOverlay).toHaveTextContent('HOUSE WINS');
    expect(resultOverlay).toHaveTextContent('Player 5 — House 5');
    await waitFor(() => expect(settleGame).toHaveBeenCalledTimes(1));
    expect(settleGame).toHaveBeenCalledWith(0, expect.stringContaining('House Wins'));
  });

  it('keeps the active status indicator as a single Procyon status item', () => {
    renderGame();

    expect(screen.getByText('ACTIVE')).toHaveClass('procyon-status-dot');
  });
});
